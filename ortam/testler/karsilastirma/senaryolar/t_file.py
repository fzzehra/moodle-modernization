"""T-FILE-01..16 adapters for the existing comparison framework. Isolated lab only."""
import base64,hashlib,json,os,pathlib,re,subprocess,time,uuid
from urllib.request import Request
from urllib.error import HTTPError
from karsilastirma import *
LAB='ceren-file-'
ROOT=pathlib.Path(__file__).resolve().parents[4]
DATA=b'FILE comparison synthetic content\n'
def command(*a,input=None):
 p=subprocess.run(a,input=input,capture_output=True,timeout=90)
 if p.returncode:raise Bekliyor('Lab command failed: '+a[0]+'; private log required')
 return p.stdout

def legacy(op,**args):
 # Never execute write fixture operations against the shared Moodle container.
 assert MOODLE_WEB_CONTAINER==LAB+'old'
 p=subprocess.run(['docker','exec','-i',LAB+'old','php','/tmp/file_legacy.php'],input=json.dumps({'op':op,**args}).encode(),capture_output=True,timeout=90)
 try:d=json.loads(p.stdout.split(b'__FILE_LAB_JSON__')[-1])
 except ValueError:raise Bekliyor('Moodle CLI fixture returned non-JSON; inspect private output')
 if p.returncode:raise Bekliyor('Moodle CLI: '+d.get('error','error')+' '+d.get('message','')[:120])
 return d

def sql(q):
 assert MODERN_DB_CONTAINER==LAB+'new-db'
 return command('docker','exec','-i',LAB+'new-db','psql','-X','-Aqt','-v','ON_ERROR_STOP=1','-U','moodle','-d','moodle',input=q.encode()).decode().strip()

def body_request(client,method,path,data=None,headers=None):
 h=headers or {}
 if isinstance(client,YeniIstemci) and method!='GET':h={**h,'X-CSRF-TOKEN':client._csrf or ''}
 req=Request(client.temel+path,data=data,headers=h,method=method)
 try:res=client._opener.open(req,timeout=60)
 except HTTPError as e:res=e
 with res:return res.code,res.read(),res.headers.get('Location')

def multipart(fields,name,data):
 boundary='filelab'+uuid.uuid4().hex;parts=[]
 for k,v in fields.items():parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="{k}"\r\n\r\n{v}\r\n'.encode())
 # filename is controlled test input, reject CR/LF in test transport itself.
 assert '\r' not in name and '\n' not in name
 parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="file"; filename="{name}"\r\nContent-Type: application/octet-stream\r\n\r\n'.encode()+data+b'\r\n')
 return b''.join(parts)+f'--{boundary}--\r\n'.encode(),{'Content-Type':'multipart/form-data; boundary='+boundary}

