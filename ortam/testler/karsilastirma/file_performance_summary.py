"""Recompute T-FILE-15 summary from immutable k6/tool outputs (no load)."""
import pathlib,json,statistics,hashlib
ROOT=pathlib.Path(__file__).resolve().parents[3];RAW=ROOT.parent/'moodle-lab/ceren-file-wbs5-runs';b=RAW/'performance'
def memory(s):
 value=s.split('/')[0].strip();num=''.join(c for c in value if c.isdigit() or c=='.');unit=value[len(num):]
 return float(num)*{'B':1/1048576,'KiB':1/1024,'MiB':1,'GiB':1024}[unit]
def summarize():
 result={}
 for system in ['old','new']:
  runs=[];stats=[]
  for i in [1,2,3]:
   metrics=json.loads((b/f'{system}-{i}.json').read_text())['metrics'];part=json.loads((b/f'{system}-{i}.stats.json').read_text());stats+=part
   assert json.loads((b/f'{system}-{i}.execution.json').read_text())['returncode']==0
   count=metrics['file_requests']['values']['count'];assert metrics['checks']['values']['passes']+metrics['checks']['values']['fails']==count
   gen=[float(x['CPUPerc'].strip('%')) for x in part if x['Name']=='ceren-file-load'];assert gen
   runs.append({'repeat':i,'p95_ms':metrics['file_ms']['values']['p(95)'],'error_rate':metrics['file_errors']['values']['rate'],'requests':count,'rps':metrics['file_requests']['values']['rate'],'generator_cpu_peak':max(gen)})
  resources={}
  for name in ['ceren-file-'+system,'ceren-file-'+system+'-db','ceren-file-load']:
   rows=[x for x in stats if x['Name']==name];cpu=[float(x['CPUPerc'].strip('%')) for x in rows];ram=[memory(x['MemUsage']) for x in rows];assert rows
   resources[name]={'samples':len(rows),'cpu_mean':statistics.mean(cpu),'cpu_peak':max(cpu),'ram_mean_mib':statistics.mean(ram),'ram_peak_mib':max(ram)}
  p95=statistics.median(x['p95_ms'] for x in runs);errors=sum(x['requests']*x['error_rate'] for x in runs)
  result['moodle' if system=='old' else 'yeni']={'runs':runs,'p95_median_ms':p95,'requests':sum(x['requests'] for x in runs),'errors':errors,'rps_mean':statistics.mean(x['rps'] for x in runs),'resources':resources,'checks':{'p95_le_1000':p95<=1000,'zero_content_errors':errors==0,'generator_below_90pct_of_2cpu':resources['ceren-file-load']['cpu_peak']<180},'session_count':50,'distinct_cookie_sets':50,'account':'ogrenci1','file_bytes':1048576,'file_sha256':hashlib.sha256(b'x'*1048576).hexdigest(),'protocol':'50 VU; 10s warmup + 3x30s; 1s sleep; setup excluded; same host; app4CPU2GiB/db2CPU1GiB/generator2CPU1GiB'}
 return result
if __name__=='__main__':
 result=summarize();(RAW/'performance-result.json').write_text(json.dumps(result,indent=2)+'\n');print('Performance summary recomputed')
