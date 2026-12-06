"""Audit recorded repetitions against raw target points, outside load windows."""
import ast, itertools, json, math, pathlib
ROOT=pathlib.Path(__file__).resolve().parents[3]; OUT=ROOT/'ortam/testler/wbs6/evidence'
rollup={}; audited=[]
for mode,system,target,vus in itertools.product(['html','browser'],['old','new'],['list','course','assignment','grades'],[5,50]):
 for repeat in range(1,6):
  prefix=f'{mode}-{system}-{target}-{vus}-{repeat}'
  summary=json.loads((OUT/(prefix+'.summary.json')).read_text())
  execution=json.loads((OUT/(prefix+'.execution.json')).read_text());assert execution['returncode']==0,prefix
  if mode=='html':
   counts=[];failures=[]
   for line in (OUT/(prefix+'.points.json')).open():
    row=json.loads(line)
    if row['type']=='Point' and row['metric']=='page_requests':counts.append(row['data']['value'])
    if row['type']=='Point' and row['metric']=='page_failure_rate':failures.append(row['data']['value'])
   count=sum(counts);errors=sum(failures)
   assert count==summary['metrics']['page_requests']['values']['count'] and len(failures)==count,prefix
   assert math.isclose(errors/count,summary['metrics']['page_failure_rate']['values']['rate'],abs_tol=1e-9),prefix
  else:
   rows=[json.loads(line) for line in (OUT/(prefix+'.points.jsonl')).read_text().splitlines()]
   count=len(rows);errors=sum(not r['ok'] for r in rows)
   assert count==summary['requests'] and math.isclose(100*errors/count,summary['error_pct'],abs_tol=1e-9),prefix
   assert len(set(r['account'] for r in rows))==(5 if vus==5 else 10),prefix
  key=mode+'-'+system;value=rollup.setdefault(key,{'runs':0,'attempts':0,'errors':0})
  value['runs']+=1;value['attempts']+=count;value['errors']+=errors
  audited.append(prefix)
# Test exact permutation implementation independently of its data-reading top-level code.
tree=ast.parse((ROOT/'ortam/testler/wbs6/summarize.py').read_text());fn=next(n for n in tree.body if isinstance(n,ast.FunctionDef) and n.name=='mw')
namespace={'itertools':itertools};exec(compile(ast.Module(body=[fn],type_ignores=[]),'mw','exec'),namespace)
assert math.isclose(namespace['mw']([1]*5,[2]*5)['p_exact_two_sided'],2/252)
assert namespace['mw']([1]*5,[1]*5)['p_exact_two_sided']==1
for script in (ROOT/'ortam/testler/wbs6').glob('*.py'):ast.parse(script.read_text())
result={'audited_measured_runs':len(audited),'rollup':rollup,'mw_extreme_and_tied_checks':'passed','python_syntax':'passed','excluded':'warmups, pilots, failures/ including invalid-grade-selector and invalid-course-selector'}
assert len(audited)==160
(OUT/'verification.json').write_text(json.dumps(result,indent=2)+'\n');print(json.dumps(result,indent=2))