class Lab:
 def __init__(self,bag,system):
  self.system=system;self.bag=bag;self.user='ogrenci1';self.counter=0
  if system=='moodle':
   self.info=legacy('prepare');legacy('prepare',user='ogrenci2');legacy('prepare',user='ogretmen1')
   legacy('config',values={'maxbytes':50*1024*1024,'userquota':100*1024*1024})
   self.client=bag.moodle(self.user)
  else:
   # Only isolated FILE tables; all users/courses/roles are retained.
   sql('TRUNCATE file_entry,file_draft,file_blob RESTART IDENTITY; UPDATE file_setting SET "MaxFileBytes"=52428800,"UserQuotaBytes"=104857600;')
   self.client=bag.yeni(self.user);self.admin=bag.yeni('fileadmin')
   self.info={'user':int(sql('SELECT "Id" FROM "AspNetUsers" WHERE "UserName"=\'ogrenci1\';'))}
 def draft(self):
  return legacy('draft')['draft'] if self.system=='moodle' else self.client.istek('POST','/api/v1/file-drafts/',{}).json()['draftId']
 def upload(self,draft,name='proof.txt',data=DATA,**extra):
  if self.system=='moodle':
   fields={'repo_id':self.info['repo'],'ctx_id':self.info['context'],'itemid':draft,'sesskey':self.client.sesskey(),'savepath':'/','title':name,'maxbytes':extra.get('limit',52428800),'areamaxbytes':-1,'accepted_types[]':'*','overwrite':0}
   # Moodle upload repository expects repo_upload_file rather than file.
   payload,h=multipart(fields,name,data);payload=payload.replace(b'name="file";',b'name="repo_upload_file";')
   code,b,loc=body_request(self.client,'POST','/repository/repository_ajax.php?action=upload',payload,h)
  else:
   payload,h=multipart({'path':'/'},name,data);code,b,loc=body_request(self.client,'POST',f'/api/v1/file-drafts/{draft}/files',payload,h)
  try:j=json.loads(b)
  except ValueError:j={'non_json':True}
  ok=200<=code<300 and isinstance(j,dict) and not j.get('error') and not j.get('non_json')
  return {'http':code,'ok':ok,'data':j}
 def disk(self):
  root=ROOT/'coverage/wbs5-file-private'/('old-data' if self.system=='moodle' else 'new-files')
  dirs=['filedir','trashdir','temp'] if self.system=='moodle' else ['.']
  found={}
  for folder in dirs:
   for p in (root/folder).rglob('*'):
    if p.is_file():
     rel=str(p.relative_to(root))
     # Session/cache keys are not FILE content and never enter evidence.
     if any(x in p.parts for x in ['sessions','cache','localcache']):continue
     found[rel]={'bytes':p.stat().st_size,'sha256':hashlib.sha256(p.read_bytes()).hexdigest()}
  container=LAB+('old' if self.system=='moodle' else 'new')
  names=subprocess.run(['docker','exec',container,'sh','-c',r"find /tmp -maxdepth 1 -type f \( -name 'php*' -o -name 'ASPNETCORE_*' \) -exec sha256sum {} +"],capture_output=True,text=True)
  found['upload_temp_snapshot']={'sha256_lines':names.stdout.splitlines(),'inspection_returncode':names.returncode}
  return found
 def inspect(self):
  if self.system=='moodle':return {**legacy('inspect'),'disk':self.disk()}
  return {'files':json.loads(sql('SELECT coalesce(json_agg(x),\'[]\') FROM (SELECT "Id" id,"Name" name,"SizeBytes" size,"ContentHash" hash,"Area" area,"ItemId" item,"DeletedAt" deleted FROM file_entry ORDER BY "Id") x;')),'blobs':int(sql('SELECT count(*) FROM file_blob;')),'disk':self.disk()}
 def commit(self,draft,item=0):
  if self.system=='moodle':return legacy('commit',draft=draft,item=item)
  x=self.client.istek('POST',f'/api/v1/file-areas/{self.info["user"]}/user/private/{item}/commit',{'draftId':draft,'replace':True});return {'http':x.kod,**(x.json() or {})}
 def url(self,u,draft=None):
  if self.system=='moodle':return f'/draftfile.php/{self.info["context"]}/user/draft/{draft}/{u["data"].get("file","proof.txt")}'
  return f'/api/v1/files/{u["data"]["fileId"]}/content'
 def download(self,url,client=None):
  code,b,loc=body_request(client or self.client,'GET',url);return {'http':code,'bytes':len(b),'sha256':hashlib.sha256(b).hexdigest(),'redirect':bool(loc),'matches':b==getattr(self,'payload',DATA)}
 def delete(self,u):
  if self.system=='moodle':
   rows=legacy('inspect')['files'];f=next(x for x in rows if x['filearea']=='private' and x['filename']!='.');return legacy('delete',id=f['id'])
  x=self.client.istek('DELETE',f'/api/v1/files/{u["data"]["fileId"]}');return {'http':x.kod}

