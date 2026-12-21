# python -m pip install "av>=17" opencv-python numpy pillow tqdm
"""默认从仓库视频重建预读缓存。传入采集目录时，先更新完整 B 线的空间索引。"""
import sys,json,shutil,zlib,os
from pathlib import Path
from zipfile import ZipFile
from tqdm import tqdm

root=Path(__file__).resolve().parent
if len(sys.argv)>1:
    capture=Path(sys.argv[1]).resolve()
    fresh={}
    for file in capture.glob('*.json'):
        meta=json.loads(file.read_bytes())
        q,reply=meta['request'],meta['reply']
        number=q['aisle']
        group='cabin' if q['image'].startswith('K19-002') else q['image']
        key=f'{group}/{number}'
        assert key not in fresh and file.with_suffix('.mp4').stat().st_size==reply['size']
        fresh[key]=file
    assert len(fresh)==70 and len({s.split('/')[0] for s in fresh})==17
    for bank in ['branches','extensions','cabin']:
        with ZipFile(root/(bank+'.bank')) as source, ZipFile(capture/(bank+'.bank'),'w') as target:
            for name in source.namelist():
                key=bank+'/'+name.split('.')[0] if bank=='cabin' else name.rsplit('.',1)[0]
                if name=='index.json':
                    headers=[json.loads(fresh[f'cabin/{i}'].read_bytes())['reply'] for i in range(11)]
                    target.writestr(name,json.dumps(headers))
                elif key in fresh:
                    target.write(fresh[key].with_suffix(Path(name).suffix),name)
                else:
                    target.writestr(name,source.read(name))
        shutil.copyfile(capture/(bank+'.bank'),root/(bank+'.bank'))

os.environ.pop('K19_REPLAY',None)
import bridge
# 从压缩的病房视频还原直接读盘块，无需连接推理服务。
ward=root/'ward'
ward.mkdir(exist_ok=True)
for track,chunks in bridge.tracks.items():
    for i in tqdm(range(len(chunks)),desc=track,unit='块'):
        rgb,fields=bridge.ward_block(track,i)
        (ward/f'{track}{i}.bin').write_bytes(rgb+fields)
bridge.ward_block.cache_clear()

# 码流持久化。离线版直接读反向光流，并为高频块保留可立即上传的 RGB。
def cost(data):
    return len(zlib.compress(data,1))
assets=[*root.glob('*.bank'),*(root/'ward').glob('*.bin')]
remaining=159000000-sum(cost(f.read_bytes()) for f in assets if f.name!='warm.bank')
def packets():
    for bank in ['cabin','extensions','branches']:
        with ZipFile(root/(bank+'.bank')) as src:
            for name in sorted(src.namelist(),key=lambda n:n.zfill(9) if bank=='cabin' else n):
                if not name.endswith('.mp4'):continue
                key=name[:-4]
                yield ('cabin/'+key if bank=='cabin' else key),src.read(name)
order=['013','008','011','016','015','018','017','003','004','005','021','cabin']
candidates=[]
tmp=root/'warm.bank.tmp'
with ZipFile(tmp,'w') as warm:
    for key,data in tqdm(packets(),total=83,unit='块'):
        if key.endswith('/0'):prev=None
        rgb=bridge.decode(data)
        flow,prev=bridge.motion(rgb,prev)
        warm.writestr(key+'.flow',flow)
        remaining-=cost(flow)
        group=key.split('/')[0].split('_')[0].removeprefix('K19-')
        if group in order:
            candidates.append((int(key.split('/')[-1]),order.index(group),key,data))
    for _,_,key,data in sorted(candidates):
        if remaining<300000:break
        rgb=bridge.decode(data)
        size=cost(rgb)
        if size<=remaining:
            warm.writestr(key+'.rgb',rgb)
            remaining-=size
    print('预算余量',remaining,'提前解码',sum(n.endswith('.rgb') for n in warm.namelist()))

tmp.replace(root/'warm.bank')
