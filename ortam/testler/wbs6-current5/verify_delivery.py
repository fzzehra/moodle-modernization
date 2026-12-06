"""Offline delivery validation; never starts load or rewrites original evidence."""
import ast
import hashlib
import json
from pathlib import Path
import re
import subprocess

ROOT=Path(__file__).resolve().parents[3]
PACKS=[ROOT/'ortam/testler/wbs6-current5',ROOT/'ortam/testler/wbs6-profile',ROOT/'ortam/testler/wbs6-current5-browser6']
checks=[]
def check(name,value):checks.append({'check':name,'passed':bool(value)})
for pack in PACKS:
    manifest=json.loads((pack/'manifest.json').read_text())
    for item in manifest['files']:
        path=pack/item['path']
        check(str(path.relative_to(ROOT))+':sha256',path.is_file() and path.stat().st_size==item['bytes'] and hashlib.sha256(path.read_bytes()).hexdigest()==item['sha256'])
    for path in pack.rglob('*.py'):
        ast.parse(path.read_text());check(str(path.relative_to(ROOT))+':AST',True)
    check(pack.name+':no-cache',not any(p.name=='__pycache__' for p in pack.rglob('*')))
raw6=json.loads((PACKS[2]/'evidence/raw-verification.json').read_text())
check('40browser6 raw arithmetic',raw6['formal_runs']==40 and raw6['failed']==0)
raw=json.loads((PACKS[0]/'evidence/raw-verification.json').read_text())
check('80formal raw arithmetic',raw['formal_runs']==80 and raw['failed']==0)
profile=json.loads((PACKS[1]/'evidence/profile-manifest.json').read_text())
check('profile business fingerprint unchanged',profile['selected_business_tables_unchanged'])
check('profile collector successful',next(r for r in profile['runs'] if r['system']=='new')['collector_exit']==0)
check('runtime CSV nonempty',(PACKS[1]/'evidence/runtime-default.csv').stat().st_size>1000)
base=subprocess.check_output(['git','show','origin/main:docs/WBS-6-kalite-olcumu.md'],cwd=ROOT,text=True)
current=(ROOT/'docs/WBS-6-kalite-olcumu.md').read_text()
def outside(s):
    start=s.index('## 2.');end=s.index('\n## 3.',start);return s[:start]+s[end:]
check('shared WBS6 outside own section byte-equivalent',outside(base)==outside(current))
paths=[p for pack in PACKS for p in pack.rglob('*') if p.is_file() and p.name!='delivery-validation.json']
patterns=[r'gh[pousr]_[A-Za-z0-9]{20,}',r'github_pat_[A-Za-z0-9_]{20,}',r'AKIA[A-Z0-9]{16}',r'-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----',r'"setup_data"\s*:',r'"(?:cookies|storageState)"\s*:']
findings=[]
for p in paths:
    content=p.read_text(errors='replace')
    for pattern in patterns:
        if re.search(pattern,content):findings.append({'path':str(p.relative_to(ROOT)),'pattern':pattern})
check('no token/privatekey/session artifacts',not findings)
links=0
for p in [ROOT/'docs/WBS-6-performans-takip-asli-ceren.md',*(x/'README.md' for x in PACKS)]:
    for target in re.findall(r'\]\(([^)]+)\)',p.read_text()):
        if '://' in target or target.startswith('#'):continue
        links+=1;check('link:'+str(p.relative_to(ROOT))+':'+target,((p.parent/target.split('#')[0]).exists() or (p.parent/target.split('#')[0]).resolve()==(PACKS[0]/'delivery-validation.json').resolve()))
report={'scope':'Delivery integrity, syntax and local links; not performance acceptance or exhaustive secret-detection guarantee. Synthetic local-only accounts are documented.','passed':sum(x['passed'] for x in checks),'failed':sum(not x['passed'] for x in checks),'files_scanned':len(paths),'local_links':links,'findings':findings,'checks':checks}
(PACKS[0]/'delivery-validation.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n')
print(json.dumps({k:v for k,v in report.items() if k!='checks'}));raise SystemExit(bool(report['failed']))
