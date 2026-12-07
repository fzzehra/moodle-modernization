"""Read-only inventory of the private full Moodle snapshot; publishes no user/name/text values."""
import argparse
from collections import Counter
from decimal import Decimal
import hashlib
import json
from pathlib import Path
import re
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('--snapshot',type=Path,required=True);parser.add_argument('--filedir',type=Path,required=True);parser.add_argument('--output',type=Path,required=True)
a=parser.parse_args();assert not a.output.exists()
tables={r['table']:r['data'] for line in a.snapshot.read_text().splitlines() if (r:=json.loads(line,parse_float=Decimal))}
def rows(name):return tables.get('m_'+name,[])
assign=rows('assign');subs=rows('assign_submission');files=rows('files');items=rows('grade_items');grades=rows('grade_grades');ag=rows('assign_grades')
projection=(Path(__file__).resolve().parents[4]/'src/Moodle.Infrastructure/Migration/Asg/AsgMigrationProjection.cs').read_text()
allowed=dict(re.findall(r'\["([^"\n]+)"\]="([^"\n]*)"',projection))
unknown={}
for table,fields in allowed.items():
 counter=Counter(k for row in rows(table) for k,v in row.items() if v is not None and k not in fields.split())
 if counter:unknown[table]=dict(counter)
checks=[]
for f in files:
 if f['filename']=='.':continue
 h=f['contenthash'];assert re.fullmatch('[0-9a-f]{40}',h)
 p=a.filedir/h[:2]/h[2:4]/h
 record={'source_file_id':f['id'],'exists':p.is_file(),'declared_bytes':f['filesize']}
 if p.is_file():
  data=p.read_bytes();record.update({'actual_bytes':len(data),'source_sha1_matches':hashlib.sha1(data,usedforsecurity=False).hexdigest()==h,'sha256':hashlib.sha256(data).hexdigest(),'size_matches':len(data)==f['filesize']})
 checks.append(record)
submitted=[s for s in subs if s['status']=='submitted'];matched=0
for s in submitted:
 ev=[e for e in rows('logstore_standard_log') if e['eventname']==r'\mod_assign\event\assessable_submitted' and e['objecttable']=='assign_submission' and e['objectid']==s['id']]
 ass=next(x for x in assign if x['id']==s['assignment'])
 if len(ev)==1:
  e=ev[0];context=next((c for c in rows('context') if c['id']==e['contextid']),None)
  if e['userid']==s['userid'] and e['courseid']==ass['course'] and e['timecreated']>0 and context and context['contextlevel']==70 and any(cm['id']==context['instanceid'] and cm['instance']==ass['id'] for cm in rows('course_modules')):matched+=1
facts={
'D01':{'nonzero_submission_attempts':sum(s['attemptnumber']!=0 or s['latest']!=1 for s in subs),'nonzero_grade_attempts':sum(s['attemptnumber']!=0 for s in ag)},
'D02':{'group_assignments':sum(bool(r['teamsubmission']) for r in assign),'group_submissions':sum(bool(r['groupid']) for r in subs)},
'D03':{'statuses':dict(Counter(s['status'] for s in subs)),'new_rows':sum(s['status']=='new' for s in subs)},
'D04':{'rich_assignment_formats':sum(r['introformat']!=0 for r in assign),'rich_submission_formats':sum(r['onlineformat']!=0 for r in rows('assignsubmission_onlinetext')),'embedded_assignment_references':sum('@@PLUGINFILE@@' in r['intro'] for r in assign)},
'D05':{'submitted_rows':len(submitted),'unique_matching_source_events':matched,'unmatched_or_ambiguous':len(submitted)-matched},
'D06':{'contract':'Real AUTH/CRS steps and sections/enrolment maps tested in19fixtures and real CLI;no fabricated prerequisites','assignment_section_relationships':len(assign)},
'D07':{'negative_assignment_scores':sum(r['grade'] is not None and r['grade']<0 for r in ag),'scale_assignments':sum(r['grade']<0 for r in assign),'non_numeric_grade_items':sum(r['gradetype']!=1 for r in items),'negative_grade_values':sum(r.get(k) is not None and r[k]<0 for r in grades for k in ['rawgrade','finalgrade'])},
'D08':{'locked_items':sum(bool(r['locked']) for r in items),'locked_or_overridden_grades':sum(bool(r['locked']) or bool(r['overridden']) for r in grades)},
'D09':{'nonnull_unmapped_fields':unknown,'grade_sort_orders_without_target':sum(r['sortorder']!=0 for r in items)},
'D10':{'nested_file_paths':sum(r['filepath']!='/' for r in files if r['filename']!='.')},
'D11':{'external_references':sum(bool(r.get('referencefileid')) for r in files)},
'D12':{'physical_files_checked':len(checks),'failed':sum(not r['exists'] or not r.get('source_sha1_matches') or not r.get('size_matches') for r in checks),'files':checks,'target_transfer':'not claimed;ASG snapshot blocked;F03/F04/F09/F10 cover successful source/target SHA1/SHA256 cases'},
'D13':{'areas':[{'component':k[0],'area':k[1],'rows':n} for k,n in sorted(Counter((r['component'],r['filearea']) for r in files).items())],'directory_metadata_rows':sum(r['filename']=='.' for r in files),'supported_submission_file_rows':sum(r['component']=='assignsubmission_file' and r['filearea']=='submission_files' and r['filename']!='.' for r in files)}}
result={'source_snapshot':'private full original Moodle cold copy;values/names/passwords excluded','decisions':facts,'policy':'No data-loss choice approved by inventory. Zero occurrence means no current-source blocker for that condition, not general support. Full acceptance remains false if full live CLI fails.'}
a.output.write_text(json.dumps(result,indent=2)+'\n')
print(json.dumps({'D03':facts['D03'],'D04':facts['D04'],'D05':facts['D05'],'D12_checked':len(checks),'D12_failed':facts['D12']['failed'],'D13':facts['D13']}))
