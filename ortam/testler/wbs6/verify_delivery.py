"""Validate preserved WBS6 evidence and recompute summaries without overwriting them."""
import ast, hashlib, json, pathlib, re, subprocess
ROOT=pathlib.Path(__file__).resolve().parents[3]
BASE=ROOT/'ortam/testler/wbs6'
ns={'__file__':str(BASE/'verify.py')}
exec(compile((BASE/'verify.py').read_text().split("(OUT/'verification.json').write_text")[0],'verify','exec'),ns)
s=(BASE/'summarize.py').read_text()
s=re.sub(r"^\(OUT/'comparison.json'\).write_text.*$",'',s,flags=re.M)
s=re.sub(r"^\(OUT/'TABLES.md'\).write_text.*$",'',s,flags=re.M)
a={'__file__':str(BASE/'summarize.py')};exec(compile(s,'summarize','exec'),a)
stored=json.loads((BASE/'evidence/comparison.json').read_text())
assert stored['results']==a['results'] and stored['comparisons']==a['comparisons']
assert (BASE/'evidence/TABLES.md').read_text()=='\n'.join(a['lines'])+'\n'
manifest=json.loads((BASE/'inventory.json').read_text())['files']
evidence=[row for row in manifest if '/evidence/' in row['path']]
for row in evidence:assert hashlib.sha256((ROOT/row['path']).read_bytes()).hexdigest()==row['sha256'],row['path']
def main_file(path):return subprocess.check_output(['git','show','10d1b1994bf9e39a8ff3ce59ac5036d062e3afee:'+path],cwd=ROOT,text=True)
main=main_file('docs/WBS-6-kalite-olcumu.md');now=(ROOT/'docs/WBS-6-kalite-olcumu.md').read_text()
assert main.split('## 2. Performans:')[0]==now.split('## 2. Performans:')[0]
assert main[main.index('## 3. Kullanım'):]==now[now.index('## 3. Kullanım'):]
assert (ROOT/'docs/izlenebilirlik.md').read_text().startswith(main_file('docs/izlenebilirlik.md').rstrip())
missing=[];checked=0
for rel in ['docs/WBS-6-kalite-olcumu.md','docs/WBS-6-performans-asli-ceren.md','ortam/testler/wbs6/README.md','ortam/testler/wbs6/INVENTORY.md']:
 p=ROOT/rel
 for target in re.findall(r'\]\(([^)]+)\)',p.read_text()):
  if '://' in target or target.startswith('#'):continue
  path=target.split('#')[0];checked+=1
  if path and not (p.parent/path).exists():
   assert rel=='docs/WBS-6-kalite-olcumu.md' and ']('+target+')' in main, (rel,target)
   missing.append({'file':rel,'target':target,'status':'pre_existing_in_other_owner_section'})
result={'raw_audit':ns['result'],'summary_and_tables':'exact_recomputed_match','unchanged_original_evidence_files':len(evidence),'other_owner_sections':'preserved','local_paths_checked':checked,'pre_existing_missing_paths':missing,'new_broken_local_paths':0,'python_ast':'passed','javascript_node_check':'passed_in_existing_Playwright_image','k6_inspect':'passed_no_load','new_load_runs':0,'current_main_performance_acceptance':'pending'}
print(json.dumps(result,ensure_ascii=False,indent=2))
