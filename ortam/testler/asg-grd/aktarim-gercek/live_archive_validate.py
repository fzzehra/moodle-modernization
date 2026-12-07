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

# This protocol only accepts the explicitly approved archive policy; raw rows remain private.
module_tables=['Assignments','Submissions','SubmissionRules','grd_assignment_grades','grd_categories','grd_items','grd_grades','file_blob','file_entry']
def counts():return {name:int(sql('target',f'SELECT count(*) FROM "{name}"')) for name in module_tables}
def snapshot():
    result={}
    for table in module_tables:
        raw=sql('target',f"SELECT coalesce(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]'::jsonb)::text FROM \"{table}\" t")
        result[table]=json.loads(raw)
    return result

def command(label,dry=False,only='asg.grd_file'):
    argv=['dotnet','/tools/cli/Moodle.Migration.dll','--source',cs('source'),'--target',cs('target'),'--only',only,'--source-filedir','/legacy','--target-filedir','/results/store','--approved-archive-directory','/results/archive','--offline-target','--clamav-host','wbs6-clamav','--report-dir','/results/'+label]
    if dry:argv.append('--dry-run')
    code=sdk(argv,label=label)
    report=json.loads((P/label/'report.json').read_text())
    steps=[{'name':s['Name'],'status':s['Status'],**{key:s['Result'][key] for key in ['SourceCount','Inserted','Updated','Skipped']},'lost_info_count':len(s['Result']['LostInfo']),'own_errors':s['Result']['Errors'] if s['Name']=='asg.grd_file' else [],'error_count':len(s['Result']['Errors'])} for s in report['Steps']]
    result={'label':label,'returncode':code,'success':report['Success'],'steps':steps,'module_target_counts':counts()}
    if code or not report['Success']:
        args.output.write_text(json.dumps({'full_acceptance':False,'failed_run':result,'source_tables':before,'source_all_tables_unchanged':fingerprint('source-after-failure')==before},indent=2)+'\n')
        raise RuntimeError('Import stopped safely; see public count-only failure evidence and private logs')
    return result

before=fingerprint('source-before')
prepare=sdk(['dotnet','/tools/probe/Moodle.MigrationProbe.dll'],json.dumps({'Target':cs('target'),'Source':'','Store':'/results/store','Filedir':'/legacy','Checkpoint':'prepare-schema'})+'\n','prepare')
assert prepare==0,'EF migration failed;private logs retained'
assert not any(counts().values()),'Use a fresh isolated target'
source_rows={r['table']:r['data'] for line in (P/'source-before.jsonl').read_text().splitlines() if (r:=json.loads(line))}
def rows(name):return source_rows['m_'+name]
runs=[command('dry',True)]
assert not any(counts().values()) and not (P/'archive').exists()
runs.append(command('first'))
first=snapshot()
(P/'target-after-first.json').write_text(json.dumps(first,sort_keys=True)+'\n');(P/'target-after-first.json').chmod(0o600)
expected={'Assignments':len(rows('assign')),'Submissions':sum(r['status']!='new' for r in rows('assign_submission')),'SubmissionRules':len(rows('assign_user_flags')),'grd_assignment_grades':len(rows('assign_grades')),'grd_categories':len(rows('grade_categories')),'grd_items':len(rows('grade_items')),'grd_grades':len(rows('grade_grades')),'file_blob':0,'file_entry':0}
assert counts()==expected,(counts(),expected)
for source_name,target_name in [('assign','Assignments'),('grade_categories','grd_categories'),('grade_items','grd_items'),('grade_grades','grd_grades'),('assign_grades','grd_assignment_grades')]:
    assert {r['id'] for r in rows(source_name)}=={r['Id'] for r in first[target_name]},source_name
assert {r['id'] for r in rows('assign_submission') if r['status']!='new'}=={r['Id'] for r in first['Submissions']}
source_submissions={r['id']:r for r in rows('assign_submission')}
source_texts={r['submission']:r['onlinetext'] for r in rows('assignsubmission_onlinetext')}
for record in first['Submissions']:
    original=source_submissions[record['Id']]
    assert record['Status']==original['status'] and record['Text']==source_texts.get(record['Id'],'')
    assert record['LearnerId']==original['userid'] and record['AssignmentId']==original['assignment']
    if original['status']=='submitted':
        events=[e for e in rows('logstore_standard_log') if e['eventname']==r'\mod_assign\event\assessable_submitted' and e['objecttable']=='assign_submission' and e['objectid']==record['Id']]
        assert len(events)==1 and int(dt.datetime.fromisoformat(record['SubmittedAt']).timestamp())==events[0]['timecreated']
    else:assert record['SubmittedAt'] is None
sequence=int(sql('target',"SELECT pg_sequence_last_value(pg_get_serial_sequence('\"Submissions\"','Id')::regclass)"));assert sequence>=max(source_submissions)
source_grades={r['id']:r for r in rows('grade_grades')}
assert all(r['RawScore']==source_grades[r['Id']]['rawgrade'] and r['FinalScore']==source_grades[r['Id']]['finalgrade'] for r in first['grd_grades'])

