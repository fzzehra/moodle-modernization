"""Summarize measured generator headroom; not a standalone capacity guarantee."""
import json
from pathlib import Path

HERE=Path(__file__).resolve().parent
data=json.loads((HERE/'evidence/comparison.json').read_text())
rows=[]
for key,value in data['results'].items():
    if not value['complete']: continue
    gens=[r['resources']['wbs6-generator'] for r in value['runs']]
    rows.append({'group':key,'generator_cpu_mean_pct':sum(g['cpu_mean']*g['samples'] for g in gens)/sum(g['samples'] for g in gens),
        'generator_cpu_sampled_peak_pct':max(g['cpu_peak'] for g in gens),
        'generator_ram_sampled_peak_mib':max(g['ram_peak'] for g in gens),
        'cpu_quota_pct':400,'ram_quota_mib':3072,
        'near_cpu_quota_90pct':any(g['cpu_peak']>=360 for g in gens),
        'near_ram_quota_90pct':any(g['ram_peak']>=3072*.9 for g in gens)})
result={'groups':rows,'all_16_groups_complete':len(rows)==16,
    'limits':['Sampled CPU/RAM below quota does not rule out transient throttling, host contention or browser scheduling limits.',
        'Shared8CPU host, sequential non-randomized order; no dedicated generator calibration or cgroup throttling trace.',
        'Timeouts remain failures/censored latency; do not infer backend-only causality.',
        'Reported requests/15s is nominal load-window throughput; browser drains in-flight attempts after15s.'],
    'browser_observed_windows':[]}
for path in sorted((HERE/'evidence').glob('browser-*-50-*.summary.json')):
    if 'warmup' in path.name: continue
    s=json.loads(path.read_text())
    if 'setup_failure' in s: continue
    from datetime import datetime
    duration=(datetime.fromisoformat(s['ended_at'])-datetime.fromisoformat(s['started_at'])).total_seconds()
    result['browser_observed_windows'].append({'run':path.name,'elapsed_seconds_including_drain':duration,
        'completed_attempts_per_elapsed_second':s['requests']/duration,'nominal_attempts_per15s_second':s['rps']})
(HERE/'evidence/capacity.json').write_text(json.dumps(result,indent=2)+'\n')
print(json.dumps({'complete':result['all_16_groups_complete'],'near_quota_groups':[r for r in rows if r['near_cpu_quota_90pct'] or r['near_ram_quota_90pct']]}))
