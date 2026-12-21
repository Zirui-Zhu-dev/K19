# 服务器复用现有 LingBot .venv 和四卡适配器，由 bridge.py 通过 SSH 启动。
import base64
import fcntl
import io
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import time

# 标准输出只传协议，原模型和 CUDA 日志走标准错误。
wire = os.fdopen(os.dup(1), 'wb', buffering=65536)
os.dup2(2, 1)
root = Path.cwd()
opt = root/'experiments/a100_realtime_20261206'
lock = (opt/'k19_session.lock').open('ab')
fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
cards = [int(x) for x in sys.argv[1].split(',')]
if cards != [1, 2, 3, 4]:
    raise ValueError('需要四张获准的显卡')
ids = []
for card in cards:
    uuid, used, busy = subprocess.check_output(['nvidia-smi','-i',str(card),
        '--query-gpu=uuid,memory.used,utilization.gpu','--format=csv,noheader,nounits'],text=True).split(',')
    if int(used) or int(busy):
        raise RuntimeError(f'GPU {card} 已占用')
    ids.append(uuid.strip())
os.environ.update(CUDA_VISIBLE_DEVICES=','.join(ids), OMP_NUM_THREADS='4',
    TOKENIZERS_PARALLELISM='false', LINGBOT_FP8='0', LINGBOT_ATTN='sage',
    LINGBOT_TORCH_COMPILE='', LINGBOT_VAE_FUSED='eager', LINGBOT_DIT_FUSION='1',
    LINGBOT_SYNCFREE='1', LINGBOT_DIT_FUSION_ROPE='fp32c', LINGBOT_VAE_SUBPIXEL='1',
    LINGBOT_VAE_WARM='1', A100_SAGE_OPAQUE='1', A100_SAGE2='1', LINGBOT_SPLIT='6:6',
    LINGBOT_SPLIT_SMS='0', LINGBOT_SPLIT_MP='0', LINGBOT_SPLIT_GRAPH='0',
    LINGBOT_SPLIT_SKIPGUARD='0', TRITON_CACHE_DIR=str(opt/'triton_cache'))
os.chdir(opt/'upstream')
sys.path[:0] = list(map(str,[opt/'live_code',opt/'sage2_source',opt/'upstream',opt,root/'player']))
import numpy as np
import torch
import lingbot.generate
import lingbot.layers.attention as attention
from lingbot.pipelines.lingbot_world import LingBotWorldPipeline
from wan.configs import WAN_CONFIGS
from PIL import Image
from live_session import CausalVAEStream, TF
from types import SimpleNamespace
import imageio_ffmpeg

def encode(frames,path):
    writer=imageio_ffmpeg.write_frames(str(path),size=(576,320),fps=16,codec='libx264',
        output_params=['-preset','veryfast','-crf','21','-threads','4','-movflags','+faststart'])
    writer.send(None)
    try:
        for frame in frames:
            writer.send(np.ascontiguousarray(frame))
    finally:
        writer.close()

W, H = 576, 320
prompts = {
    'K19-008_01.jpeg':'Fixed camera, crew in blue overalls opening the hatch on a damaged reactor. Cold blue light, white steam, steady framing.',
    'K19-008_02.jpeg':'Fixed camera, crew at a blue-lit reactor hatch, steady lights, steam escaping from a pipe.',
    'K19-008_03.jpeg':'Fixed camera, worker in yellow suit climbs out through the reactor hatch, drifting steam.',
    'K19-008_04.png':'Slow move forward toward one standing submariner in a yellow protective suit, facing the camera, faint blue light around his shoulders, steel railings and steam.',
    'K19-011_02.png':'Still camera. A tired sailor in a yellow suit looks directly into the camera, faint blue fire flickering on his shoulders, steam curls up.',
    'K19-012_02.jpeg':'First person slow walk down the bunk aisle towards a single motionless sailor wreathed in cold blue flames.',
    'K19-014-D.jpeg':'Fixed view of a sealed steel submarine bulkhead, condensation and a faint blue light at the porthole. No people.',
    'K19-013_01.jpeg':'Walk straight toward a lone sailor in yellow protective clothing, blue flames flicker around him, narrow bunk room, stable face.',
    'K19-013_02.jpeg':'Stationary camera, a sailor in the bunk room stands perfectly still, cold blue sparks floating up around his shoulders.',
    'K19-015_02.jpeg':'Fixed view from a hospital bed. A lone apparition in a yellow suit stands by a sunlit window. Faint blue sparks drift upward.',
    'K19-015_01.jpeg':'Move slowly towards a wooden door in an empty hospital ward, white bedding and daylight.',
    'K19-016_01.jpeg':'Slow forward tracking shot towards the central sealed vault door. A solitary still sailor in yellow stands beside lead coffins. Rainwater drips from the ceiling, flickering blue light.',
    'K19-017_01.png':'Walk forward into an empty submarine control room, metal panels and gauges, a dim red alarm light.',
    'K19-018_01.jpeg':'Locked camera, a seated exhausted officer in yellow at a submarine launch console. His face stays still. Green and red buttons remain still in foreground.',
    'K19-021_01.jpeg':'Quiet hospital ward, locked camera looking from bed towards a wooden door and a window. Late afternoon sunlight, subtle movement of bedsheets.',
    'K19-003_01.png':'First-person slow straight dolly forward through a narrow empty submarine command center, papers on the left table, instruments on both sides and closed watertight hatch in front, steady warm light.',
    'K19-004_01.jpeg':'First-person forward approach on a straight metal walkway inside a submarine reactor compartment, pipes and turbines, dim green industrial light, small leak, steady geometry.',
    'K19-005_02.jpeg':'Stationary camera. Steam rises from a ruptured cooling pipe on the left in a submarine reactor room, blue glow, red alarm lights. No people.',
    'K19-007_01.png':'Walk straight through a deserted submarine radio control room. Steel radio consoles and a chart table. A closed hatch remains centered ahead.',
    'K19-009_01.jpeg':'Fixed camera in a solemn military court, silent seated officers in navy uniforms, still framing, dim light.',
    'K19-001_01.jpeg': 'First person view, a quiet hospital ward in daylight, bed, window, desk and wooden door. Stable geometry.',
    'K19-001_02.jpeg': 'First person in the same hospital ward. A closed steel submarine hatch with a steady red light.',
    'K19-002_01.jpeg': 'First person camera glides straight down the empty center aisle of a submarine. One lone sailor in navy uniform remains seated motionless on the same left bunk as the camera passes him. All other bunks are empty. Steady warm lamps, steel pipes, closed hatch at the far end.'
}
opening = 'The steel hatch swings inward and opens, revealing a submarine crew cabin with bunks. The surrounding hospital remains stable.'
door = 'door.K19-001.K19-002'

