"""Export audited, non-secret FILE observations using the shared evidence layout."""
import pathlib,sys,json,subprocess,hashlib,shutil,collections,xml.etree.ElementTree as ET
ROOT=pathlib.Path(__file__).resolve().parents[3];sys.path.insert(0,str(pathlib.Path(__file__).parent))
import karsilastirma as k
RAW=ROOT.parent/'moodle-lab/ceren-file-wbs5-runs';OUT=ROOT/'ortam/testler/karsilastirma/evidence'
def cmd(*a):return subprocess.check_output(a).decode().strip()
def inspect(name):
 d=json.loads(cmd('docker','inspect',name))[0]
 return {'name':name,'image':d['Image'],'cpu_nanocpus':d['HostConfig']['NanoCpus'],'memory_bytes':d['HostConfig']['Memory']}
def export():
 assert not cmd('git','-C',str(ROOT),'diff','--name-only','HEAD','--','src','docker'),'Application source changed since image build'
 env={'application_commit':'558a2ff0b6f8bcd0d652b36177fa0bc4fd9edb35','moodle_commit':cmd('git','-C',str(ROOT.parent/'moodle-lab/moodle'),'rev-parse','HEAD'),'comparison_source_head':cmd('git','-C',str(ROOT),'rev-parse','HEAD'),'application_source_dirty':False,'date_utc':k.simdi(),'isolation':'ceren-file-* only; cold copied source DB; separate dataroot and new persistent file root','source_data_modified':False,'moodle_debug':0,'moodle_debugdisplay':0,'clamav':cmd('docker','exec','ceren-file-clam','clamdscan','--version'),'containers':[inspect('ceren-file-'+x) for x in ['old','new','old-db','new-db','clam']],'performance_protocol':'50 independent cookie sessions per system for one synthetic account; 1MiB same SHA256; warmup10s + 3x30s; 1s think time; generator2CPU1GiB; systems idle concurrently; same host','limitations':['small synthetic fixture','same-host generator; sampled resource peaks only','fixed old-then-new order and warm cache','T-FILE-16 partial-body abort only, 5s post-close observation; not a crash/ambiguous commit test','CLI fixture/commit/delete/cron steps on Moodle are labelled; they do not claim complete browser form acceptance']}
 ns={'t':'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'};tests={}
 for name in ['file-integration','file-unit']:
  p=ROOT/'coverage/wbs5-file-private'/(name+'.trx');tree=ET.parse(p);c=tree.find('.//t:Counters',ns).attrib
  assert c['failed']=='0' and c['notExecuted']=='0'
  tests[name]={'counters':c,'sha256':hashlib.sha256(p.read_bytes()).hexdigest(),'local_ignored_path':str(p.relative_to(ROOT))}
 env['supplementary_tests']=tests
 allresults=[]
 for n in range(1,17):
  source=RAW/'functional'/f't-file-{n:02d}.json';res=json.loads(source.read_text());assert res['kimlik']==f'T-FILE-{n:02d}'
  assert res.get('moodle') and res.get('yeni'),'Missing genuine observation'
  dest=OUT/f't-file-{n:02d}';dest.mkdir(exist_ok=True)
  document={'ortam':env,'senaryolar':[res]}
  (dest/'kayit.json').write_text(json.dumps(document,ensure_ascii=False,indent=2)+'\n')
  (dest/'tablo.md').write_text(k.tablo([res]));allresults.append(res)
 performance=OUT/'t-file-15'
 for p in (RAW/'performance').glob('*.json'):
  # k6 summaries do not contain setup_data or session input.
  if not '.stats.' in p.name and not '.execution.' in p.name:assert 'setup_data' not in json.loads(p.read_text())
  shutil.copyfile(p,performance/p.name)
 shutil.copyfile(RAW/'performance-result.json',performance/'comparison.json')
 summary={'categories':dict(collections.Counter(x['durum'] for x in allresults)),'scenario_count':16,'application_commit':env['application_commit'],'supplementary_tests':tests}
 summary_path=OUT/'t-file-summary.json';summary_path.write_text(json.dumps(summary,ensure_ascii=False,indent=2)+'\n')
 print(json.dumps(summary,ensure_ascii=False,indent=2))
 return allresults,env
if __name__=='__main__':export()
