# python -m pip install numpy opencv-python
# 读取本机 K19 联调日志和原生视频块，通过门板外围特征跟踪门内未参与拟合的手轮。
from pathlib import Path
import cv2, numpy as np, json
cv2.setNumThreads(1)
import sys
# 参数为存放 walk5.jsonl、walk6.jsonl 和对应 .mp4 / .json 的原始走查目录。
d=Path(sys.argv[1])
measured={
 'walk5':{8:(478,208),9:(481,211),10:(513,202),11:(628,157),12:(739,130),
          17:(419,237),21:(400,248),24:(504,258),25:(506,259)},
 'walk6':{8:(478,208),9:(477,211),10:(533,191),11:(584,144),12:(652,98),13:(712,73),
          15:(419,237),18:(416,241),21:(491,254),22:(505,261)}}
def project(m,k,p):
    a=(np.asarray(p)-m[:3,3])@m[:3,:3]
    return np.float32(a[:,:2]/a[:,2:]*[-k[0],k[1]]+k[2:])
def run(name):
    rows=[json.loads(l) for l in (d/(name+'.jsonl')).read_text(encoding='utf8').splitlines()]
    for i in sorted({r['seq'] for r in rows if r['seq']>=8}):
        r=next(r for r in rows if r['seq']==i)
        path=d/(r['epoch']+'-'+str(i)+'.json')
        q=json.loads(path.read_text(encoding='utf8'))['request']
        if q['event'].startswith('door.'):continue
        ward=r['room']=='K19-001'
        z=-4 if ward else -13
        m=np.reshape(q['poses'][-1],(4,4))
        pts=project(m,q['k'],[(-.65,2.2,z),(.65,2.2,z),(.65,0,z),(-.65,0,z),(0,1,z+.22)])
        cap=cv2.VideoCapture(str(path.with_suffix('.mp4')))
        while True:
            ok,bgr=cap.read()
            if not ok:break
            g=cv2.cvtColor(bgr,cv2.COLOR_BGR2GRAY)
            if q['event'] and cap.get(1)==1:
                x,y,w,h=(419,94,117,201) if ward else (381,175,74,121)
                box=np.float32([[x,y],[x+w,y],[x+w,y+h],[x,y+h]])
                mask=np.zeros_like(g)
                mask[y-5:y+h-25,x-5:x+w+5]=255
                cv2.circle(mask,(478,208) if ward else (419,237),31 if ward else 23,0,-1)
                p0=cv2.goodFeaturesToTrack(g,140,.004,4,mask=mask)
                p=p0.copy()
            elif len(p)>=8:
                cur,st,_=cv2.calcOpticalFlowPyrLK(prev,g,p,None,winSize=(15,15))
                back,bt,_=cv2.calcOpticalFlowPyrLK(g,prev,cur,None,winSize=(15,15))
                keep=(st*bt)[:,0].astype(bool)&(np.linalg.norm(p-back,axis=2)[:,0]<1.2)
                p,p0=cur[keep],p0[keep]
            prev=g
        cap.release()
        if i not in measured[name]:continue
        if len(p)<8:raise RuntimeError(f"{name} {i} 门板跟踪丢失")
        A,ok=cv2.estimateAffine2D(p0,p,ransacReprojThreshold=3)
        shape=cv2.transform(box[None],A)[0]
        H=cv2.getPerspectiveTransform(shape,pts[:4])
        wheel=np.float32(measured[name][i])
        guess=cv2.perspectiveTransform(wheel[None,None],H)[0,0]
        err=lambda v:round(float(np.linalg.norm(v-pts[4])),2)
        print(name,i,ok.sum(),pts[4].round(),guess.round(),err(wheel),err(guess))
        yield err(wheel),err(guess)
if __name__=='__main__':
    for name in measured:
        v=list(run(name))
        print('median',np.median(v,axis=0))

