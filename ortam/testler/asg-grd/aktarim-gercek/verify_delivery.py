"""Static verification of executed migration evidence; sends no load and imports no data."""
import hashlib
import json
from pathlib import Path
import re
import subprocess

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[3]
def load(name):return json.loads((HERE/name).read_text())
def git(*args):return subprocess.check_output(['git',*args],cwd=ROOT)
approved=(HERE/'evidence/approved-archive-test-results.json').exists()
latest=(HERE/'evidence/sonar-fix-test-results.json').exists()
retry=(HERE/'evidence/compatible-retry-test-results.json').exists()
current=(HERE/'evidence/current-test-results.json').exists()
tests=load('evidence/approved-archive-test-results.json')['cohorts']['latest'] if approved else load('evidence/sonar-fix-test-results.json' if latest else 'evidence/compatible-retry-test-results.json' if retry else 'evidence/current-test-results.json' if current else 'evidence/test-results.json')
for report,expected in [('migration.trx',13 if approved else 92 if retry else 78 if current else 55),('migration-unit.trx',20 if approved else 8)]:
    counts=tests['tests'][report]['counts']
    assert int(counts['total'])==int(counts['passed'])==expected
    assert int(counts['failed'])==int(counts['notExecuted'])==0
for path,digest in tests['source_hashes'].items():
    assert hashlib.sha256((ROOT/path).read_bytes()).hexdigest()==digest,path
case_prefix='evidence/approved-archive-regression/' if approved else 'evidence/sonar-fix/' if latest else 'evidence/compatible-retry/' if retry else 'evidence/upstream-20261206/' if current else 'evidence/'
assert len(load('mapping-bridge.json')['rows'])==40
for number in range(1,20):
    case=load(f'{case_prefix}F{number:02}.json')
    if number in [7,8,11,12,13,14,15,16,17]:
        assert case['outcome']=='blocked_without_product_writes'
        assert all(n==0 for n in case['counts'].values())
    else:
        assert case['first']['Success'] and case['second']['Success']
        step=next(s for s in case['second']['Steps'] if s['Name']=='asg.grd_file')
        assert step['Result']['Inserted']==step['Result']['Updated']==0
for name in ['after-staging','after-commit-before-map']:
    case=load(case_prefix+'kill-'+name+'.json')
    assert case['child_exit']!=0 and case['journal_identified_all_content'] and case['resumed']['Success']
scanner=load(case_prefix+'real-clamav.json')
assert scanner['clean_import_passed'] and scanner['eicar_denied_before_store'] and scanner['product_rows_after_eicar']==0

if current:
    for number in range(1,20):
        case=load(f'{case_prefix}real-upstream-F{number:02}.json')
        assert case['source_unchanged']
        prereq=[s for s in case['first']['Steps'] if s['Name']!='asg.grd_file']
        assert len(prereq)==6 and all(s['Status'] in (0,'Succeeded') for s in prereq)
    cli=load(case_prefix+'shared-cli.json')
    assert cli['real_cli_process'] and cli['dry_exit']==cli['first_exit']==cli['second_exit']==0
    live=load('evidence/live-moodle-20261206.json')
    assert live['source_all_tables_unchanged'] and len(live['source_tables'])==499
    assert not live['full_acceptance'] and all(r['returncode']==1 and not any(r['module_target_counts'].values()) for r in live['runs'])
    maps=load('evidence/identity-maps-live-20261206.json')['entities']
    assert sum(r['entries'] for r in maps)==62 and all(r['ids_preserved'] for r in maps)
    files=load('evidence/decisions-live-20261206.json')['decisions']['D12']
    assert files['physical_files_checked']==6 and files['failed']==0

if retry:
    new=load('evidence/live-moodle-compatible-retry.json')
    assert new['source_tables']==live['source_tables'] and new['source_all_tables_unchanged']
    assert not new['full_acceptance'] and all(r['returncode']==1 and not any(r['module_target_counts'].values()) for r in new['runs'])
    assert all(any('assign.sendstudentnotifications' in error for step in r['steps'] for error in step['own_errors']) for r in new['runs'])
    decisions=load('evidence/compatible-retry-decisions.json')
    assert decisions['D04']['format1_rows']==decisions['D04']['literal_safe_rows']==10
    assert decisions['D09_order']['items']==7 and all(c['existing_id_order_matches_source'] for c in decisions['D09_order']['courses'])
    for name,accepted in [('literal-html-supported',True),('grade-order-preserved',True),('grade-order-blocked',False),('inactive-settings-none',True),('inactive-settings-notifications',False),('inactive-settings-timelimit',False),('inactive-settings-anonymous',False),('inactive-settings-attempts',False)]:
        assert load(case_prefix+name+'.json')['accepted']==accepted,name