class WalkCamera:
    """接收 Godot 列向量约定的相机到世界矩阵，按行传输。每块延续上一块末位姿。"""
    def __init__(self):
        self.last = None

    def advance(self, poses):
        world = np.asarray(poses, dtype=np.float64).reshape(4,4,4)
        if not np.isfinite(world).all() or not np.allclose(world[:,3], [0,0,0,1]):
            raise ValueError('无效相机矩阵')
        flip = np.diag([1.,-1.,-1.,1.])
        if self.last is None:
            self.origin = np.linalg.inv(world[0])
            self.last = np.eye(4)
        absolute = flip @ self.origin @ world @ flip
        previous = np.concatenate(([self.last],absolute[:-1]))
        self.last = absolute[-1]
        return (np.linalg.inv(previous) @ absolute).astype('f'), absolute.astype('f')

def enable_four(pipe):
    """逻辑卡 0、1 分担注意力，2 解码，3 编码首帧。"""
    import torch, inspect, live_session
    assert torch.cuda.device_count()==4 and len(pipe.model.m)==2 and pipe.decoder_device.index==2
    assert [len(h) for h in pipe.model.heads]==[6,6]
    vae=pipe.vae
    vae.device=torch.device('cuda:3')
    vae.model.to(vae.device)
    vae.mean=vae.mean.to(vae.device)
    vae.std=vae.std.to(vae.device)
    vae.scale=[t.to(vae.device) for t in vae.scale]
    encoder=SimpleNamespace(vae=vae,device=vae.device)
    # 分片后外部列表只传形状和标识，真实历史在两张卡各自的缓存内。
    src=inspect.getsource(live_session.LiveSession)
    def change(old,new):
        nonlocal src
        if src.count(old)!=1:raise RuntimeError('incompatible live session')
        src=src.replace(old,new)
    change("self.self_cache=kvc.allocate(config.num_layers,[1,self.capacity,heads,dim],pipe.pipe_dtype,pipe.device)",
           "self.self_cache=[{'k':torch.empty((1,self.capacity,heads,dim),dtype=pipe.pipe_dtype,device='meta')}] * config.num_layers")
    change("self.cam_cache=[{k:torch.zeros([1,self.sequence_length,config.dim],dtype=pipe.pipe_dtype,device=pipe.device)\n                         for k in ['scale','shift']} for _ in range(config.num_layers)]","self.cam_cache=None")
    change("model=self.pipe.model;needed=(self.chunk_index+1)*4","for model in self.pipe.model.m:self.extend_one(model)\n\n    def extend_one(self,model):\n        needed=(self.chunk_index+1)*4")
    change("rope_params,model.freqs).to(self.pipe.device)","rope_params,model.freqs).to(model.patch_embedding.weight.device)")
    change("y=[self.condition()]","y=[self.condition().to(pipe.device)]")
    change("for cache in self.self_cache)","for group in pipe.model._kv for cache in group)")
    change("hex(id(self.self_cache))","hex(id(pipe.model._kv))")
    scope=vars(live_session).copy()
    scope['CameraTrack']=WalkCamera
    exec(compile(src,'k19_split_live','exec'),scope)
    return encoder,scope['LiveSession']

