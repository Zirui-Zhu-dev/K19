# python -m pip install paramiko "av>=17" numpy opencv-python
# 本机通过现有 K19 SSH 配置启动四卡服务，模型与适配器随 SSH 会话退出。
import base64
from zipfile import ZipFile
from functools import lru_cache
import json
import os
import shlex
import io
import cv2
import av
import numpy as np
import sys
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from uuid import uuid4

here = Path(__file__).resolve().parent
def connect():
    # 课程机可沿用已有连接器，其他机器用本机 SSH 密钥和已验证的主机记录。
    if 'K19_DEV' in os.environ:
        sys.path.insert(0,os.environ['K19_DEV'])
        from door_remote_check import connect as open_lab
        return open_lab()
    import paramiko
    root=os.environ['K19_REMOTE_ROOT']
    client=paramiko.SSHClient()
    client.load_system_host_keys()
    client.connect(os.environ['K19_HOST'],port=int(os.environ.get('K19_SSH_PORT','22')),
                   username=os.environ['K19_USER'],timeout=15)
    return client.get_transport(),root

replay=os.environ.get('K19_REPLAY')=='1'

port = int(os.environ.get('K19_LIVE_PORT','19619'))
capture = os.environ.get('K19_CAPTURE')
cards = os.environ.get('K19_CARDS','1,2,3,4')
room_grey = None
last_room = None
images = ('K19-001_01.jpeg','K19-001_02.jpeg','K19-002_01.jpeg','K19-003_01.png','K19-004_01.jpeg','K19-005_02.jpeg','K19-007_01.png','K19-009_01.jpeg')
branches = ZipFile(here/'branches.bank')
branch_images = {f.split('/')[0] for f in branches.namelist()}
images += tuple(sorted(branch_images))
identity = uuid4().hex
# 允许一块在传输时提交下一块。按发送次序独占读取，避免交错读取 SSH 字节流。
send_lock = threading.Lock()
read_lock = threading.Lock()

cv2.setNumThreads(1)

