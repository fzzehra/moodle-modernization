"""Offline profile aggregates. Never modifies application or raw samples."""
import collections
import csv
import datetime as dt
import json
from pathlib import Path
import statistics

HERE=Path(__file__).resolve().parent
OUT=HERE/'evidence'
manifest=json.loads((OUT/'profile-manifest.json').read_text())
def stamp(s):return dt.datetime.fromisoformat(s.replace('Z','+00:00'))
phases={r['system']:r['phases'] for r in manifest['runs']}
def phase(system,time):
    p='baseline'
    for row in phases[system]:
        if time>=stamp(row['time']):p=row['phase']
    if p=='quiescent' and system=='new':
        start=stamp(next(r['time'] for r in phases[system] if r['phase']=='quiescent'))
        if (time-start).total_seconds()>60:p='new_only_extended_quiescence'
    return p
summary=[]
for system in ['old','new']:
    samples=[json.loads(s) for s in (OUT/(system+'-profile.jsonl')).read_text().splitlines()]
    groups=collections.defaultdict(list)
    for s in samples:groups[phase(system,stamp(s['time']))].append(s)
    for label,rows in groups.items():
        item={'system':system,'phase':label,'samples':len(rows),'start':rows[0]['time'],'end':rows[-1]['time']}
        for component in ['app','db']:
            fields={}
            for metric in ['memory_current_bytes','anon','file']:
                vals=[r[component]['memory_current_bytes'] if metric=='memory_current_bytes' else r[component]['fields'][metric] for r in rows if not r[component].get('unavailable')]
                fields[metric]={'first_mib':vals[0]/1024**2,'last_mib':vals[-1]/1024**2,'mean_mib':statistics.mean(vals)/1024**2,'peak_mib':max(vals)/1024**2}
            elapsed=(stamp(rows[-1]['time'])-stamp(rows[0]['time'])).total_seconds()
            fields['cpu_pct_between_edge_samples']=(rows[-1][component]['fields']['usage_usec']-rows[0][component]['fields']['usage_usec'])/elapsed/10000 if elapsed>0 else None
            item[component]=fields
        states=collections.defaultdict(list)
        for row in rows:
            counts={x['state']:x['connections'] for x in row['postgres']['client_states']}
            for state in ['active','idle','idle in transaction']:states[state].append(counts.get(state,0))
        item['postgres_clients']={k:{'first':v[0],'last':v[-1],'peak':max(v)} for k,v in states.items()}
        summary.append(item)
counters=collections.defaultdict(lambda:collections.defaultdict(list))
with (OUT/'runtime-default.csv').open() as f:
    for row in csv.DictReader(f):
        time=dt.datetime.strptime(row['Timestamp'],'%m/%d/%Y %H:%M:%S').replace(tzinfo=dt.timezone.utc)
        counters[phase('new',time)][row['Counter Name']].append(float(row['Mean/Increment']))
runtime={label:{name:{'samples':len(v),'first':v[0],'last':v[-1],'mean':statistics.mean(v),'peak':max(v),'sum_of_sample_values':sum(v)} for name,v in entries.items()} for label,entries in counters.items()}
result={'application_commit':manifest['application_commit'],'profile_not_acceptance':True,'sampler_errors':[e for r in manifest['runs'] for e in r['sampler_errors']],
 'selected_business_tables_unchanged':manifest['selected_business_tables_unchanged'],'profiles':summary,'runtime':runtime,
 'limits':'First60s quiescence paired, remaining new-only. Raw cgroup current includes cache and is not Docker working-set or managed heap. Counter rates sum only observed one-second sample values, not process lifetime totals; start/edge gaps remain. Private UTC collector TZ; timestamp seconds truncated. Brief profile cannot prove absence/presence of memory leak or pure pool causality.'}
(OUT/'profile-summary.json').write_text(json.dumps(result,indent=2)+'\n')
print(json.dumps({'phase_groups':len(summary),'runtime_phase_groups':len(runtime),'sampler_errors':result['sampler_errors'],'business_unchanged':result['selected_business_tables_unchanged']}))