def send(header, data=b''):
    wire.write(json.dumps(dict(header, size=len(data)),separators=(',',':')).encode()+b'\n')
    wire.write(data)
    wire.flush()

torch.cuda.set_device(0)
attention._SAGE = torch.compiler.disable(attention._SAGE)
pipe = LingBotWorldPipeline(config=WAN_CONFIGS['i2v-1.3B'],checkpoint_dir=str(root/'weights/1.3b'),
    assets_dir=str(root/'weights/assets'),device_id=0,rank=0,t5_cpu=False,local_attn_size=18,sink_size=6,decoder_device_id=2)
pipe._t5_disk_cache_dir = str(opt/'t5_cache')
encoder, Session = enable_four(pipe)
def condition(data):
    # 只接收同一垂直视场角、无手部与界面叠加的三维视口。
    image = Image.open(io.BytesIO(base64.b64decode(data)))
    if image.size != (W,H):
        raise ValueError('参考帧尺寸不匹配')
    # 动态取景经常重置。按需编码当前块，避免每次都预计算整段静态条件。
    pixels = TF.to_tensor(image.convert('RGB')).sub_(.5).div_(.5)[None].to(encoder.device)
    return SimpleNamespace(items=[], steady=False, info={'mode':'stream'},
                           encoder=lambda: CausalVAEStream(encoder.vae,pixels))

with torch.no_grad():
    pipe._encode_prompts([*prompts.values(), opening])
    cabin_bank = condition(sys.stdin.buffer.readline())
def generate(session, poses, path):
    start = time.monotonic()
    video,_,rel,absolute = session.step(poses)
    ms = round(1000*(time.monotonic()-start))
    frames = video.float().add_(1).mul_(127.5).clamp_(0,255).byte().permute(1,2,3,0).cpu().numpy()
    encode(frames,path)
    return dict(step=session.chunk_index,frames=len(frames),ms=ms,abs=absolute.tolist(),rel=rel.tolist())

epoch = None
session = None
with tempfile.TemporaryDirectory(dir=root/'tmp') as work, torch.no_grad():
    # 首块四个位姿相同，换世界原点后相对矩阵恒为单位阵。预生成一次并保留对应的分片历史。
    path = Path(work)/'block.mp4'
    cabin = 'K19-002_01.jpeg'
    f = H / (2*np.tan(np.deg2rad(75/2)))
    lens = np.array([f,f,W/2,H/2],dtype='f')
    model = pipe.model
    # 沿过道中心生成一条连续轨迹，空闲时预取，游玩时按位置取帧。
    warm = Session(pipe,cabin_bank,prompts[cabin],lens,W,H,42,1.)
    warm.intrinsics = torch.as_tensor(lens,device=pipe.device)
    def advance_aisle(block):
        poses = np.tile(np.eye(4),(4,1,1))
        poses[:,1,3] = 1.65
        poses[:,2,3] = -4.06 - .225 * np.maximum(0,4*block + np.arange(-3,1))
        meta = generate(warm,poses.tolist(),path)
        send(dict(aisle=block,cards=cards,k=lens.tolist(),poses=poses.reshape(4,16).tolist(),**meta),path.read_bytes())
    # 只预热前 3.6 米。待玩家朝门前进时继续计算，沿用同一段生成历史。
    for block in range(5):
        advance_aisle(block)
    saved = (model._kv, model._cam, model._ca.copy())
    del cabin_bank
    model._kv = model._kv_src = model._cam = None
    for line in sys.stdin.buffer:
        q = json.loads(line)
        if q.get('stop'):
            break
        if 'advance' in q:
            if saved:
                model._kv, model._cam, model._ca = saved
                model._kv_src = warm.self_cache
                saved = None
                session = None
                epoch = None
            assert q['advance'] == warm.chunk_index
            advance_aisle(q['advance'])
            continue
        k = np.array(q['k'],dtype='f')
        if k.shape!=(4,) or not np.isfinite(k).all() or min(k[:2])<=0:
            raise ValueError('无效内参')
        anchor = q.get('anchor')
        if q['epoch'] != epoch or anchor:
            epoch = q['epoch']
            session = None
            name = q['image']
            model._kv = model._kv_src = model._cam = None
            bank = condition(anchor)
            session = Session(pipe,bank,prompts[name],k,W,H,42,1.)
        if q['event']==door:
            # 开门只切换文本。四卡适配器刷新文本会清除 _kv_src，须保留同一镜头的历史。
            history = pipe.model._kv_src
            session.context = pipe._encode_prompts([opening])[0]
            with torch.amp.autocast('cuda',dtype=pipe.param_dtype):
                pipe.model.init_crossattn_cache([session.context[0]],session.cross_cache)
            pipe.model._kv_src = history
        # 内参已经按有效视频区换算成像素，不再按原数据集尺寸缩放。
        session.intrinsics = torch.as_tensor(k,device=pipe.device)
        meta = generate(session,q['poses'],path)
        send(dict(epoch=epoch,seq=q['seq'],event=q['event'],image=q['image'],k=k.tolist(),anchored=bool(anchor),**meta),path.read_bytes())
