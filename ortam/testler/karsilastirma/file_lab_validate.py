"""Validate FILE evidence, links, shared-owner preservation and summary recomputation."""
import pathlib,json,hashlib,re,subprocess,ast,collections,sys
ROOT=pathlib.Path(__file__).resolve().parents[3];BASE=pathlib.Path(__file__).parent;sys.path.insert(0,str(BASE))
from file_performance_summary import summarize
from senaryolar.t_file import decision
from karsilastirma import Gozlem
results=[]
for n in range(1,17):
 p=BASE/f'evidence/t-file-{n:02d}/kayit.json';d=json.loads(p.read_text());s=d['senaryolar'][0];assert d['ortam']['application_commit']=='558a2ff0b6f8bcd0d652b36177fa0bc4fd9edb35'
 assert s['moodle'] and s['yeni']
 outcome,_=decision(n,[Gozlem(**g) for g in s['moodle']],[Gozlem(**g) for g in s['yeni']]);assert outcome==s['durum'],n;results.append(s)
assert summarize()==json.loads((BASE/'evidence/t-file-15/comparison.json').read_text())
for p in BASE.rglob('*.py'):ast.parse(p.read_text())
old=subprocess.check_output(['git','show','d6e64d83f6d1addd574f03d98270d8904d80baab:docs/WBS-5-karsilastirmali-test.md'],cwd=ROOT,text=True);new=(ROOT/'docs/WBS-5-karsilastirmali-test.md').read_text()
assert old[:old.index('## 6. FILE')]==new[:new.index('## 6. FILE')]
assert old[old.index('## 7. ADV'):]==new[new.index('## 7. ADV'):]
old=subprocess.check_output(['git','show','d6e64d83f6d1addd574f03d98270d8904d80baab:docs/izlenebilirlik.md'],cwd=ROOT,text=True).splitlines();new=(ROOT/'docs/izlenebilirlik.md').read_text().splitlines();assert len(old)==len(new)
for a,b in zip(old,new):
 if a==b:continue
 assert a.startswith('| FILE-');a=a.split('|');b=b.split('|');assert a[:7]==b[:7] and a[8:]==b[8:]
checked=0
for p in [ROOT/'docs/WBS-5-karsilastirmali-test.md',BASE/'FILE-README.md',*BASE.glob('evidence/t-file-*/tablo.md')]:
 for target in re.findall(r'\]\(([^)]+)\)',p.read_text()):
  if '://' in target or target.startswith('#'):continue
  path=target.split('#')[0];assert (p.parent/path).exists(),(p,target);checked+=1
print(json.dumps({'scenarios':len(results),'categories':dict(collections.Counter(s['durum'] for s in results)),'performance_recalculation':'exact_match','other_owner_sections':'preserved','old_traceability_columns':'preserved','python_ast':'passed','local_link_paths':checked,'new_load_from_validation':False},ensure_ascii=False,indent=2))
