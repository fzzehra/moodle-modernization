"""Evaluate predeclared generator/VM headroom gates from actual measured-window telemetry."""
import argparse
import datetime as dt
import json
from pathlib import Path

parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('--evidence',type=Path,default=Path(__file__).parent/'evidence')
parser.add_argument('--quota',type=float,default=4)
parser.add_argument('--vus',type=int,default=5)
parser.add_argument('--label',help='Single calibration label instead of five formal repetitions')
args=parser.parse_args()
def stamp(value):return dt.datetime.fromisoformat(value.replace('Z','+00:00'))
def window(prefix,mode,summary):
    if mode=='browser':
        points=[json.loads(line) for line in (args.evidence/(prefix+'.points.jsonl')).read_text().splitlines()]
        return stamp(summary['started_at']),max(stamp(p['time']) for p in points)
    times=[]
    with (args.evidence/(prefix+'.points.json')).open() as source:
        for line in source:
            item=json.loads(line)
            if item['type']=='Point' and item['metric']=='page_requests':times.append(stamp(item['data']['time']))
    return min(times),max(times)
results=[]
for mode in (['browser'] if args.label else ['html','browser']):
 for system in ['old','new']:
  for target in ['list','course','assignment','grades']:
   for repeat in ([args.label] if args.label else range(1,6)):
    prefix=f'{mode}-{system}-{target}-{args.vus}-{repeat}'
    path=args.evidence/(prefix+'.summary.json')
    if not path.exists():continue
    summary=json.loads(path.read_text());execution=json.loads((args.evidence/(prefix+'.execution.json')).read_text())
    if execution['returncode'] or 'setup_failure' in summary:
        results.append({'run':prefix,'capacity_gate_passed':False,'reason':'execution/setup failed'});continue
    lower,upper=window(prefix,mode,summary)
    pressure=[r for line in (args.evidence/(prefix+'.generator.jsonl')).read_text().splitlines() if lower<=stamp((r:=json.loads(line))['time'])<=upper]
    stats=[r for line in (args.evidence/(prefix+'.stats.jsonl')).read_text().splitlines() if (r:=json.loads(line))['Name']=='wbs6-generator' and lower<=stamp(r['time'])<=upper]
    row={'run':prefix,'capacity_gate_passed':False,'pressure_samples':len(pressure),'stats_samples':len(stats)}
    if len(pressure)<2 or not stats:
        row['reason']='insufficient measured-window samples';results.append(row);continue
    first,last=pressure[0],pressure[-1]
    delta=lambda field,key:last[field].get(key,0)-first[field].get(key,0)
    peaks=[float(s['CPUPerc'].rstrip('%')) for s in stats]
    host=[]
    for left,right in zip(pressure,pressure[1:]):
        a,b=left['host_cpu_counters'],right['host_cpu_counters']
        total=sum(b)-sum(a);idle=(b[3]+b[4])-(a[3]+a[4])
        if total>0:host.append(100*(total-idle)/total)
    row.update({'generator_cpu_sampled_peak_pct':max(peaks),'quota_cpu_pct':100*args.quota,
        'throttled_periods_delta':delta('cpu_stat','nr_throttled'),'throttled_usec_delta':delta('cpu_stat','throttled_usec'),
        'oom_delta':delta('memory_events','oom'),'oom_kill_delta':delta('memory_events','oom_kill'),
        'memory_max_events_delta':delta('memory_events','max'),
        'linux_vm_cpu_sampled_peak_pct':max(host) if host else None,
        'min_linux_vm_available_mib':min(r['host_mem_available_kib'] for r in pressure)/1024,
        'measured_window_start':lower.isoformat(),'measured_window_end':upper.isoformat()})
    row['capacity_gate_passed']=bool(host and max(peaks)<args.quota*90 and max(host)<85 and row['min_linux_vm_available_mib']>=512 and row['throttled_periods_delta']==0 and row['oom_delta']==row['oom_kill_delta']==0)
    # Memory limit pressure is an additional diagnostic; never silently claim adequate capacity after reclaim pressure.
    if row['memory_max_events_delta']>0:row['additional_memory_pressure_warning']=True
    results.append(row)
planned=8 if args.label else 80
report={'planned_runs':planned,'available_runs':len(results),'passed_capacity_gates':sum(r['capacity_gate_passed'] for r in results),
    'all_predeclared_gates_passed':len(results)==planned and all(r['capacity_gate_passed'] for r in results),
    'quota_cpu':args.quota,'vus':args.vus,'runs':results,
    'scope':'Sampled generator and Linux Docker VM headroom. Not an isolated physical Windows host or production capacity guarantee. Setup samples excluded. Collector overhead equal across paired systems.',
    'limitations':'Cgroup deltas cover observed sample interval only; short unobserved edges and Windows-side contention remain.5VU cannot establish50VU capacity.'}
(args.evidence/'capacity.json').write_text(json.dumps(report,indent=2)+'\n')
print(json.dumps({k:v for k,v in report.items() if k!='runs'}))
