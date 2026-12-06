"""Actual CLI on an isolated cold Moodle snapshot. Never edits source or publishes row values."""
import argparse
import datetime as dt
import hashlib
import json
from pathlib import Path
import re
import subprocess

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[3]
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('--private-root',type=Path,required=True)
parser.add_argument('--tools-root',type=Path,required=True)
parser.add_argument('--output',type=Path,required=True)
args=parser.parse_args()
P=args.private_root.resolve();TOOLS=args.tools_root.resolve()
assert P.is_relative_to(ROOT/'coverage') and TOOLS.is_relative_to(ROOT/'coverage'),'Private paths must remain in ignored coverage'
assert not args.output.exists(),'Use a new evidence filename'
def env(kind):return dict(x.split('=',1) for x in (P/(kind+'.env')).read_text().splitlines() if '=' in x)
configs={kind:env(kind) for kind in ['source','target']}
def container(kind):return 'ceren-wbs4-real-'+kind
def sql(kind,query):
 v=configs[kind]
 r=subprocess.run(['docker','exec','-i',container(kind),'psql','-X','-v','ON_ERROR_STOP=1','-Aqt','-U',v.get('POSTGRES_USER','postgres'),'-d',v.get('POSTGRES_DB',v.get('POSTGRES_USER','postgres'))],input=query,text=True,capture_output=True,timeout=180)
 if r.returncode:raise RuntimeError('Private database query failed; no credentials/row values printed')
 return r.stdout.strip()
def fingerprint(label):
 names=sql('source',"SELECT tablename FROM pg_tables WHERE schemaname='public' AND left(tablename,2)='m_' ORDER BY tablename").splitlines()
 assert names and all(re.fullmatch('[a-z0-9_]+',n) for n in names)
 commands=['BEGIN TRANSACTION ISOLATION LEVEL REPEATABLE READ READ ONLY;','SET TIME ZONE UTC;']
 for n in names:commands.append(f"SELECT json_build_object('table','{n}','count',count(*),'data',coalesce(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]'::jsonb))::text FROM public.\"{n}\" t;")
 commands.append('COMMIT;');raw=sql('source','\n'.join(commands))
 f=P/(label+'.jsonl');f.write_text(raw+'\n');f.chmod(0o600)
 return {r['table']:{'rows':r['count'],'sha256':hashlib.sha256(line.encode()).hexdigest()} for line in raw.splitlines() if (r:=json.loads(line))}
def cs(kind):
 v=configs[kind];password=v['POSTGRES_PASSWORD'];assert not any(c in password for c in [';','"','\n'])
 return f"Host={container(kind)};Database={v.get('POSTGRES_DB',v['POSTGRES_USER'])};Username={v['POSTGRES_USER']};Password={password};Pooling=false"+(';Options=-c default_transaction_read_only=on' if kind=='source' else '')
def sdk(extra,input=None,label='process'):
 cmd=['docker','run','--rm','--network','wbs6-net','--cpus','2','--memory','2g','-i','-v',str(TOOLS)+':/tools:ro','-v',str(P)+':/results','-v',str(P/'filedir')+':/legacy:ro','mcr.microsoft.com/dotnet/sdk:10.0',*extra]
 with (P/(label+'.log')).open('w') as out:r=subprocess.run(cmd,input=input,text=True,stdout=out,stderr=subprocess.STDOUT,timeout=240)
 return r.returncode
before=fingerprint('source-before')
prepare=sdk(['dotnet','/tools/probe/Moodle.MigrationProbe.dll'],json.dumps({'Target':cs('target'),'Source':'','Store':'/results/store','Filedir':'/legacy','Checkpoint':'prepare-schema'})+'\n','prepare')
assert prepare==0,'Target EF migrations failed; inspect private logs'
module_tables=['Assignments','Submissions','SubmissionRules','grd_assignment_grades','grd_categories','grd_items','grd_grades','file_blob','file_entry']
def counts():
 return {name:int(sql('target',f'SELECT count(*) FROM "{name}"')) for name in module_tables}
initial=counts();assert not any(initial.values())
runs=[]
for label,dry in [('dry',True),('first',False),('repeat',False)]:
 command=['dotnet','/tools/cli/Moodle.Migration.dll','--source',cs('source'),'--target',cs('target'),'--only','asg.grd_file','--source-filedir','/legacy','--target-filedir','/results/store','--offline-target','--clamav-host','wbs6-clamav','--report-dir','/results/'+label]
 if dry:command+=['--dry-run']
 code=sdk(command,label=label)
 report=json.loads((P/label/'report.json').read_text())
 safe=[]
 for step in report['Steps']:
  result=step['Result']
  safe.append({'name':step['Name'],'status':step['Status'],**{key:result[key] for key in ['SourceCount','Inserted','Updated','Skipped']},'lost_info_count':len(result['LostInfo']),'error_count':len(result['Errors']),
    'own_errors':result['Errors'] if step['Name']=='asg.grd_file' else []})
 after=fingerprint('source-after-'+label);assert after==before,'Source Moodle rows changed'
 runs.append({'label':label,'returncode':code,'success':report['Success'],'started_at':report['StartedAt'],'finished_at':report['FinishedAt'],'steps':safe,'source_all_tables_unchanged':True,'module_target_counts':counts()})
 if not report['Success']:assert not any(counts().values()),'Blocked ASG snapshot wrote product rows'
result={'source':'Cold copy of stopped original Moodle volume,not benchmark password-modified DB;original untouched and source CLI enforces default_transaction_read_only','source_tables':before,'target':'Fresh isolated seed-disabled target;actual EF migrations','source_all_tables_unchanged':True,'initial_module_counts':initial,'runs':runs,'full_acceptance':all(r['success'] for r in runs),'executed_binary_sha256':{f:hashlib.sha256((TOOLS/f).read_bytes()).hexdigest() for f in ['cli/Moodle.Migration.dll','cli/Moodle.Infrastructure.dll','probe/Moodle.MigrationProbe.dll']},'scope':'Real full Moodle attempt;partial AUTH/CRS commits and lost-info are not full ASG/GRD/FILE acceptance. Raw reports/rows/credentials remain private. No scope narrowing or data-loss decision.'}
args.output.write_text(json.dumps(result,indent=2)+'\n');print(json.dumps({'source_tables':len(before),'returncodes':[r['returncode'] for r in runs],'full_acceptance':result['full_acceptance'],'own_errors':[s['own_errors'] for r in runs for s in r['steps'] if s['name']=='asg.grd_file']}))
