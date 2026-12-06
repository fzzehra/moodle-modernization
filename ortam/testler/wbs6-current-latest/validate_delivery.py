"""Static delivery validation. No database writes or load generation."""
import ast
import hashlib
import json
from pathlib import Path
import re
import subprocess

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).resolve().parent
PACKAGES = [ROOT/'ortam/testler/wbs6-current', HERE]

def git(*args):
    return subprocess.check_output(['git',*args],cwd=ROOT)

patterns = {
    'private_key': rb'-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----',
    'github_token': rb'\b(?:gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{40,})\b',
    'aws_access_key': rb'\b(?:AKIA|ASIA)[A-Z0-9]{16}\b',
    'jwt': rb'\beyJ[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}\b',
    'authorization_value': rb'(?i)authorization[\"\s:]+(?:bearer|basic)\s+[A-Za-z0-9+/_.=-]{15,}',
    'session_value': rb'(?i)(?:MoodleSession|\.AspNetCore\.Identity\.Application)=[A-Za-z0-9%_.-]{20,}',
}
findings = []
def scan(label, data):
    for name, pattern in patterns.items():
        if re.search(pattern,data): findings.append({'file_or_blob':label,'pattern':name})

inventory = []
for package in PACKAGES:
    for path in sorted(package.rglob('*')):
        if not path.is_file() or path.name in ['MANIFEST.json','delivery-validation.json']: continue
        assert path.suffix not in ['.pyc','.log','.env'], path
        assert not any(x in path.parts for x in ['node_modules','__pycache__']), path
        data = path.read_bytes()
        scan(str(path.relative_to(ROOT)),data)
        if path.suffix=='.py': ast.parse(data)
        if path.suffix in ['.json','.jsonl']:
            obj=([json.loads(line) for line in data.splitlines() if line.strip()]
                 if path.suffix=='.jsonl' or path.name.endswith('.points.json') else json.loads(data))
            def inspect(value):
                if isinstance(value,dict):
                    for key,item in value.items():
                        if key.lower() in ['password','cookie','cookies','authorization','access_token','refresh_token','api_key','email'] and item:
                            findings.append({'file_or_blob':str(path.relative_to(ROOT)),'pattern':'nonempty_sensitive_json_key:'+key})
                        inspect(item)
                elif isinstance(value,list):
                    for item in value: inspect(item)
            inspect(obj)
        inventory.append({'path':str(path.relative_to(ROOT)),'bytes':len(data),'sha256':hashlib.sha256(data).hexdigest()})

# Every reachable branch-only blob, including the original local safety commit.
objects = git('rev-list','--objects','origin/main..HEAD').decode().splitlines()
blobs = []
for line in objects:
    parts=line.split(' ',1)
    if len(parts)!=2: continue
    oid,path=parts
    if git('cat-file','-t',oid).strip()!=b'blob': continue
    scan(oid+' '+path,git('cat-file','blob',oid))
    blobs.append(oid)

original = json.loads((ROOT/'ortam/testler/wbs6/inventory.json').read_text())['files']
preserved = 0
for row in original:
    if '/evidence/' not in row['path']: continue
    assert hashlib.sha256((ROOT/row['path']).read_bytes()).hexdigest()==row['sha256'], row['path']
    preserved += 1

main = git('show','origin/main:docs/WBS-6-kalite-olcumu.md').decode()
now = (ROOT/'docs/WBS-6-kalite-olcumu.md').read_text()
assert main.split('## 2. Performans:')[0]==now.split('## 2. Performans:')[0]
assert main[main.index('## 3. Kullanım'):]==now[now.index('## 3. Kullanım'):]

missing=[];checked=0
documents=[ROOT/'docs/WBS-6-kalite-olcumu.md',ROOT/'docs/WBS-6-performans-guncel-asli-ceren.md']
documents += [p for package in PACKAGES for p in package.glob('*.md')]
for path in documents+[ROOT/'docs/izlenebilirlik.md']:
    scan(str(path.relative_to(ROOT)),path.read_bytes())
for path in documents:
    for target in re.findall(r'\]\(([^)]+)\)',path.read_text()):
        if '://' in target or target.startswith('#'): continue
        dest=target.split('#')[0]
        if not dest: continue
        checked+=1
        if not (path.parent/dest).exists():
            if (path.parent/dest).resolve() in [(HERE/'MANIFEST.json').resolve(),(HERE/'delivery-validation.json').resolve()]:
                continue  # These two linked outputs are generated at the end of this validation.
            assert path.name=='WBS-6-kalite-olcumu.md' and ']('+target+')' in main,(path,target)
            missing.append({'file':str(path.relative_to(ROOT)),'target':target,'status':'pre_existing_other_owner'})

assert not findings, json.dumps(findings)
assert max(x['bytes'] for x in inventory)<50*1024**2
manifest={'files':inventory,'count':len(inventory),'bytes':sum(x['bytes'] for x in inventory),'largest':max(inventory,key=lambda x:x['bytes'])}
(HERE/'MANIFEST.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2)+'\n')
result={'new_package_files':manifest['count'],'new_package_bytes':manifest['bytes'],'largest_file':manifest['largest'],
    'preserved_original_evidence_files':preserved,'branch_history_blobs_scanned':len(set(blobs)),
    'secret_pattern_findings':findings,'other_owner_sections':'byte-identical to origin/main outside section2',
    'local_links_checked':checked,'pre_existing_missing_paths':missing,'new_missing_paths':0,
    'python_ast':'passed','limitations':'Pattern scan is not proof against all unknown secret formats; synthetic fixture credentials in scripts are intentional.'}
(HERE/'delivery-validation.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n')
print(json.dumps(result,ensure_ascii=False,indent=2))