items={r['id']:r for r in rows('grade_items')}
assert all(r['MinScore']==items[r['Id']]['grademin'] and r['MaxScore']==items[r['Id']]['grademax'] for r in first['grd_items'])
assignments={r['Id']:r for r in first['Assignments']};courses={r['id'] for r in rows('course') if r['category']!=0};users={r['id'] for r in rows('user') if r['username']!='guest'}
assert all(r['CourseId'] in courses and any(cm['instance']==r['Id'] and cm['section']==r['SectionId'] and cm['course']==r['CourseId'] for cm in rows('course_modules')) for r in assignments.values())
assert all(r['AssignmentId'] in assignments and r['LearnerId'] in users for r in first['Submissions'])
assert all(r['AssignmentId'] in assignments and r['LearnerId'] in users and r['GraderId'] in users for r in first['grd_assignment_grades'])
target_items={r['Id']:r for r in first['grd_items']};target_categories={r['Id']:r for r in first['grd_categories']}
assert all(r['CourseId'] in courses and (r['CategoryId'] is None or target_categories[r['CategoryId']]['CourseId']==r['CourseId']) and (r['AssignmentId'] is None or assignments[r['AssignmentId']]['CourseId']==r['CourseId']) for r in target_items.values())
assert all(r['ItemId'] in target_items and r['LearnerId'] in users for r in first['grd_grades'])
assert all(r['AssignmentId'] in assignments and r['LearnerId'] in users for r in first['SubmissionRules'])
archive=next((P/'archive').iterdir());completion=json.loads((archive/'archive-complete.json').read_text());manifest=json.loads((archive/'manifest.json').read_text())
for f in manifest['files']:
    path=(archive/f['path']).resolve();assert path.is_relative_to(archive.resolve())
    data=path.read_bytes();assert len(data)==f['bytes'] and hashlib.sha256(data).hexdigest()==f['sha256']
d03=json.loads((archive/'d03.json').read_text());d09=json.loads((archive/'d09.json').read_text());d13=json.loads((archive/'d13.json').read_text())
assert d03==[r for r in rows('assign_submission') if r['status']=='new'] and len(d03)==4
assert completion['d09_notification_rows']==len([r for r in rows('assign') if r.get('sendstudentnotifications') is not None])==4
for record in d09:assert record['source'] in rows(record['table'])
file_rows={r['id']:r for r in rows('files')}
for record in d13:
    original=file_rows[record['source']['id']];assert original==record['source']
    assert record['context'] in rows('context')
    if record['directory_metadata']:continue
    data=(archive/record['archive_content']).read_bytes()
    assert hashlib.sha1(data,usedforsecurity=False).hexdigest()==original['contenthash']==record['moodle_sha1']
    assert hashlib.sha256(data).hexdigest()==record['sha256'] and len(data)==original['filesize']
assert completion['d13_files']==6 and completion['d13_directory_rows']==3
assert archive.stat().st_mode&0o777==0o700 and all(f.stat().st_mode&0o777==0o600 for f in archive.rglob('*') if f.is_file())
archive_hashes={str(f.relative_to(archive)):hashlib.sha256(f.read_bytes()).hexdigest() for f in archive.rglob('*') if f.is_file()}
runs.append(command('repeat'));assert snapshot()==first
runs.append(command('backfill-repeat',only='grd.item_backfill'));assert snapshot()==first
assert archive_hashes=={str(f.relative_to(archive)):hashlib.sha256(f.read_bytes()).hexdigest() for f in archive.rglob('*') if f.is_file()}
assert fingerprint('source-after-accepted')==before
assert all(s['Inserted']==0 and s['Updated']==0 for run in runs[2:] for s in run['steps'])
assert all(s['Inserted']==0 and s['Skipped']==4 for run in runs[1:] for s in run['steps'] if s['name']=='grd.item_backfill')
from collections import Counter
range_counts=Counter((r['MinScore'],r['MaxScore']) for r in first['grd_items'])
metadata_counts=Counter(r['table'] for r in d09)
receipt={'full_acceptance':True,'scope':'Actual isolated full-source import with explicitly approved D03/D09/D13 archive; does not claim live support for archived behavior or production cutover. Process interruption evidence is separate.','source_tables':before,'source_all_tables_unchanged':True,'runs':runs,'module_expected_counts':expected,'module_actual_counts':counts(),'target_row_sha256':{k:hashlib.sha256(json.dumps(v,sort_keys=True).encode()).hexdigest() for k,v in first.items()},'archive':{**completion,'location':str(archive.relative_to(ROOT)),'container_location':'/results/archive/'+archive.name,'format':'ceren-asg-archive-v1; UTF8JSON plus SHA256-addressed blobs;source.json,d03.json,d09.json,d13.json,manifest.json,archive-complete.json','access':'offline operator/owner only;Unixdirectories0700/files0600;no application endpoint;never Git','manifest_entries_verified':len(manifest['files']),'sha1_sha256_size_verified_files':6,'d03_original_rows_equal':True,'d09_all_metadata_rows_equal':True,'d09_records_by_table':dict(metadata_counts),'d09_enabled_notification_rows':sum(r.get('sendstudentnotifications')==1 for r in rows('assign')),'d13_original_metadata_equal':True,'repeat_byte_identical':True,'permissions_verified':True,'manifest_sha256':hashlib.sha256((archive/'manifest.json').read_bytes()).hexdigest()},'grade_ranges_preserved':[{'min':key[0],'max':key[1],'items':count} for key,count in sorted(range_counts.items())],'all_7_existing_items_unchanged_by_backfill':True,'backfill_existing_assignments':4,'backfill_created':0,'logical_relationships_verified':True,'source_submission_id_space_reserved':True,'original_submission_text_status_event_time_equal':True,'original_raw_final_grades_equal':True,'repeat_target_rows_byte_equivalent':True,'executed_binary_sha256':{f:hashlib.sha256((TOOLS/f).read_bytes()).hexdigest() for f in ['cli/Moodle.Migration.dll','cli/Moodle.Infrastructure.dll','probe/Moodle.MigrationProbe.dll']}}
args.output.write_text(json.dumps(receipt,indent=2)+'\n');print(json.dumps({'full_acceptance':True,'counts':counts(),'archive_counts':completion,'manifest_entries':len(manifest['files'])}))