def exercise(n,bag,system):
 if n==15:
  p=ROOT.parent/'moodle-lab/ceren-file-wbs5-runs/performance-result.json'
  if not p.exists():raise Bekliyor('Separate validated 50-session campaign not recorded')
  detail=json.loads(p.read_text())[system]
  return [Gozlem('T-FILE-15',system,'okuma','ogrenci1','50 independent sessions, 1MiB HTTP download',http=200,mesaj=f"p95={detail['p95_median_ms']:.2f}ms; requests={detail['requests']}; errors={detail['errors']}",sonra=detail)]
 l=Lab(bag,system);checks={};detail={};http=None
 def check(name,value):checks[name]=bool(value)
 payload=(b'%PDF-1.4\n% synthetic FILE fixture\n'+b' '*(1048576-49)+b'\n%%EOF\n') if n==1 else DATA
 if n==1:payload=payload[:1048576].ljust(1048576,b' ')
 l.payload=payload
 d=l.draft();u=l.upload(d,'proof.pdf' if n==1 else 'proof.txt',payload);detail['clean_upload']={k:v for k,v in u.items() if k!='data'}
 if not u['ok']:raise Bekliyor(f'{system} clean fixture upload failed HTTP {u["http"]}')
 url=l.url(u,d);expected=hashlib.sha256(payload).hexdigest()
 if n==1:
  own=l.download(url);other=bag.moodle('ogrenci2') if system=='moodle' else bag.yeni('ogrenci2');denied=l.download(url,other)
  check('own_content',own['sha256']==expected);check('other_denied',denied['sha256']!=expected);detail.update(own=own,other=denied)
 elif n==2:
  detail['commit']=l.commit(d);snap=l.inspect();detail['db_after']=snap
  rows=snap['files'];private=[x for x in rows if (x.get('filearea') or x.get('area'))=='private'];drafts=[x for x in rows if (x.get('filearea') or x.get('area'))=='draft' and not x.get('deleted')]
  check('permanent_exists',len(private)>0);detail['draft_retained']=len(drafts)>0
 elif n==3:
  l.commit(d);url=(f'/pluginfile.php/{l.info["context"]}/user/private/proof.txt' if system=='moodle' else url);down=l.download(url);detail['download']=down;check('content',down['http']==200 and down['sha256']==expected)
 elif n==4:
  anonymous=bag.moodle() if system=='moodle' else bag.yeni();down=l.download(url,anonymous);detail['anonymous']=down;check('no_leak',down['sha256']!=expected and (down['http'] in [301,302,303,401,403,404]))
 elif n==5:
  if system=='moodle':
   student=bag.moodle('ogrenci1').get(f'/files/index.php?contextid={l.info["coursecontext"]}',takip=True);teacher=bag.moodle('ogretmen1').get(f'/files/index.php?contextid={l.info["coursecontext"]}',takip=True)
   detail.update(student_http=student.kod,teacher_http=teacher.kod,student_message=moodle_mesaji(student.govde));check('role',teacher.kod==200 and ('permissions' in student.govde.lower() or student.kod in [403,404,500]))
  else:
   student=l.client.istek('POST','/api/v1/file-areas/1/course/files/0/commit',{'draftId':d})
   teacher=bag.yeni('ogretmen1');td=teacher.istek('POST','/api/v1/file-drafts/',{}).json()['draftId'];payload,h=multipart({'path':'/'},'teacher.txt',DATA);code,raw,_=body_request(teacher,'POST',f'/api/v1/file-drafts/{td}/files',payload,h)
   teacher_result=teacher.istek('POST','/api/v1/file-areas/1/course/files/0/commit',{'draftId':td});detail.update(student_http=student.kod,teacher_upload_http=code,teacher_http=teacher_result.kod);check('role',student.kod==404 and teacher_result.kod==200)

 elif n==6:
  l.commit(d);detail['delete']=l.delete(u);detail['db_after']=l.inspect();check('unreadable',l.download(f'/pluginfile.php/{l.info["context"]}/user/private/proof.txt' if system=='moodle' else url)['sha256']!=expected)
 elif n==7:
  second=l.upload(d,name='other.txt');check('second_upload',second['ok']);l.commit(d)
  if system=='moodle':legacy('cleardraft')
  before=l.inspect();detail['before']=before
  check('dedup',len({x['contenthash'] for x in before['files']})==1 if system=='moodle' else before['blobs']==1)
  detail['first_delete']=l.delete(u)
  remain_url=f'/pluginfile.php/{l.info["context"]}/user/private/other.txt' if system=='moodle' else l.url(second,d)
  detail['remaining']=l.download(remain_url);check('remaining_content',detail['remaining']['sha256']==expected)
  detail['last_delete']=l.delete(second);detail['after_last_delete']=l.inspect()
  if system=='moodle':
   detail['physical_last_delete']=detail['last_delete'];check('trash_transition',detail['last_delete']['trash'])
   legacy('config',values={'fileslastcleanup':0});legacy('trashcleanup');detail['after_cleanup']=l.inspect();check('physical_purged',not any(v.get('sha256')==expected for v in detail['after_cleanup']['disk'].values()))
  else:
   immediate=l.admin.istek('POST','/api/v1/admin/file-maintenance/run',{});detail['immediate_maintenance_http']=immediate.kod;detail['before_retention_expiry']=l.inspect();check('fresh_trash_preserved',detail['before_retention_expiry']['blobs']==1)
   # Retention fixture only inside isolated lab; run real maintenance endpoint.
   sql("""UPDATE file_entry SET "DeletedAt"=now()-interval '3 days'; UPDATE file_blob SET "OrphanedAt"=now()-interval '3 days';""")
   response=l.admin.istek('POST','/api/v1/admin/file-maintenance/run',{});detail['maintenance_http']=response.kod
   detail['after_maintenance']=l.inspect();check('last_reference_purged',detail['after_maintenance']['blobs']==0)
   check('physical_purged',not any(v.get('sha256')==expected for v in detail['after_maintenance']['disk'].values()))
 elif n==8:
  young=l.draft();stale=l.draft()
  drafts={'active':int(d),'young':int(young),'stale':int(stale)}
  if len(set(drafts.values()))!=3:raise Bekliyor('Distinct draft IDs required')
  detail['drafts']=drafts
  for label in ('young','stale'):
   upload=l.upload(drafts[label],label+'.txt')
   detail[label+'_http']=upload['http']
   if not upload['ok']:raise Bekliyor('Missing '+label+' draft fixture')
  if system=='moodle':
   legacy('age',draft=d)
   legacy('age',draft=young,created_days=1,modified_days=1)
   legacy('age',draft=stale,created_days=5,modified_days=5)
  else:
   sql(f"""UPDATE file_draft SET "CreatedAt"=now()-interval '5 days',"LastActivityAt"=now() WHERE "DraftId"={d}; UPDATE file_draft SET "CreatedAt"=now()-interval '1 day',"LastActivityAt"=now()-interval '1 day' WHERE "DraftId"={young}; UPDATE file_draft SET "CreatedAt"=now()-interval '5 days',"LastActivityAt"=now()-interval '5 days' WHERE "DraftId"={stale};""")
   detail['ttl_hours']=int(sql('SELECT "DraftTtlHours" FROM file_setting;'))
  recent=l.upload(d,'recent.txt')
  detail['recent_http']=recent['http']
  if not recent['ok']:raise Bekliyor('Active draft could not receive a second upload')
  def snapshot():
   if system=='moodle':return legacy('draftstate',drafts=drafts)
   return {label:json.loads(sql(f"""SELECT json_build_object(
    'draft',(SELECT json_build_array("CreatedAt","LastActivityAt") FROM file_draft WHERE "DraftId"={item}),
    'files',(SELECT coalesce(json_agg(json_build_array("Name","SizeBytes","ContentHash") ORDER BY "Name"),'[]')
             FROM file_entry WHERE "Area"='draft' AND "ItemId"={item} AND "DeletedAt" IS NULL));"""))
    for label,item in drafts.items()}
  def state(rows,label):
   r=rows[label]
   if system=='moodle':
    root=any(x['filename']=='.' for x in r)
    names=sorted(x['filename'] for x in r if x['filename']!='.')
   else:
    root=r['draft'] is not None
    names=[x[0] for x in r['files']]
   if not root and not names:return 'removed'
   expected=['proof.txt','recent.txt'] if label=='active' else [label+'.txt']
   return 'preserved' if root and names==expected else 'partial'
  detail['before']=snapshot()
  if not all(state(detail['before'],k)=='preserved' for k in drafts):raise Bekliyor('Incomplete draft fixtures')
  if system=='moodle':
   legacy('cleanup')
   detail['after_temp_cleanup']=snapshot()
   if detail['after_temp_cleanup']!=detail['before']:raise Bekliyor('Unexpected temp cleanup effect')
   detail['task']='file_trash_cleanup_task'
   legacy('trashcleanup')
  else:
   res=l.admin.istek('POST','/api/v1/admin/file-maintenance/run',{})
   detail['maintenance_http']=res.kod
   if res.kod!=202:raise Bekliyor('Maintenance request failed')
   detail['maintenance']=res.json()
   if detail['maintenance'].get('errors')!=[]:raise Bekliyor('Maintenance reported errors')
  detail['after']=snapshot()
  status={k:state(detail['after'],k) for k in drafts}
  detail['state']=status
  if 'partial' in status.values():raise Bekliyor('Inconsistent draft and file rows')
  check('active_old_draft_preserved',status['active']=='preserved')
  check('young_preserved',status['young']=='preserved')
  check('stale_removed',status['stale']=='removed')
 elif n==9:
  second=l.upload(d);detail['second']={'http':second['http'],'ok':second['ok'],'name':second['data'].get('name') or second['data'].get('file'),'error':second['data'].get('error')};check('both_saved',second['ok']);detail['after']=l.inspect()
 elif n==10:
  # Same content/name in two permanent logical locations; old supports folders, new supports item ids.
  if system=='moodle':
   legacy('prepare');l.info=legacy('prepare');l.client=bag.moodle('ogrenci1');payload=b'x'*(600*1024)
   for path in ['/a/','/b/']:legacy('create',name='quota.txt',data=base64.b64encode(payload).decode(),path=path)
   legacy('config',values={'userquota':1048576});before=l.inspect();d=l.draft();v=l.upload(d,name='over.txt',data=b'y'*(600*1024));after=l.inspect();used=before['quota'];detail['used']=used
  else:
   sql('TRUNCATE file_entry,file_draft,file_blob RESTART IDENTITY;');payload=b'x'*(600*1024)
   for item in [1,2]:dd=l.draft();vv=l.upload(dd,'quota.txt',payload);l.commit(dd,item)
   l.admin.istek('PUT','/api/v1/admin/file-settings',{'maxFileBytes':52428800,'userQuotaBytes':1048576,'draftTtlHours':96,'trashRetentionHours':24});d=l.draft();before=l.inspect();v=l.upload(d,'over.txt',b'y'*(600*1024));after=l.inspect();used=l.client.istek('GET','/api/v1/users/me/quota').json()['usedBytes'];detail['used']=used
  detail.update(rejection_http=v['http'],rejection=v['data'].get('error'),before=before,after=after);check('counts_both',used==1228800);check('quota_rejected',not v['ok']);check('no_entry_or_blob_change',before==after)
 elif n==11:
  if system=='yeni':l.admin.istek('PUT','/api/v1/admin/file-settings',{'maxFileBytes':51200,'userQuotaBytes':104857600,'draftTtlHours':96,'trashRetentionHours':24})
  before=l.inspect();v=l.upload(d,'large.txt',b'x'*102400,limit=51200);after=l.inspect();detail.update(http=v['http'],error=v['data'].get('error'),before=before,after=after);check('reject',not v['ok']);check('no_entry_change',before==after)
 elif n==12:
  records=[]
  for name in ['x'*252+'.txt','a<b>:c*|d.txt']:
   v=l.upload(d,name);records.append({'input':name,'http':v['http'],'ok':v['ok'],'error':v['data'].get('error'),'stored_name':v['data'].get('file') or v['data'].get('name')});check('no_5xx_'+str(len(records)), v['http']<500)
  detail['names']=records
 elif n==13:
  before=l.inspect();v=l.upload(d,'empty.txt',b'');after=l.inspect();detail.update(http=v['http'],error=v['data'].get('error'),before=before,after=after);check('reject',not v['ok']);check('no_entry_change',before==after)
 elif n==14:
  if system=='moodle':
   detail['av_config']=legacy('av')
   control=l.upload(d,'clean-av.txt',b'clean antivirus control');check('av_clean_control',control['ok'])
  eicar=b'X5O!P%@AP[4\\PZX54(P^)7CC)7}$'+b'EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*';before=l.inspect();v=l.upload(d,'eicar.txt',eicar);after=l.inspect();detail.update(http=v['http'],error=v['data'].get('error'),before=before,after=after);check('virus_specific',not v['ok'] and (('found to be infected' in str(v['data'].get('error','')).lower()) if system=='moodle' else v['data'].get('error',{}).get('code')=='virus_detected'));check('no_entry_change',before==after)
 elif n==16:
  import socket
  fields={'path':'/'};path=f'/api/v1/file-drafts/{d}/files';port=8580
  if system=='moodle':
   fields={'repo_id':l.info['repo'],'ctx_id':l.info['context'],'itemid':d,'sesskey':l.client.sesskey(),'savepath':'/','title':'cut.txt','maxbytes':52428800,'accepted_types[]':'*'};path='/repository/repository_ajax.php?action=upload';port=8480
  payload,h=multipart(fields,'cut.txt',b'z'*(5*1024*1024))
  if system=='moodle':payload=payload.replace(b'name="file";',b'name="repo_upload_file";')
  req=Request(l.client.temel+path);l.client._opener.handlers[0] if False else None
  # Cookie processor adds only this independent fixture session; never persist headers.
  for handler in l.client._opener.handlers:
   if hasattr(handler,'cookiejar'):handler.cookiejar.add_cookie_header(req)
  headers={'Host':'localhost:'+str(port),'Content-Length':str(len(payload)),'Connection':'close',**h}
  if req.get_header('Cookie'):headers['Cookie']=req.get_header('Cookie')
  if system=='yeni':headers['X-CSRF-TOKEN']=l.client._csrf
  before=l.inspect();sock=socket.create_connection(('127.0.0.1',port),timeout=15)
  wire=('POST '+path+' HTTP/1.1\r\n'+''.join(k+': '+v+'\r\n' for k,v in headers.items())+'\r\n').encode()
  sock.sendall(wire+payload[:1024*1024]);time.sleep(3);sock.close();time.sleep(5);after=l.inspect()
  detail.update(before=before,after=after,declared_bytes=len(payload),sent_body_bytes=1048576,cut_after_seconds=3,observation_delay_seconds=5)
  check('no_persisted_file_change',before==after)
 elif n==15:raise Bekliyor('Dedicated 50-session performance campaign pending')
 detail['checks']=checks
 return [Gozlem(f'T-FILE-{n:02d}',system,'okuma','ogrenci1','isolated FILE scenario',http=detail.get('http',u['http']),mesaj='; '.join(k+':'+str(v) for k,v in checks.items()),sonra=detail)]

