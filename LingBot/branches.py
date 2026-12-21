# python -m pip install av numpy opencv-python paramiko
from pathlib import Path
import sys,io,base64,json,shlex,math,os,time
import av,numpy as np,cv2
root=Path(__file__).resolve().parent
sys.path.insert(0,os.environ['K19_DEV'])
from door_remote_check import connect,run
room=root.parent
dest=room.parent/'验证'/'分支生成'
dest.mkdir(exist_ok=True)
code=(room/'LingBot/server.py').read_text(encoding='utf8')
code=code.replace('for block in range(5):','for block in range(1):')
def image_data(name):
 with av.open(str(room/'img'/name)) as clip:
  frame=next(clip.decode(video=0)).reformat(576,320,format='rgb24')
  buf=io.BytesIO()
  frame.to_image().save(buf,format='JPEG',quality=96)
  return base64.b64encode(buf.getvalue())
from zipfile import ZipFile
from tqdm import tqdm
tracks=[["008_01.jpeg",2,0,"Fixed camera, crew in blue overalls opening the hatch on a damaged reactor. Cold blue light, white steam, steady framing."],["008_02.jpeg",2,0,"Fixed camera, crew at a blue-lit reactor hatch, steady lights, steam escaping from a pipe."],["008_03.jpeg",2,0,"Fixed camera, worker in yellow suit climbs out through the reactor hatch, drifting steam."],["008_04.png",4,1.5,"Slow move forward toward one standing submariner in a yellow protective suit, facing the camera, faint blue light around his shoulders, steel railings and steam."],["011_02.png",3,0,"Still camera. A tired sailor in a yellow suit looks directly into the camera, faint blue fire flickering on his shoulders, steam curls up."],["012_02.jpeg",4,2.4,"First person slow walk down the bunk aisle towards a single motionless sailor wreathed in cold blue flames."],["014-D.jpeg",3,0,"Fixed view of a sealed steel submarine bulkhead, condensation and a faint blue light at the porthole. No people."],["013_01.jpeg",4,2.7,"Walk straight toward a lone sailor in yellow protective clothing, blue flames flicker around him, narrow bunk room, stable face."],["013_02.jpeg",3,0,"Stationary camera, a sailor in the bunk room stands perfectly still, cold blue sparks floating up around his shoulders."],["015_02.jpeg",3,0,"Fixed view from a hospital bed. A lone apparition in a yellow suit stands by a sunlit window. Faint blue sparks drift upward."],["015_01.jpeg",3,1.3,"Move slowly towards a wooden door in an empty hospital ward, white bedding and daylight."],["016_01.jpeg",5,2.3,"Slow forward tracking shot towards the central sealed vault door. A solitary still sailor in yellow stands beside lead coffins. Rainwater drips from the ceiling, flickering blue light."],["017_01.png",4,2.1,"Walk forward into an empty submarine control room, metal panels and gauges, a dim red alarm light."],["018_01.jpeg",3,0,"Locked camera, a seated exhausted officer in yellow at a submarine launch console. His face stays still. Green and red buttons remain still in foreground."],["021_01.jpeg",3,0,"Quiet hospital ward, locked camera looking from bed towards a wooden door and a window. Late afternoon sunlight, subtle movement of bedsheets."]]
t,h=connect()
try:
 rc,usage=run(t,'nvidia-smi -i 1,2,3,4 --query-gpu=index,memory.used,utilization.gpu --format=csv,noheader,nounits')
 print(usage,flush=True)
 if rc or len(usage.strip().splitlines())!=4 or any(any(map(int,r.split(',')[1:])) for r in usage.strip().splitlines()):sys.exit('busy')
 ch=t.open_session(timeout=12)
 ch.settimeout(220)
 ch.exec_command(f'cd {shlex.quote(h)} && exec timeout 330 .venv/bin/python -Bu -c {shlex.quote(code)} 1,2,3,4')
 ch.sendall(image_data('K19-002_01.jpeg')+b'\n')
 lines=ch.makefile('rb')
 def read():
  line=lines.readline()
  if not line:raise RuntimeError(ch.recv_stderr(2500).decode(errors='ignore')[-350:])
  hdr=json.loads(line)
  return hdr,lines.read(hdr['size'])
 lens=read()[0]['k']
 for name,count,travel,prompt in tqdm(tracks,unit='场景'):
  image='K19-'+name
  folder=dest/image
  folder.mkdir(exist_ok=True)
  for i in range(count):
   mats=[]
   for j in range(4):
    z=-travel*max(0,4*i+j-3)/(4*(count-1))
    mats.append([1,0,0,0,0,1,0,1.65,0,0,1,z,0,0,0,1])
   q=dict(k=lens,epoch=name,image=image,event='room.track',poses=mats,seq=i,aisle=i)
   if not i:q['anchor']=image_data(image).decode()
   ch.sendall(json.dumps(q).encode()+b'\n')
   hdr,data=read()
   q.pop('anchor',None)
   assert len(data)==hdr['size'] and hdr['seq']==i
   (folder/f'{i}.mp4').write_bytes(data)
   (folder/f'{i}.json').write_text(json.dumps({'reply':hdr,'request':q}),encoding='utf8')
 ch.sendall(b'{"stop":true}\n')
 print('exit',ch.recv_exit_status())
finally:t.close()
with ZipFile(root/'branches.bank','w') as z:
 for f in sorted(dest.glob('*/*')):z.write(f,f.relative_to(dest))