if approved:
    regression=load('evidence/approved-archive-test-results.json')['cohorts']['regression']
    assert int(regression['tests']['migration.trx']['counts']['passed'])==159
    accepted=load('evidence/approved-archive-live-final.json')
    assert accepted['full_acceptance'] and accepted['source_all_tables_unchanged'] and len(accepted['source_tables'])==499
    assert accepted['module_actual_counts']==accepted['module_expected_counts']
    assert accepted['archive']['d03_rows']==4 and accepted['archive']['d09_notification_rows']==4 and accepted['archive']['d13_files']==6
    assert accepted['archive']['d09_metadata_rows']==199 and accepted['archive']['d13_directory_rows']==3 and accepted['archive']['distinct_blobs']==5
    assert accepted['all_7_existing_items_unchanged_by_backfill'] and accepted['backfill_created']==0
    assert all(r['success'] and r['returncode']==0 for r in accepted['runs'])
    interruption=load('evidence/approved-archive-live-interruptions.json')
    assert interruption['accepted'] and len(interruption['real_source_interruptions'])==2
    for case in interruption['real_source_interruptions']:
        assert case['child_exit']==137 and case['own_id_maps_before_resume']==0 and case['source_499_tables_unchanged']
        assert case['target_rows_equal_accepted_baseline'] and case['archive_sha1_sha256_manifest_equal_baseline']
    for label in ['attempt1','attempt2']:
        previous=load('evidence/approved-archive-live-'+label+'.json')
        assert not previous['full_acceptance'] and not any(previous['failed_run']['module_target_counts'].values())

for name,start,end in [('WBS-4-yeni-islevler-aktarim.md','## 5. Veri aktarımı 2','## 6. Dosya geri alma'),('WBS-7-surec-modeli.md','## 4. Karar ve kontrol listeleri','## 5. Nihai proje raporu')]:
    path='docs/'+name;before=git('show','origin/main:'+path).decode();now=(ROOT/path).read_text()
    assert before[:before.index(start)]==now[:now.index(start)],name
    assert before[before.index(end):]==now[now.index(end):],name
preserved=[]
old=ROOT/'ortam/testler/asg-grd/aktarim-hazirlik'
for path in [old/'fixtures.json',old/'mappings.json',old/'manifest.json',*old.glob('filedir/**/*')]:
    if not path.is_file():continue
    relative=str(path.relative_to(ROOT));assert path.read_bytes()==git('show','feccfac:'+relative),relative
    preserved.append(relative)

files=[];findings=[];links=0
patterns=[rb'-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----',rb'\b(?:gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{40,})\b',rb'\b(?:AKIA|ASIA)[A-Z0-9]{16}\b',rb'\beyJ[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}\b',rb'(?i)(?:MoodleSession|\.AspNetCore\.Identity\.Application)=[A-Za-z0-9%_.-]{20,}']
owned=[*HERE.rglob('*'),*old.glob('*.md'),old/'verify.py',ROOT/'docs/WBS-4-yeni-islevler-aktarim.md',ROOT/'docs/WBS-7-surec-modeli.md',ROOT/'docs/izlenebilirlik.md',*ROOT.glob('src/Moodle.Infrastructure/Migration/Asg/*.cs'),ROOT/'tests/Moodle.IntegrationTests/AsgMigrationTests.cs',ROOT/'tests/Moodle.MigrationProbe/Program.cs']
for path in owned:
    if not path.is_file() or path.name in ['manifest.json','delivery-validation.json']:continue
    data=path.read_bytes();relative=str(path.relative_to(ROOT))
    for pattern in patterns:
        if re.search(pattern,data):findings.append(relative)
    if path.is_relative_to(HERE):files.append({'path':str(path.relative_to(HERE)),'bytes':len(data),'sha256':hashlib.sha256(data).hexdigest()})
    if path.suffix=='.md':
        for target in re.findall(r'\]\(([^)]+)\)',data.decode()):
            if '://' in target or target.startswith('#'):continue
            dest=target.split('#')[0]
            if not dest:continue
            links+=1
            expected=(HERE/'manifest.json').resolve()
            assert (path.parent/dest).exists() or (path.parent/dest).resolve()==expected,(relative,target)
assert not findings,findings
(HERE/'manifest.json').write_text(json.dumps({'files':files,'scope':'Runtime package excluding this manifest and delivery-validation.json; source code hashes are in test-results.json'},indent=2)+'\n')
result={'integration_passed':13 if approved else 92 if retry else 78 if current else 55,'runner_unit_passed':8,'skipped':0,'original_fixture_files_unchanged':preserved,'mapping_rows':40,'fixture_cases':19,'source_hashes_match':True,'two_process_kill_recoveries':True,'other_owner_sections':'byte-identical outside WBS4 section5 and WBS7 section4','markdown_paths_checked':links,'secret_pattern_findings':findings,'full_legacy_acceptance':'accepted for the isolated original snapshot with approved private archive;production cutover and archived behavior activation not claimed' if approved else 'open; real upstream succeeded, remaining D03/D09/D13 representation/behavior/area decisions; literal D04 and matching grade order resolved for actual source' if current else 'open; real upstream import and data representation decisions required','limitations':'Pattern scan is not a guarantee against all unknown secret formats; test times are not active AI effort.'}
if approved:
    result.update(regression_integration_passed=159,targeted_final_integration_passed=13,unit_total_passed=20,real_source_process_kill_recoveries=2,archive_contents_in_git=False)
(HERE/'delivery-validation.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n')
print(json.dumps(result,ensure_ascii=False,indent=2))
