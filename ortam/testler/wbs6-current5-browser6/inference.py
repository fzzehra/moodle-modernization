"""Exploratory cross-series multiplicity sensitivity; no selection by latency result."""
import json
from pathlib import Path
HERE=Path(__file__).resolve().parent
inputs=[('4CPU-80',HERE.parent/'wbs6-current5/evidence/comparison.json'),('6CPU-browser40',HERE/'evidence/comparison.json')]
rows=[]
for label,path in inputs:
    report=json.loads(path.read_text())
    for c in report['comparisons']:
        rows.append({'series':label,'mode':c['mode'],'target':c['target'],'p_exact':c['mw'].get('p_exact_two_sided'),'p_holm_within_series':c['mw'].get('p_holm')})
assert len(rows)==12,'All12planned comparisons required; no incomplete selective family'
ordered=sorted([r for r in rows if r['p_exact'] is not None],key=lambda r:r['p_exact'])
prior=0
for index,r in enumerate(ordered):
    prior=max(prior,min(1,r['p_exact']*(12-index)));r['p_holm_12planned']=prior
result={'planned_comparisons':12,'available_tests':len(ordered),'comparisons':rows,
 'scope':'Exploratory sensitivity across first8 and targeted4 repeat comparisons; preserves original Holm8/Holm4 outputs. Repetition triggered by capacity telemetry, not selecting p95 winners. Fixed order/singlehost/cache and limited n remain; no confirmatory causal claim or performance acceptance.'}
(HERE/'evidence/inference-sensitivity.json').write_text(json.dumps(result,indent=2)+'\n')
print('Combined exploratory family12:',len(ordered),'available tests')