def motion(rgb, previous, w=576, h=320):
    # 当前帧到上一帧的反向光流。着色器只取一张彩色图，避免半透明双人。
    flow = cv2.DISOpticalFlow_create(cv2.DISOPTICAL_FLOW_PRESET_ULTRAFAST)
    fields = []
    for frame in np.frombuffer(rgb,np.uint8).reshape(-1,h,w,3):
        grey = cv2.cvtColor(cv2.resize(frame,(w//2,h//2),interpolation=cv2.INTER_AREA),cv2.COLOR_RGB2GRAY)
        if previous is None:
            fields.append(bytes([128]) * (w*h//2))
        else:
            velocity = flow.calc(grey,previous,None)
            fields.append(np.clip(128+velocity*8,0,255).round().astype('uint8').tobytes())
        previous = grey
    return b''.join(fields),previous

def receive_aisle():
    header=json.loads(stream.readline())
    assert header['aisle']==len(aisle) and 0<header['size']<8388608
    data=stream.read(header['size'])
    assert len(data)==header['size']
    rgb=decode(data)
    fields,grey=motion(rgb,aisle[-1][-1] if aisle else None)
    aisle.append((header,data,rgb,fields,grey))

def decode(data):
    with av.open(io.BytesIO(data)) as clip:
        clip.streams.video[0].thread_count = 2
        rgb = av.video.reformatter.VideoReformatter()
        return b''.join(rgb.reformat(f,format='rgb24',threads=1).to_ndarray().tobytes()
                        for f in clip.decode(video=0))

# 标定样本由同一模型在原始病房参考图上生成。只解码当前窗口需要的块。
ward = ZipFile(here/'ward.bank')
# 离线缓存与视频一同构建。按块索引读取，保留未提前解码的原始视频。
warm = ZipFile(here/'warm.bank') if replay and (here/'warm.bank').exists() else None
def prepared(name,data):
    pixels=name+'.rgb'
    rgb=warm.read(pixels) if pixels in warm.NameToInfo else decode(data)
    return rgb,warm.read(name+'.flow')

tracks = {name:json.loads(ward.read(name+'.json')) for name in ('bed','desk','gate')}

@lru_cache(maxsize=6)
def ward_block(track,index):
    data = ward.read(f'{track}/{index}.mp4')
    previous = None
    if index:
        with av.open(io.BytesIO(ward.read(f'{track}/{index-1}.mp4'))) as clip:
            clip.streams.video[0].thread_count = 1
            for frame in clip.decode(video=0):
                previous = frame
            previous = previous.reformat(416,232,format='gray').to_ndarray()
    rgb = decode(data)
    fields,_ = motion(rgb,previous,832,464)
    return rgb,fields

class Handler(BaseHTTPRequestHandler):
    def do_GET(self):
        parts = self.path.split('/')
        if len(parts)!=4 or parts[1]!='ward' or parts[2] not in tracks or not parts[3].isdigit():
            return self.send_error(404)
        track,index = parts[2],int(parts[3])
        if index>=len(tracks[track]):
            return self.send_error(404)
        rgb,fields = ward_block(track,index)
        self.send_response(200)
        self.send_header('Content-Length',str(len(rgb)+len(fields)))
        self.end_headers()
        try:
            self.wfile.write(rgb)
            self.wfile.write(fields)
        except ConnectionError:
            pass

    def do_POST(self):
        # 顺序处理拓展舱室的请求，重传不可将同一位姿推进两次。生活舱按编号独立寻址。

        n = int(self.headers['Content-Length'])
        if self.path!='/block' or not 0<n<=1048576 or self.headers.get_content_type()!='application/json':
            return self.send_error(400)
        q = json.loads(self.rfile.read(n))
        if (q['image'] not in images or len(q['poses'])!=4 or len(q['k'])!=4
                or len(q['epoch'])!=32 or not all(c in '0123456789abcdef' for c in q['epoch'])
                or type(q['seq']) is not int):
            return self.send_error(400)
        start = time.monotonic()
        global last_room
        key=(q['epoch'],q['seq'])
        if last_room and key==last_room[0]:
            self.send_block(*last_room[1:])
            return
        if q['image'] == images[2]:
            # 只允许已标定的中心线机位。不能把其它机位误报成缓存命中。
            index = q['aisle']
            if not 0 <= index <= 10:
                return self.send_error(400)
            if index >= len(aisle):
                with send_lock,read_lock:
                    while index >= len(aisle):
                        channel.sendall(json.dumps(dict(advance=len(aisle))).encode()+b'\n')
                        receive_aisle()
            header,data,rgb,fields,_ = aisle[index]
            if (not np.allclose(q['poses'],header['poses'],atol=1e-5) or
                    not np.allclose(q['k'],header['k'],atol=1e-4)):
                return self.send_error(400)
            meta = dict(header,epoch=q['epoch'],seq=q['seq'],event=q['event'],cached=replay or index<5)
        elif replay or (q['image'] in branch_images and os.getenv('K19_ONLINE_B')!='1'):
            # 分支使用已标定的独立机位，不打断在线主航道的模型状态。
            views=branches if q['image'] in branch_images else extra_views
            name=q['image']+'/'+str(q['aisle'])
            if name+'.json' not in views.namelist(): return self.send_error(409,'Uncached view')
            entry=json.loads(views.read(name+'.json'))
            if not np.allclose(entry['request']['poses'],q['poses'],atol=1e-5):
                return self.send_error(409,'Pose mismatch')
            data=views.read(name+'.mp4')
            meta=dict(entry['reply'],epoch=q['epoch'],seq=q['seq'],cached=True)
        else:
            request = dict(q,epoch=identity+q['epoch'])
            if q['image'] in images[3:] and q['aisle']==0:
                with av.open(str(here.parent/'img'/q['image'])) as clip:
                    frame=next(clip.decode(video=0)).reformat(576,320,format='rgb24')
                    picture=io.BytesIO()
                    frame.to_image().save(picture,format='JPEG',quality=96)
                request['anchor']=base64.b64encode(picture.getvalue()).decode()
            with send_lock:
                channel.sendall(json.dumps(request).encode()+b'\n')
                read_lock.acquire()
            try:
                meta = json.loads(stream.readline())
                assert meta['epoch']==request['epoch'] and meta['seq']==q['seq'] and meta['event']==q['event']
                meta['epoch']=q['epoch']
                assert 0<meta['size']<8388608
                data = stream.read(meta['size'])
                assert len(data)==meta['size']
            finally:
                read_lock.release()
        meta['receiveMs']=round(1000*(time.monotonic()-start))
        if warm and q['image'] != images[2]:
            rgb,fields=prepared(name,data)
        elif q['image'] != images[2]:
            rgb = decode(data)
            fields = b''
            if q['image'] in images[3:]:
                global room_grey
                fields,room_grey=motion(rgb,room_grey if q['aisle'] else None)
        assert meta['frames'] in (13,16)
        assert len(rgb)==meta['frames']*576*320*3
        meta['decodeMs']=round(1000*(time.monotonic()-start))-meta['receiveMs']
        if capture:
            path = Path(capture)/f"{q['epoch']}-{q['seq']}"
            path.with_suffix('.mp4').write_bytes(data)
            path.with_suffix('.json').write_text(json.dumps(dict(request=q,reply=meta)),encoding='utf8')
        print(q['image'],q['seq'],q['event'],meta['frames'],meta['ms'],meta['receiveMs'],flush=True)
        if q['image'] in images[3:]:
            last_room=(key,meta,rgb,fields)
        self.send_block(meta,rgb,fields)

    def send_block(self,meta,rgb,fields):
        header = json.dumps(meta,separators=(',',':')).encode()
        try:
            self.send_response(200)
            self.send_header('Content-Length',str(4+len(header)+len(rgb)+len(fields)))
            self.end_headers()
            self.wfile.write(len(header).to_bytes(4,'little')+header)
            self.wfile.write(rgb)
            self.wfile.write(fields)
        except ConnectionError:
            pass  # Godot 在收包前退出

def log_errors():
    while True:
        try:
            data=channel.recv_stderr(4096)
        except TimeoutError:
            continue
        if not data: return
        sys.stderr.buffer.write(data)
        sys.stderr.flush()

if __name__=='__main__':
    server=ThreadingHTTPServer(('127.0.0.1',port),Handler)
    server.timeout=1
    if replay:
        # 按空间索引读取已有观测。与在线模式共用位姿检查、视频解码和反向光流。
        aisle=[]
        extra_views=ZipFile(here/'extensions.bank')
        with ZipFile(here/'cabin.bank') as cache:
            index=json.loads(cache.read('index.json'))
            assert len(index)==11
            for i,header in enumerate(index):
                data=cache.read(f'{i}.mp4')
                assert header['aisle']==i and len(data)==header['size']
                if warm:
                    rgb,fields=prepared(f'cabin/{i}',data)
                    grey=None
                else:
                    rgb=decode(data)
                    fields,grey=motion(rgb,aisle[-1][-1] if aisle else None)
                aisle.append((header,data,rgb,fields,grey))
        print('REPLAY ready',port,flush=True)
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            pass
        finally:
            server.server_close()
        sys.exit(0)
    t,root=connect()
    try:
        from door_remote_check import run
        rc,usage=run(t,'nvidia-smi -i 1,2,3,4 --query-gpu=index,memory.used,utilization.gpu --format=csv,noheader,nounits')
        print(usage,flush=True)
        if rc or cards!='1,2,3,4' or len(usage.strip().splitlines())!=4 or any(any(map(int,line.split(',')[1:])) for line in usage.strip().splitlines()):
            raise RuntimeError('指定显卡未全部空闲，停止启动')
        t.set_keepalive(15)
        channel=t.open_session(timeout=15)
        channel.settimeout(360)
        code=(here/'server.py').read_text(encoding='utf-8-sig')
        command=f'cd {shlex.quote(root)} && exec timeout 1800 .venv/bin/python -Bu -c {shlex.quote(code)} {shlex.quote(cards)}'
        channel.exec_command(command)
        threading.Thread(target=log_errors,daemon=True).start()
        stream=channel.makefile('rb')
        # 生活舱的首帧使用项目写实参考图。与游戏内发送的有效画幅一致。
        with av.open(str(here.parent/'img'/images[2])) as clip:
            frame=next(clip.decode(video=0)).reformat(576,320,format='rgb24')
            picture=io.BytesIO()
            frame.to_image().save(picture,format='JPEG',quality=96)
        channel.sendall(base64.b64encode(picture.getvalue())+b'\n')
        aisle=[]
        for index in range(5):
            receive_aisle()
            print('预热生活舱',index+1,'/ 5',aisle[-1][0]['ms'],'ms',flush=True)
        print('MODEL ready',aisle[0][0]['cards'],'PORT',port,flush=True)
        while not channel.exit_status_ready():
            if Path(os.getenv('K19_STOP',here.parent.parent/'stop2')).exists():
                channel.sendall(b'{"stop":true}'+bytes([10]))
                channel.recv_exit_status()
                break
            server.handle_request()
    finally:
        server.server_close()
        print('server closing',channel.exit_status_ready(),flush=True)
        t.close()
