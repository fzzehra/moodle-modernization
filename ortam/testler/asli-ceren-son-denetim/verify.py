"""Offline final ownership,source,link and secret-pattern verification;no load/import."""
import hashlib
import json
from pathlib import Path
import re
import subprocess
HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[2]
r=json.loads((HERE/'quality-validation.json').read_text());checks=[]
def check(n,v):checks.append({'check':n,'passed':bool(v)})
for f,d in r['source_hashes'].items():check('tested-source:'+f,hashlib.sha256((ROOT/f).read_bytes()).hexdigest()==d)
check('9actualHTTP/FILE tests',r['tests']['passed']==9 and r['tests']['failed']==r['tests']['skipped']==0)
for name,start,end in [('WBS-4-yeni-islevler-aktarim.md','## 5. Veri aktarımı 2','## 6. Dosya geri alma'),('WBS-6-kalite-olcumu.md','## 2. Performans','## 3.'),('WBS-7-surec-modeli.md','## 4. Karar ve kontrol listeleri','## 5. Nihai proje raporu')]:
    before=subprocess.check_output(['git','show','origin/main:docs/'+name],cwd=ROOT,text=True);now=(ROOT/'docs'/name).read_text()
    check('other-owner-sections:'+name,before[:before.index(start)]==now[:now.index(start)] and before[before.index(end):]==now[now.index(end):])
for f in ['docs/izlenebilirlik.md','docs/asg-wbs3/YZ-KAYDI.md']:
    before=subprocess.check_output(['git','show','origin/main:'+f],cwd=ROOT,text=True)
    check('append-only:'+f,(ROOT/f).read_text().startswith(before))
files=['docs/asli-ceren-gorev-denetimi.md','docs/donusum/ASG.md','docs/WBS-4-yeni-islevler-aktarim.md','docs/WBS-6-kalite-olcumu.md','docs/WBS-7-surec-modeli.md','docs/izlenebilirlik.md','docs/asg-wbs3/YZ-KAYDI.md',*r['source_hashes'],*[str(p.relative_to(ROOT)) for p in HERE.glob('*') if p.is_file() and p.name!='delivery-validation.json']]
links=0;findings=[];other_owner_missing=[]
sections={
 "docs/WBS-4-yeni-islevler-aktarim.md":("## 5. Veri aktarımı 2","## 6. Dosya geri alma"),
 "docs/WBS-6-kalite-olcumu.md":("## 2. Performans","## 3."),
 "docs/WBS-7-surec-modeli.md":("## 4. Karar ve kontrol listeleri","## 5. Nihai proje raporu")}
patterns=[r'gh[pousr]_[A-Za-z0-9]{20,}',r'github_pat_[A-Za-z0-9_]{20,}',r'AKIA[A-Z0-9]{16}',r'-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----',r'Bearer [A-Za-z0-9_.-]{30,}']
for f in files:
    text=(ROOT/f).read_text()
    for pattern in patterns:
        if re.search(pattern,text):findings.append(f)
    if f.endswith('.md'):
        if f in sections:
            start,end=sections[f];a=text.index(start);b=text.index(end,a);outside=text[:a]+text[b:]
            for target in re.findall(r'\]\(([^)]+)\)',outside):
                if '://' not in target and not target.startswith('#') and not ((ROOT/f).parent/target.split('#')[0]).exists():other_owner_missing.append({'file':f,'target':target,'action':'pre-existing outside owned section;not edited'})
            text=text[a:b]
        for target in re.findall(r'\]\(([^)]+)\)',text):
            if '://' in target or target.startswith('#'):continue
            links+=1;check('link:'+f+':'+target,((ROOT/f).parent/target.split('#')[0]).exists())
check('sensitive-patterns0',not findings)
result={'scope':'Offline integrity/scope;not full migration/performance acceptance','passed':sum(c['passed'] for c in checks),'failed':sum(not c['passed'] for c in checks),'local_links':links,'secret_pattern_findings':findings,'preexisting_other_owner_missing_links':other_owner_missing,'checks':checks}
(HERE/'delivery-validation.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n');print(json.dumps({k:v for k,v in result.items() if k!='checks'}));raise SystemExit(bool(result['failed']))
