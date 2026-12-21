# python -m pip install av opencv-python pywin32 numpy
# 独立桌面内渲染。直接使用 Godot 原始时间戳，边接收边编码，不插帧或重置中途时钟。
from pathlib import Path
import socket,sys,os,struct,threading
from fractions import Fraction
import av,numpy as np,cv2
from isolated_route import run

folder=Path(sys.argv[2]).resolve()
clock=Fraction(1,1000)
os.environ['K19_HUD']='1'
cv2.setNumThreads(1)
def encode(conn):
    with conn,conn.makefile('rb') as f,av.open(str(folder.with_suffix('.mp4')),'w') as out:
        v=out.add_stream('libx264',rate=30)
        v.width,v.height=1152,640
        v.pix_fmt='yuv420p'
        v.codec_context.time_base=clock
        v.time_base=clock
        v.codec_context.thread_count=4
        v.options={'preset':'ultrafast','crf':'17','bf':'0','g':'60'}
        previous=-1
        i=0
        while h:=f.read(8):
            ms,n=struct.unpack('<II',h)
            assert previous<ms and 0<n<4000000
            data=f.read(n)
            assert len(data)==n
            im=np.frombuffer(data,np.uint8).reshape(640,1152,-1)
            assert im.shape[2] in (3,4)
            frame=av.VideoFrame.from_ndarray(im,format='rgba' if im.shape[2]==4 else 'rgb24')
            if previous==-1: origin=ms
            frame.pts=ms-origin
            frame.time_base=clock
            out.mux(v.encode(frame))
            if ms//5000!=previous//5000:
                print(ms,i,flush=True)
                cv2.imwrite(str(folder/f'{ms:06d}.jpg'),cv2.cvtColor(im,cv2.COLOR_RGB2BGR))
            previous=ms
            i+=1
        out.mux(v.encode())
        print('Encoded',i,previous,flush=True)
def listen():
    with listener:
        conn,_=listener.accept()
        encode(conn)
with socket.socket() as listener:
    listener.bind(('127.0.0.1',0))
    os.environ['K19_VIDEO_PORT']=str(listener.getsockname()[1])
    listener.listen(1)
    listener.settimeout(60)
    th=threading.Thread(target=listen,daemon=True)
    th.start()
    result=run(sys.argv[1],folder,[])
    th.join(12)
    if th.is_alive():sys.exit(2)
    sys.exit(result)
