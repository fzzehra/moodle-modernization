"""T-FILE-15: new isolated equal-quota campaign; no WBS6 data access."""
import pathlib,os,sys,json,hashlib,subprocess,time,threading,datetime,statistics
ROOT=pathlib.Path(__file__).resolve().parents[3];sys.path.insert(0,str(pathlib.Path(__file__).parent))
from senaryolar.t_file import Lab,legacy,body_request

for k,v in {'MOODLE_URL':'http://localhost:8480','MODERN_URL':'http://localhost:8580','MOODLE_WEB_CONTAINER':'ceren-file-old','MOODLE_DB_CONTAINER':'ceren-file-old-db','MODERN_CONTAINER':'ceren-file-new','MODERN_DB_CONTAINER':'ceren-file-new-db'}.items():os.environ[k]=v
# karsilastirma and t_file were imported before env: set explicit constants for isolated use.
import karsilastirma as k
import senaryolar.t_file as f
for key,val in {'MOODLE_URL':'http://localhost:8480','MODERN_URL':'http://localhost:8580','MOODLE_WEB_CONTAINER':'ceren-file-old','MOODLE_DB_CONTAINER':'ceren-file-old-db','MODERN_CONTAINER':'ceren-file-new','MODERN_DB_CONTAINER':'ceren-file-new-db'}.items():setattr(k,key,val);setattr(f,key,val)
creds={x:{'ogrenci1':'ogrenci1','ogrenci2':'ogrenci2','ogretmen1':'ogretmen1'} for x in ['moodle','yeni']};creds['yeni']['fileadmin']='FileLabOnly!2026';bag=k.Baglam(creds)
private=ROOT/'coverage/wbs5-file-private';out=ROOT.parent/'moodle-lab/ceren-file-wbs5-runs/performance';assert not out.exists(),'Preserve earlier campaign';out.mkdir()
data=b'x'*1048576;digest=hashlib.sha256(data).hexdigest();configs={}
def cookies(c):
 return '; '.join(cookie.name+'='+cookie.value for h in c._opener.handlers if hasattr(h,'cookiejar') for cookie in h.cookiejar)
for system in ['moodle','yeni']:
 lab=Lab(bag,system)
 if system=='moodle':
  legacy('create',name='perf.txt',data=__import__('base64').b64encode(data).decode());path=f'/pluginfile.php/{lab.info["context"]}/user/private/perf.txt';host='localhost:8480';url='http://ceren-file-old'+path
 else:
  draft=lab.draft();u=lab.upload(draft,'perf.txt',data);assert u['ok'];lab.commit(draft);path=lab.url(u,draft);host='localhost:8580';url='http://ceren-file-new:8080'+path
 code,body,_=body_request(lab.client,'GET',path);assert code==200 and hashlib.sha256(body).hexdigest()==digest
 sessions=[]
 for n in range(50):sessions.append(cookies(bag.moodle('ogrenci1') if system=='moodle' else bag.yeni('ogrenci1')))
 assert len(set(sessions))==50,'Independent sessions required'
 configs['old' if system=='moodle' else 'new']={'url':url,'host':host,'sha256':digest,'sessions':sessions}
 print('50 independent sessions verified:',system,flush=True)
(private/'perf-sessions.json').write_text(json.dumps(configs));(private/'perf-sessions.json').chmod(0o600)
results=[]
for system in ['old','new']:
 for repeat,duration in [('warmup','10s'),('1','30s'),('2','30s'),('3','30s')]:
  prefix=system+'-'+repeat;stop=threading.Event();stats=[]
  def sample():
   while not stop.is_set():
    p=subprocess.run(['docker','stats','--no-stream','--format','{{json .}}','ceren-file-'+system,'ceren-file-'+system+'-db','ceren-file-load'],capture_output=True,text=True)
    for line in p.stdout.splitlines():
     try:stats.append({'time':datetime.datetime.now(datetime.timezone.utc).isoformat(),**json.loads(line)})
     except ValueError:pass
    stop.wait(1)
  t=threading.Thread(target=sample);t.start();start=datetime.datetime.now(datetime.timezone.utc).isoformat()
  cmd=['docker','run','--rm','--name','ceren-file-load','--network','ceren-file-net','--cpus','2','--memory','1g','-v',str(ROOT)+':/source:ro','-v',str(private)+':/private:ro','-v',str(out)+':/results','-v','/home/asl_ceren_can/moodle-lab/bin/k6:/tools/k6:ro','-e','SYSTEM='+system,'-e','DURATION='+duration,'-e','SUMMARY=/results/'+prefix+'.json','mcr.microsoft.com/playwright:v1.56.1-noble','/tools/k6','run','--quiet','--no-usage-report','/source/ortam/testler/karsilastirma/file_performance.js']
  try:
   with (out/(prefix+'.log')).open('w') as log:p=subprocess.run(cmd,stdout=log,stderr=subprocess.STDOUT,timeout=150)
  finally:stop.set();t.join()
  (out/(prefix+'.stats.json')).write_text(json.dumps(stats,indent=2));(out/(prefix+'.execution.json')).write_text(json.dumps({'start':start,'end':datetime.datetime.now(datetime.timezone.utc).isoformat(),'returncode':p.returncode}))
  print(prefix,'returncode',p.returncode,flush=True)
  if p.returncode:raise RuntimeError('Generator error; inspect private log')
  time.sleep(5)
print('Performance data collected; acceptance requires resource and error audit',flush=True)

subprocess.run([sys.executable,str(pathlib.Path(__file__).with_name('file_performance_summary.py'))],check=True)
