"""Game-scoped Windows TTS supervisor; never kills unrelated Python processes."""
import argparse, collections, ctypes, hashlib, json, os, socket, subprocess, time
import urllib.request
from pathlib import Path
from ctypes import wintypes as W
K=ctypes.WinDLL('kernel32',use_last_error=True)
for name,args,result in [
 ('OpenProcess',[W.DWORD,W.BOOL,W.DWORD],W.HANDLE),
 ('CloseHandle',[W.HANDLE],W.BOOL),
 ('WaitForSingleObject',[W.HANDLE,W.DWORD],W.DWORD),
 ('QueryFullProcessImageNameW',[W.HANDLE,W.DWORD,W.LPWSTR,ctypes.POINTER(W.DWORD)],W.BOOL),
 ('CreateMutexW',[ctypes.c_void_p,W.BOOL,W.LPCWSTR],W.HANDLE),
 ('CreateJobObjectW',[ctypes.c_void_p,W.LPCWSTR],W.HANDLE),
 ('SetInformationJobObject',[W.HANDLE,ctypes.c_int,ctypes.c_void_p,W.DWORD],W.BOOL),
 ('AssignProcessToJobObject',[W.HANDLE,W.HANDLE],W.BOOL)]:
 f=getattr(K,name);f.argtypes=args;f.restype=result
class BasicLimits(ctypes.Structure):
 _fields_=[('PerProcessUserTimeLimit',ctypes.c_longlong),('PerJobUserTimeLimit',ctypes.c_longlong),('LimitFlags',W.DWORD),('MinimumWorkingSetSize',ctypes.c_size_t),('MaximumWorkingSetSize',ctypes.c_size_t),('ActiveProcessLimit',W.DWORD),('Affinity',ctypes.c_size_t),('PriorityClass',W.DWORD),('SchedulingClass',W.DWORD)]
class IoCounters(ctypes.Structure):
 _fields_=[(n,ctypes.c_ulonglong) for n in ('ReadOperationCount','WriteOperationCount','OtherOperationCount','ReadTransferCount','WriteTransferCount','OtherTransferCount')]
class ExtendedLimits(ctypes.Structure):
 _fields_=[('BasicLimitInformation',BasicLimits),('IoInfo',IoCounters),('ProcessMemoryLimit',ctypes.c_size_t),('JobMemoryLimit',ctypes.c_size_t),('PeakProcessMemoryUsed',ctypes.c_size_t),('PeakJobMemoryUsed',ctypes.c_size_t)]
def bind_game(pid,executable):
 handle=K.OpenProcess(0x100000|0x1000,False,pid)
 if not handle: raise RuntimeError('Game is not running')
 size=W.DWORD(32768);buf=ctypes.create_unicode_buffer(size.value)
 if not K.QueryFullProcessImageNameW(handle,0,buf,ctypes.byref(size)) or os.path.normcase(os.path.realpath(buf.value))!=os.path.normcase(os.path.realpath(executable)):
  K.CloseHandle(handle);raise RuntimeError('Game executable mismatch')
 return handle
def launch_owned(command,cwd,output):
 job=K.CreateJobObjectW(None,None)
 if not job: raise ctypes.WinError(ctypes.get_last_error())
 limits=ExtendedLimits();limits.BasicLimitInformation.LimitFlags=0x2000
 if not K.SetInformationJobObject(job,9,ctypes.byref(limits),ctypes.sizeof(limits)):
  K.CloseHandle(job);raise ctypes.WinError(ctypes.get_last_error())
 proc=None
 try:
  proc=subprocess.Popen(command,cwd=str(cwd),stdout=output,stderr=subprocess.STDOUT,creationflags=subprocess.CREATE_NO_WINDOW)
  if not K.AssignProcessToJobObject(job,int(proc._handle)): raise ctypes.WinError(ctypes.get_last_error())
  return proc,job
 except BaseException:
  if proc is not None: proc.kill();proc.wait(timeout=10)
  K.CloseHandle(job);raise
def listening(port):
 try:
  with socket.create_connection(('127.0.0.1',port),timeout=.3): return True
 except OSError: return False
def healthy(port):
 try:
  opener=urllib.request.build_opener(urllib.request.ProxyHandler({}))
  with opener.open('http://127.0.0.1:%d/openapi.json'%port,timeout=2) as response:
   return response.status==200 and '/tts' in json.load(response).get('paths',{})
 except Exception: return False