REQ={1:'FILE-FR-01;FILE-BR-12',2:'FILE-FR-02',3:'FILE-FR-03',4:'FILE-FR-04',5:'FILE-FR-13',6:'FILE-FR-05',7:'FILE-FR-06;FILE-BR-13/14;FILE-BUG-03',8:'FILE-FR-12;FILE-BUG-02',9:'FILE-FR-07',10:'FILE-FR-09;FILE-BUG-01',11:'FILE-FR-08',12:'FILE-FR-10',13:'FILE-FR-10',14:'FILE-FR-11',15:'FILE-NFR-01',16:'FILE-NFR-02'}
def decision(n,old,new):
 if not old or not new:return BEKLIYOR,'Missing observation'
 o=old[-1].sonra;y=new[-1].sonra
 if not o.get('checks') or not y.get('checks'):return BEKLIYOR,'No acceptance checks'
 if n==8:
  for result in (o,y):
   if set(result.get('state',{}))!={'active','young','stale'}:return BEKLIYOR,'Draft evidence missing'
   if not {'active_old_draft_preserved','young_preserved','stale_removed'}<=result['checks'].keys():return BEKLIYOR,'Missing draft controls'
  if o.get('task')!='file_trash_cleanup_task' or y.get('maintenance_http')!=202:return BEKLIYOR,'Cleanup was not verified'
  if not all(y['checks'].values()):return FARK,'New draft retention check failed'
  if not o['checks']['young_preserved'] or not o['checks']['stale_removed']:return BEKLIYOR,'Moodle cleanup controls failed'
  if o['state']['active']=='removed':return DUZELDI,'Only Moodle removed the recently used draft'
  return AYNI,'Both systems retained the active draft'
 a=all(o['checks'].values());b=all(y['checks'].values())
 if not b:return FARK,'New acceptance check failed; inspect evidence'
 if n==2 and o.get('draft_retained')!=y.get('draft_retained'):return FARK,'Permanent file exists, draft lifecycle differs'
 if n==12 and [x['ok'] for x in o['names']]!=[x['ok'] for x in y['names']]:return FARK,'Filename sanitation/rejection differs'
 if n==7:return (AYNI if a else FARK),'Shared-content/last-reference lifecycle checked; old immediate trash purge and new retention differ by design'
 if n==10:return (DUZELDI if not a else AYNI),'Observed bug comparison; inspect individual checks'
 return (AYNI if a else FARK),'Observed acceptance checks; HTTP contracts may differ'
