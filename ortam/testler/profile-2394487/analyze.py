import csv,json,datetime,re,statistics
from pathlib import Path
from collections import defaultdict
P=Path(__file__).resolve().parent
for s in ('asg','file'):
 times=(P/('new.times' if s=='asg' else 'file.times')).read_text().splitlines()
 start,end=[x[11:19] for x in times[-2:]]
 data=defaultdict(dict)
 with (P/f'runtime-{s}.csv').open() as f:
  for t,_,k,_,v in list(csv.reader(f))[1:]:
   if k in ('dotnet.process.memory.working_set (By)','dotnet.gc.last_collection.memory.committed_size (By)','dotnet.gc.heap.total_allocated (By / 1 sec)'):
    data[t[-8:]][k.split(' ')[0]]=float(v)/1048576
 for k in data[next(iter(data))]:
  items=[(t,d[k]) for t,d in sorted(data.items()) if k in d]
  before=[v for t,v in items if t<start]
  active=[v for t,v in items if start<=t<=end]
  after=[v for t,v in items if t>end]
  print(s,k,*(round(i,2) for i in [before[-1],max(active),after[-1]]),len(active),len(after))
for p in sorted(P.glob('*.json')):
 m=json.loads(p.read_text())['metrics']
 if 'file_requests' in m:
  print(p.name,m['file_requests']['values'],m['file_errors']['values'])
 else:
  print(p.name,m['page_requests']['values']['count'],m['page_failure_rate']['values']['passes'],round(m['page_response_ms']['values']['p(95)'],2))
for p in sorted(P.glob('*.stats')):
 a=[float(v) for v in re.findall(r'^(?:wbs6-old|ceren-k10) [\d.]+% ([\d.]+)MiB',p.read_text(),re.M)]
 print(p.name,len(a),round(statistics.mean(a),2),max(a))
