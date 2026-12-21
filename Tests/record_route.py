# python -m pip install av opencv-python numpy pillow pywin32
import os,sys,socket,subprocess,time
from pathlib import Path
import shutil
p=Path(__file__).resolve().parents[1]
w=p/'验证'
w.mkdir(exist_ok=True)
godot=os.environ.get('GODOT') or shutil.which('godot')
if not godot:
    sys.exit('请设置 GODOT 为 Godot .NET 可执行文件的绝对路径')
with socket.socket() as s:
    s.bind(('127.0.0.1',0))
    port=s.getsockname()[1]
env=dict(os.environ,K19_REPLAY='1',K19_LIVE_PORT=str(port))
env.pop('K19_CAPTURE',None)
live=os.environ.get('K19_ONLINE_B')=='1'
def run(demos):
    if live:
        assert len(demos)==1 and demos[0].startswith('B')
        env.pop('K19_REPLAY')
        capture=w/(demos[0]+'_blocks')
        capture.mkdir()
        env.update(K19_CAPTURE=str(capture),K19_CARDS='1,2,3,4',K19_STOP=str(capture/'finished'))
    marker=b'MODEL ready' if live else b'REPLAY ready'
    with open(w/(demos[0]+'.service'),'wb') as out:
        server=subprocess.Popen([sys.executable,'-B','-u',str(p/'LingBot/bridge.py')],cwd=p,env=env,stdout=out,stderr=subprocess.STDOUT,creationflags=subprocess.CREATE_NO_WINDOW)
        try:
            for i in range(420):
                if server.poll() is not None:sys.exit('服务错误')
                if marker in (w/(demos[0]+'.service')).read_bytes():break
                time.sleep(.5)
            else:sys.exit('等待服务超时')
            for name in demos:
                env['K19_ENDING']=name[0]
                env['K19_PREVIEW']='1' if 'preview' in name else '0'
                print('start',name,flush=True)
                with open(w/(name+'.out'),'wb') as log:
                    rc=subprocess.call([sys.executable,'-B','-u',str(p/'Tests/record.py'),str(godot),str(w/name)],env=env,stdout=log,stderr=subprocess.STDOUT,cwd=p)
                print(name,rc,(w/(name+'.log')).read_text('utf8',errors='replace')[-480:],flush=True)
                if rc:sys.exit(rc)
        finally:
            if live:
                (capture/'finished').touch()
                server.wait(timeout=95)
            else:
                server.terminate()
                server.wait()
            print('service exit',server.returncode,flush=True)
if __name__=='__main__':run(sys.argv[1:])
