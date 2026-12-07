"""Actual CLI on an isolated cold Moodle snapshot. Never edits source or publishes row values."""
import argparse
import os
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
parser.add_argument('--baseline',type=Path,required=True)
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
 cmd=['docker','run','--rm','--user',f'{os.getuid()}:{os.getgid()}','-e','DOTNET_CLI_HOME=/tmp','--network','wbs6-net','--cpus','2','--memory','2g','-i','-v',str(TOOLS)+':/tools:ro','-v',str(P)+':/results','-v',str(P/'filedir')+':/legacy:ro','mcr.microsoft.com/dotnet/sdk:10.0',*extra]
 with (P/(label+'.log')).open('w') as out:r=subprocess.run(cmd,input=input,text=True,stdout=out,stderr=subprocess.STDOUT,timeout=240)
 return r.returncode

import select
import time
base=json.loads(args.baseline.read_text());assert base['full_acceptance']
module_tables=list(base['module_actual_counts'])
def counts():return {t:int(sql('target',f'SELECT count(*) FROM "{t}"')) for t in module_tables}
def hashes():
    result={}
    for t in module_tables:
        raw=sql('target',f"SELECT coalesce(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]'::jsonb)::text FROM \"{t}\" t")
        result[t]=hashlib.sha256(json.dumps(json.loads(raw),sort_keys=True).encode()).hexdigest()
    return result

def cli(label,only='asg.grd_file'):
    code=sdk(['dotnet','/tools/cli/Moodle.Migration.dll','--source',cs('source'),'--target',cs('target'),'--only',only,'--source-filedir','/legacy','--target-filedir','/results/store','--approved-archive-directory','/results/archive','--offline-target','--clamav-host','wbs6-clamav','--report-dir','/results/'+label],label=label)
    report=json.loads((P/label/'report.json').read_text());assert code==0 and report['Success'],'Private CLI report retained; no acceptance claimed'
    return {'exit':code,'steps':[{'name':s['Name'],'status':s['Status'],**{k:s['Result'][k] for k in ['SourceCount','Inserted','Updated','Skipped']},'error_count':len(s['Result']['Errors'])} for s in report['Steps']]}