PROTOCOL={
1:('Kendi ve diğer kullanıcı oturumları; aynı temiz dosya','Yükleme ve kendi okuması başarılı; diğer kullanıcı içerik alamaz'),
2:('Taslakta temiz dosya; kalıcı private hedef','Kalıcı kayıt oluşur; taslak yaşam döngüsü farkı ayrıca kaydedilir'),
3:('Kalıcı dosya ve yetkili bağımsız oturum','HTTP 200, doğru bayt sayısı ve SHA-256'),
4:('Var olan dosya; anonim istemci','İçerik sızıntısı olmadan ret/yönlendirme'),
5:('SENG101 öğretmen ve öğrenci; yönetim işlemi','Öğretmen yönetebilir, öğrenci yönetemez'),
6:('Kalıcı dosya; sahip oturumu','Silme sonrası kalıcı dosya okunamaz; DB/depo durumu kaydedilir'),
7:('Aynı içerikli iki kalıcı dosya; kontrollü temizlik','Bir referans silinince diğeri okunur; son referans ve fiziksel yaşam döngüsü doğrulanır'),
8:('5 günlük fakat son etkinliği yeni taslak','Eski yaş tabanlı hata görünür; yeni sistem etkin taslağı korur'),
9:('Aynı taslakta aynı ad/içerik ikinci yükleme','İlk dosya bozulmaz; ikinci ad veya çakışma sonucu kaydedilir'),
10:('1 MiB kota; iki konumda aynı 600 KiB içerik','Doğru kota sayımı; aşan yükleme reddi ve DB/disk değişmezliği'),
11:('50 KiB sınır; 100 KiB dosya','Ret ve DB/disk değişmezliği'),
12:('256 karakterden uzun ad ve geçersiz karakterli ad','5xx yok; temizleme/ret farkı görünür'),
13:('Gerçek boş multipart dosyası','Ret; DB/depo kalıntısı yok'),
14:('Gerçek clamd, temiz kontrol ve standart EICAR','Temiz kontrol kabul; virüse özgü ret; kalıntı yok'),
15:('1 MiB aynı içerik; 50 ayrı oturum; 3x30 sn','İçerik doğrulanır; yeni p95 en çok 1000 ms; üretici kapasitesi kaydedilir'),
16:('5 MiB multipart; 1 MiB sonrası 3 sn bekleyip TCP kesme','5 sn gözlemde DB/kalıcı/geçici upload dosya farkı yok')}
def scenario(n):
 start,expected=PROTOCOL[n]
 return Senaryo(f'T-FILE-{n:02d}',REQ[n],'D' if n in [8,10] else 'Y' if n in [15,16] else 'K',start,expected,lambda b:exercise(n,b,'moodle'),lambda b:exercise(n,b,'yeni'),lambda o,y:decision(n,o,y))