def run(game_pid,game_exe,command,cwd,base,port=9880,poll=5,startup_grace=180,unhealthy_grace=300,probe_interval=10):
 base=Path(base);base.mkdir(parents=True,exist_ok=True)
 mutex=K.CreateMutexW(None,False,'Local\\SatoneVoice-'+hashlib.sha256(str(base.resolve()).lower().encode()).hexdigest()[:24])
 if not mutex: raise ctypes.WinError(ctypes.get_last_error())
 if ctypes.get_last_error()==183: K.CloseHandle(mutex);return
 game=None;proc=None;job=None;output=None
 history=collections.deque();next_start=0;last_ok=0;launched=0;next_probe=0;failures=0
 status_path=base/'voice-supervisor-status.json'
 def state(kind,detail=''):
  payload={'state':kind,'game_pid':game_pid,'worker_pid':proc.pid if proc and proc.poll() is None else None,'detail':detail,'time':time.time()}
  temporary=status_path.with_suffix('.tmp');temporary.write_text(json.dumps(payload),encoding='utf-8');os.replace(temporary,status_path)
  with (base/'voice-supervisor.log').open('a',encoding='utf-8') as log: log.write(time.strftime('%Y-%m-%d %H:%M:%S')+' '+kind+' '+detail+'\n')
 def stop_worker():
  nonlocal proc,job,output
  if job: K.CloseHandle(job);job=None
  if proc:
   try: proc.wait(timeout=10)
   except subprocess.TimeoutExpired: proc.kill();proc.wait(timeout=5)
   proc=None
  if output: output.close();output=None
 try:
  game=bind_game(game_pid,game_exe);state('watching')
  while K.WaitForSingleObject(game,0)==258:
   now=time.monotonic()
   if proc is not None and proc.poll() is not None:
    state('worker_exited','exit='+str(proc.returncode));stop_worker();failures+=1;next_start=now+min(60,5*2**min(failures-1,4))
   if proc is None and now>=next_start:
    while history and now-history[0]>600: history.popleft()
    if len(history)>=5:
     next_start=now+300;state('backoff','5 launches in 10 minutes; waiting 5 minutes')
    elif listening(port):
     next_start=now+15;state('port_in_use','Not starting or killing an unowned listener')
    else:
     if K.WaitForSingleObject(game,0)!=258: break
     history.append(now)
     try:
      output=(base/'voice-service.log').open('ab',buffering=0)
      proc,job=launch_owned(command,cwd,output);launched=last_ok=now;next_probe=now+poll;state('starting')
     except Exception as error:
      stop_worker();next_start=now+30;state('start_failed',type(error).__name__)
   if proc is not None and now>=next_probe:
    next_probe=now+probe_interval
    if healthy(port):
     if failures or last_ok==launched: state('ready')
     last_ok=now
     if now-launched>=60: failures=0
    elif now-launched>=startup_grace and now-last_ok>=unhealthy_grace:
     state('unresponsive','Health timeout exceeded');stop_worker();failures+=1;next_start=now+5
   if K.WaitForSingleObject(game,int(poll*1000))!=258: break
 finally:
  stop_worker()
  try: state('stopped','Game ended or supervisor stopped; owned worker released')
  finally:
   if game: K.CloseHandle(game)
   K.CloseHandle(mutex)
if __name__=='__main__':
 p=argparse.ArgumentParser();p.add_argument('--game-pid',type=int,required=True);p.add_argument('--game-root',required=True);p.add_argument('--runtime',required=True);p.add_argument('--voice-root',required=True);a=p.parse_args()
 runtime=Path(a.runtime).resolve();base=Path(a.voice_root).resolve()
 os.environ.update({'PYTHONUTF8':'1','PYTHONIOENCODING':'utf-8','HF_HUB_DISABLE_TELEMETRY':'1','HF_HOME':str(base/'cache/huggingface'),'MPLCONFIGDIR':str(base/'cache/matplotlib'),'TORCH_HOME':str(base/'cache/torch')})
 os.environ['PATH']=os.pathsep.join(str(runtime/x) for x in ('runtime','runtime/Scripts','runtime/Lib/site-packages/torch/lib'))+os.pathsep+str(runtime)+os.pathsep+os.environ['PATH']
 run(a.game_pid,Path(a.game_root)/'Chill With You.exe',[str(runtime/'runtime/python.exe'),'-u','api_v2_ex.py','-a','127.0.0.1','-p','9880'],runtime,base)
