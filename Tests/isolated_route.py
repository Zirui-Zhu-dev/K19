# python -m pip install pywin32
"""在独立 Windows 桌面运行渲染测试。调用者的输入桌面始终不切换。"""
import os, sys, uuid, subprocess, ctypes
from ctypes import wintypes as wt
from pathlib import Path
import win32process, win32event

def run(engine,folder,options):
    user=ctypes.WinDLL("user32",use_last_error=True)
    create=user.CreateDesktopW
    create.argtypes=[wt.LPCWSTR,wt.LPCWSTR,wt.LPVOID,wt.DWORD,wt.DWORD,wt.LPVOID]
    create.restype=wt.HANDLE
    user.CloseDesktop.argtypes=[wt.HANDLE]
    name="K19_"+uuid.uuid4().hex
    desktop=create(name,None,None,0,0x1ff,None)
    if not desktop:raise ctypes.WinError(ctypes.get_last_error())
    try:
        startup=win32process.STARTUPINFO()
        startup.lpDesktop=name
        limits=['--max-fps','60'] if '--baseline' in options else ['--disable-vsync','--max-fps','60']
        cmd=[engine,'--audio-driver','Dummy','--resolution','1152x640',*limits,'--log-file',str(folder.with_suffix('.log')),
             '--script','res://Tests/Live.gd','--',*options]
        if os.getenv('K19_DEMO_CLOCK')=='30':
            cmd[1:1]=['--fixed-fps','30']
        if '--check-orders' in options:
            cmd[1:1]=['--fixed-fps','60','--audio-driver','Dummy']
        env=dict(os.environ,K19_RECORD=str(folder),K19_TRACE=str(folder.parent/'blocks'/(folder.name+'.csv')))
        folder.mkdir()
        (folder.parent/'blocks').mkdir(exist_ok=True)
        process,thread,_,_=win32process.CreateProcess(engine,subprocess.list2cmdline(cmd),None,None,False,
            0x08000000,env,str(Path(__file__).resolve().parents[1]),startup)
        thread.Close()
        if win32event.WaitForSingleObject(process,1650000)==win32event.WAIT_TIMEOUT:
            win32process.TerminateProcess(process,1)
            raise TimeoutError("隔离走查超时")
        return win32process.GetExitCodeProcess(process)
    finally:
        user.CloseDesktop(desktop)

if __name__=='__main__':
    sys.exit(run(sys.argv[1],Path(sys.argv[2]).resolve(),sys.argv[3:]))
