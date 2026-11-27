import ctypes, importlib.util, json, os, pathlib, socket, subprocess, sys, tempfile, time, unittest
spec=importlib.util.spec_from_file_location('supervisor',pathlib.Path(__file__).parents[1]/'scripts/voice_supervisor.py')
s=importlib.util.module_from_spec(spec);spec.loader.exec_module(s)
def wait_for(check,timeout=20):
 deadline=time.monotonic()+timeout
 while time.monotonic()<deadline:
  value=check()
  if value: return value
  time.sleep(.15)
 raise AssertionError('Timed out')
def alive(pid):
 h=s.K.OpenProcess(0x100000,False,pid)
 if not h: return False
 try: return s.K.WaitForSingleObject(h,0)==258
 finally: s.K.CloseHandle(h)
def kill(pid):
 h=s.K.OpenProcess(1|0x100000,False,pid)
 if h:
  ctypes.windll.kernel32.TerminateProcess.argtypes=[ctypes.c_void_p,ctypes.c_uint]
  ctypes.windll.kernel32.TerminateProcess(h,99);s.K.WaitForSingleObject(h,5000);s.K.CloseHandle(h)
class Tests(unittest.TestCase):
 def setUp(self):
  self.base=pathlib.Path(tempfile.mkdtemp(prefix='voice-supervisor-test-'))
  with socket.socket() as sock: sock.bind(('127.0.0.1',0));self.port=sock.getsockname()[1]
  self.game=subprocess.Popen([sys.executable,'-c','import time;time.sleep(120)'],creationflags=subprocess.CREATE_NO_WINDOW)
  self.managers=[];self.workers=[]
 def start(self,hung=False):
  p=subprocess.Popen([sys.executable,__file__,'manager',str(self.game.pid),str(self.base),str(self.port),'hung' if hung else 'worker'],creationflags=subprocess.CREATE_NO_WINDOW)
  self.managers.append(p);return p
 def status(self):
  try: return json.loads((self.base/'voice-supervisor-status.json').read_text())
  except (OSError,ValueError): return {}
 def worker(self,other=None):
  pid=wait_for(lambda:self.status().get('worker_pid') if self.status().get('worker_pid')!=other else None)
  self.workers.append(pid);return pid
 def tearDown(self):
  self.game.kill();self.game.wait()
  for p in self.managers:
   try:p.wait(timeout=4)
   except subprocess.TimeoutExpired:p.kill();p.wait()
  for pid in self.workers:
   if alive(pid):kill(pid)
 def test_crash_restarts_and_game_exit_releases_worker(self):
  manager=self.start();old=self.worker();kill(old);new=self.worker(old)
  self.assertNotEqual(old,new);self.game.kill();self.game.wait();manager.wait(timeout=6)
  wait_for(lambda:not alive(new));self.assertEqual(self.status()['state'],'stopped')
 def test_killing_manager_releases_its_worker_via_job(self):
  manager=self.start();worker=self.worker();manager.kill();manager.wait();wait_for(lambda:not alive(worker))
 def test_duplicate_manager_does_not_duplicate_or_kill_worker(self):
  first=self.start();worker=self.worker();second=self.start();second.wait(timeout=5)
  self.assertEqual(second.returncode,0);self.assertTrue(alive(worker));self.assertIsNone(first.poll())
 def test_foreign_port_is_not_killed(self):
  with socket.socket() as listener:
   listener.bind(('127.0.0.1',self.port));listener.listen()
   self.start();wait_for(lambda:self.status().get('state')=='port_in_use');self.assertIsNone(self.status()['worker_pid'])
 def test_wrong_game_executable_rejected(self):
  with self.assertRaises(RuntimeError):s.bind_game(self.game.pid,'C:/not-the-game.exe')
 def test_unresponsive_worker_restarts_after_grace(self):
  self.start(hung=True);old=self.worker();new=self.worker(old)
  self.assertFalse(alive(old));self.assertNotEqual(old,new)
if __name__=='__main__':
 if len(sys.argv)>1 and sys.argv[1]=='manager':
  s.run(int(sys.argv[2]),sys.executable,[sys.executable,__file__,sys.argv[5],sys.argv[4]],pathlib.Path(__file__).parent,sys.argv[3],port=int(sys.argv[4]),poll=.2,startup_grace=.5,unhealthy_grace=.8,probe_interval=.2)
 elif len(sys.argv)>1 and sys.argv[1]=='hung':time.sleep(120)
 elif len(sys.argv)>1 and sys.argv[1]=='worker':
  from http.server import BaseHTTPRequestHandler,HTTPServer
  class Handler(BaseHTTPRequestHandler):
   def log_message(self,*args):pass
   def do_GET(self):self.send_response(200);self.end_headers();self.wfile.write(b'{"paths":{"/tts":{}}}')
  HTTPServer(('127.0.0.1',int(sys.argv[2])),Handler).serve_forever()
 else:unittest.main()
