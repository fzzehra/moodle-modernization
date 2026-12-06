"""Recompute target count/error/latency summaries from raw data, without load."""
import argparse
import hashlib
import json
import math
import pathlib
import statistics
import datetime as dt
import re

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--evidence', type=pathlib.Path, default=pathlib.Path(__file__).parent/'evidence')
parser.add_argument('--output', type=pathlib.Path)
args = parser.parse_args()
checks = []
def check(name, condition):
    checks.append({'check':name,'passed':bool(condition)})
def percentile(values, fraction):
    data = sorted(values)
    position = (len(data)-1)*fraction
    low, high = math.floor(position), math.ceil(position)
    return data[low]+(data[high]-data[low])*(position-low)
def close(a, b):
    return math.isclose(a,b,rel_tol=1e-8,abs_tol=1e-5)

runs = []
report_path = args.evidence/'comparison.json'
report = json.loads(report_path.read_text()) if report_path.exists() else None
def stamp(value):
    return dt.datetime.fromisoformat(value.replace('Z','+00:00'))
def mib(value):
    match = re.fullmatch(r'([0-9.]+)\s*(B|KiB|MiB|GiB)',value.strip())
    if not match: raise ValueError('Unknown Docker memory unit')
    return float(match[1])*{'B':1/1048576,'KiB':1/1024,'MiB':1,'GiB':1024}[match[2]]
for mode in ['html','browser']:
    for system in ['old','new']:
        for target in ['list','course','assignment','grades']:
            for repeat in range(1,6):
                name = f'{mode}-{system}-{target}-50-{repeat}'
                summary_path = args.evidence/(name+'.summary.json')
                execution_path = args.evidence/(name+'.execution.json')
                check(name+': files exist', summary_path.exists() and execution_path.exists())
                if not summary_path.exists() or not execution_path.exists():
                    continue
                summary = json.loads(summary_path.read_text())
                execution = json.loads(execution_path.read_text())
                check(name+': process exit0', execution['returncode']==0)
                if mode=='html':
                    values, failures, count, times = [], [], 0, []
                    with (args.evidence/(name+'.points.json')).open() as stream:
                        for line in stream:
                            point = json.loads(line)
                            if point['type']!='Point': continue
                            if point['metric']=='page_response_ms': values.append(point['data']['value'])
                            elif point['metric']=='page_failure_rate': failures.append(point['data']['value'])
                            elif point['metric']=='page_requests':
                                count += point['data']['value']
                                times.append(stamp(point['data']['time']))
                    metrics = summary['metrics']
                    expected = metrics['page_response_ms']['values']
                    expected_count = metrics['page_requests']['values']['count']
                    expected_error = metrics['page_failure_rate']['values']['rate']*100
                    expected_mean, expected_median, expected_p95 = expected['avg'],expected['med'],expected['p(95)']
                else:
                    points = [json.loads(x) for x in (args.evidence/(name+'.points.jsonl')).read_text().splitlines()]
                    values = [x['ms'] for x in points]
                    failures = [not x['ok'] for x in points]
                    count = len(points)
                    expected_count,expected_error = summary['requests'],summary['error_pct']
                    expected_mean,expected_median,expected_p95 = summary['mean_ms'],summary['median_ms'],summary['p95_ms']
                    check(name+': declared50VU/15s', summary['vus']==50 and summary['duration']==15)
                    times = [stamp(x['time']) for x in points]
                check(name+': raw cardinality', count==len(values)==len(failures)==expected_count and count>0)
                if not values: continue
                check(name+': raw error rate', close(sum(failures)/count*100,expected_error))
                check(name+': raw mean', close(statistics.mean(values),expected_mean))
                check(name+': raw median', close(percentile(values,.5),expected_median))
                check(name+': raw p95', close(percentile(values,.95),expected_p95))
                lower = min(times) if mode=='html' else stamp(summary['started_at'])
                upper = max(times)
                samples = {}
                for line in (args.evidence/(name+'.stats.jsonl')).read_text().splitlines():
                    row = json.loads(line)
                    if lower<=stamp(row['time'])<=upper:
                        samples.setdefault(row['Name'],[]).append((float(row['CPUPerc'].rstrip('%')),mib(row['MemUsage'].split(' / ')[0])))
                resources = {key:{'cpu_mean':statistics.mean(x[0] for x in data),'cpu_peak':max(x[0] for x in data),
                    'ram_mean':statistics.mean(x[1] for x in data),'ram_peak':max(x[1] for x in data),'samples':len(data)}
                    for key,data in samples.items()}
                if report:
                    aggregate = report['results'][f'{mode}-{system}-{target}-50']
                    expected_resources = aggregate['runs'][repeat-1]['resources']
                    check(name+': reported resource names',set(resources)==set(expected_resources))
                    for key,data in resources.items():
                        for metric in ['cpu_mean','cpu_peak','ram_mean','ram_peak']:
                            check(name+': raw '+key+' '+metric,close(data[metric],expected_resources[key][metric]))
                runs.append({'name':name,'requests':count,'errors':sum(failures),'p95_ms':percentile(values,.95),'resources':resources})
check('80 distinct formal runs', len(runs)==80 and len({r['name'] for r in runs})==80)
if report:
    for key,aggregate in report['results'].items():
        if not aggregate['complete']: continue
        data = [r for r in runs if r['name'].startswith(key+'-')]
        check(key+': aggregate count',sum(r['requests'] for r in data)==aggregate['requests'])
        check(key+': aggregate error rate',close(sum(r['errors'] for r in data)/sum(r['requests'] for r in data)*100,aggregate['error_pct']))
        check(key+': median run p95',close(statistics.median(r['p95_ms'] for r in data),aggregate['p95_ms']))
        system = key.split('-')[1]
        for component,suffix in [('app',''),('db','-db')]:
            name = 'wbs6-'+system+suffix
            if component not in aggregate['resources']: continue
            rows = [r['resources'][name] for r in data]
            for metric in ['cpu_mean','cpu_peak','ram_mean','ram_peak']:
                value = sum(row[metric]*row['samples'] for row in rows)/sum(row['samples'] for row in rows) if metric.endswith('mean') else max(row[metric] for row in rows)
                check(key+': aggregate '+component+' '+metric,close(value,aggregate['resources'][component][metric]))
result = {'scope':'Raw arithmetic/integrity validation; not an additional load or acceptance test.',
    'formal_runs':len(runs),'passed':sum(x['passed'] for x in checks),'failed':sum(not x['passed'] for x in checks),
    'runs':runs,'checks':checks}
if args.output: args.output.write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n')
print(json.dumps({k:v for k,v in result.items() if k not in ['runs','checks']},ensure_ascii=False))
for item in checks:
    if not item['passed']: print('FAIL',item['check'])
raise SystemExit(1 if result['failed'] else 0)