root=P;results=[]
for index,point in enumerate(['after-archive-blobs','after-commit-before-map']):
    previous='ceren-wbs4-real-target-accepted-archive' if index==0 else 'ceren-wbs4-real-target-after-archive-kill'
    subprocess.run(['docker','stop',container('target')],check=True,stdout=subprocess.DEVNULL)
    subprocess.run(['docker','rename',container('target'),previous],check=True)
    volume='ceren-wbs4-approved-archive-kill-'+str(index)+'-20261208'
    subprocess.run(['docker','volume','create',volume],check=True,stdout=subprocess.DEVNULL)
    subprocess.run(['docker','run','-d','--name',container('target'),'--network','wbs6-net','--cpus','1','--memory','768m','--env-file',str(root/'target.env'),'-v',volume+':/var/lib/postgresql/data','postgres:17'],check=True,stdout=subprocess.DEVNULL)
    P=root/point;P.mkdir(mode=0o700)
    for kind in ['source','target']:(P/(kind+'.env')).write_bytes((root/(kind+'.env')).read_bytes());(P/(kind+'.env')).chmod(0o600)
    import shutil
    shutil.copytree(root/'filedir',P/'filedir')
    for attempt in range(30):
        if subprocess.run(['docker','exec',container('target'),'pg_isready','-U',configs['target']['POSTGRES_USER']],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL).returncode==0:break
        time.sleep(0.3)
    before=fingerprint('source-before');assert before==base['source_tables']
    prepare=sdk(['dotnet','/tools/probe/Moodle.MigrationProbe.dll'],json.dumps({'Target':cs('target'),'Source':'','Store':'/results/store','Filedir':'/legacy','Checkpoint':'prepare-schema'})+'\n','prepare');assert prepare==0
    prereq=cli('prerequisites','auth.users,auth.roles,crs.categories,crs.courses,crs.sections,crs.enrolments');assert not any(counts().values())
    cmd=['docker','run','--rm','--user',f'{os.getuid()}:{os.getgid()}','-e','DOTNET_CLI_HOME=/tmp','--name','ceren-wbs4-real-interruption','--network','wbs6-net','--cpus','2','--memory','2g','-i','-v',str(TOOLS)+':/tools:ro','-v',str(P)+':/results','-v',str(P/'filedir')+':/legacy:ro','mcr.microsoft.com/dotnet/sdk:10.0','dotnet','/tools/probe/Moodle.MigrationProbe.dll']
    child=subprocess.Popen(cmd,stdin=subprocess.PIPE,stdout=subprocess.PIPE,stderr=subprocess.PIPE,text=True)
    try:
        child.stdin.write(json.dumps({'Target':cs('target'),'Source':cs('source'),'Store':'/results/store','Filedir':'/legacy','Checkpoint':point,'Archive':'/results/archive','ClamHost':'wbs6-clamav'})+'\n');child.stdin.flush()
        ready=select.select([child.stdout],[],[],90)[0];assert ready,'Checkpoint not reached; private state retained'
        line=child.stdout.readline().strip();assert line==point,'Probe failed before checkpoint; no acceptance claimed'
        subprocess.run(['docker','kill','--signal','KILL','ceren-wbs4-real-interruption'],check=True,stdout=subprocess.DEVNULL)
        child.wait(timeout=30);assert child.returncode==137
    finally:
        if child.poll() is None:subprocess.run(['docker','kill','ceren-wbs4-real-interruption'],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL);child.wait(timeout=30)
    after_kill=counts();assert after_kill==(dict.fromkeys(module_tables,0) if index==0 else base['module_actual_counts'])
    own_maps_before=int(sql('target',"SELECT count(*) FROM migration_id_map WHERE entity LIKE 'asg.%' OR entity LIKE 'grd.%' OR entity='file.entries'"));assert own_maps_before==0
    marker_before=list((P/'archive').glob('*/archive-complete.json'));assert bool(marker_before)==(index==1)
    resumed=cli('resumed');assert hashes()==base['target_row_sha256']
    repeated=cli('repeat');assert hashes()==base['target_row_sha256'] and all(s['Inserted']==s['Updated']==0 for s in repeated['steps'])
    archive=next((P/'archive').iterdir());manifest=json.loads((archive/'manifest.json').read_text())
    for f in manifest['files']:
        path=(archive/f['path']).resolve();assert path.is_relative_to(archive.resolve());data=path.read_bytes();assert hashlib.sha256(data).hexdigest()==f['sha256'] and len(data)==f['bytes']
    for row in json.loads((archive/'d13.json').read_text()):
        if row['directory_metadata']:continue
        data=(archive/row['archive_content']).read_bytes();assert hashlib.sha1(data,usedforsecurity=False).hexdigest()==row['moodle_sha1'] and hashlib.sha256(data).hexdigest()==row['sha256']
    complete=json.loads((archive/'archive-complete.json').read_text());assert complete['d03_rows']==4 and complete['d09_notification_rows']==4 and complete['d13_files']==6
    assert hashlib.sha256((archive/'manifest.json').read_bytes()).hexdigest()==base['archive']['manifest_sha256']
    assert fingerprint('source-after-resume')==before
    results.append({'checkpoint':point,'real_cli_prerequisites':prereq,'child_exit':137,'scanner':'actual ClamAV at wbs6-clamav;no fake scanner','module_counts_after_kill':after_kill,'own_id_maps_before_resume':own_maps_before,'archive_marker_before_resume':bool(marker_before),'resumed':resumed,'repeated':repeated,'final_counts':counts(),'target_rows_equal_accepted_baseline':True,'archive_sha1_sha256_manifest_equal_baseline':True,'source_499_tables_unchanged':True,'archive_counts':complete,'archive_location':str(archive.relative_to(ROOT)),'target_volume_preserved':volume})
args.output.write_text(json.dumps({'accepted':True,'baseline':str(args.baseline),'real_source_interruptions':results,'scope':'two separate fresh targets with original readonly Moodle source;all previous targets retained'},indent=2)+'\n');print(json.dumps({'accepted':True,'checkpoints':[r['checkpoint'] for r in results]}))
