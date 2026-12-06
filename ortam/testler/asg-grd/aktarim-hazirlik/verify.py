"""Read-only fixture/schema checks. Does not import data or contact databases."""
import argparse
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import re
import subprocess
import xml.etree.ElementTree as ET


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--moodle-root', type=Path, help='Optional pinned Moodle public/ checkout')
    parser.add_argument('--output', type=Path, help='Optional JSON validation report')
    parser.add_argument('--document-base-ref', help='Current shared-document baseline; schema snapshots remain pinned')
    args = parser.parse_args()
    folder = Path(__file__).resolve().parent
    repo = folder.parents[3]
    load = lambda name: json.loads((folder / name).read_text(encoding='utf-8'))
    schema, mappings = load('schema-evidence.json'), load('mappings.json')
    fixtures, manifest = load('fixtures.json')['cases'], load('manifest.json')
    checks = []

    def check(name, ok):
        checks.append({'check': name, 'passed': bool(ok)})

    digest = lambda data, algorithm: hashlib.new(algorithm, data).hexdigest()
    check('mapping groups A-G', set(x['group'] for x in mappings) == set('ABCDEFG'))
    for i, row in enumerate(mappings):
        source = schema['source_tables'][row['source_table']]['fields']
        target = schema['target_classes'][row['target_class']]['properties']
        check(f'mapping {i+1}: source and target fields exist',
              set(row['source_fields']) <= set(source) and set(row['target_fields']) <= set(target))
    for name, expected in schema['target_files'].items():
        check(f'target source hash: {name}', digest((repo / name).read_bytes(), 'sha256') == expected)
    if args.moodle_root:
        for name, expected in schema['source_files'].items():
            check(f'Moodle source hash: {name}', digest((args.moodle_root / name).read_bytes(), 'sha256') == expected)
        for name, table in schema['source_tables'].items():
            current = ET.parse(args.moodle_root / table['file']).find(f'.//TABLE[@NAME="{name}"]')
            actual = {f.attrib['NAME']: f.attrib for f in current.findall('./FIELDS/FIELD')}
            check(f'Moodle XML field snapshot: {name}', actual == table['fields'])
    table_classes = {x['target_table']: x['target_class'] for x in mappings}
    hashes = {x['expected_sha1']: x for x in manifest}
    for item in manifest:
        path = folder / item['path']
        expected_path = 'filedir/' + item['expected_sha1'][:2] + '/' + item['expected_sha1'][2:4] + '/' + item['expected_sha1']
        check(f'manifest {item["id"]}: addressed path', item['path'] == expected_path)
        if item['state'] == 'missing':
            check('missing fixture is actually absent', not path.exists())
            continue
        data = path.read_bytes()
        actual = (digest(data, 'sha1'), digest(data, 'sha256'), len(data))
        expected_actual = (item['actual_sha1'], item['actual_sha256'], item['actual_size'])
        check(f'manifest {item["id"]}: actual bytes match recorded hashes/size', actual == expected_actual)
        original = (item['expected_sha1'], item['expected_sha256'], item['expected_size'])
        check(f'manifest {item["id"]}: declared valid/corrupt status',
              (actual == original) if item['state'] == 'valid' else (actual[0] != original[0] and actual[2] != original[2]))
    check('19 unique mandatory fixtures', [c['id'] for c in fixtures] == [f'F{x:02}' for x in range(1, 20)])
    for case in fixtures:
        name, expected, source = case['id'], case['expected'], case['source']
        records = expected['records']
        check(name + ': design only and synthetic', case['executed_import'] is False and case['synthetic_only'] is True)
        check(name + ': source counts', expected['source_row_counts'] == {t: len(v) for t, v in source.items()})
        check(name + ': target counts', expected['counts'] == {t: len(v) for t, v in records.items()})
        check(name + ': declared acceptance', bool(case['acceptance']))
        for table, values in source.items():
            check(name + ': source field names ' + table,
                  all(set(row) <= set(schema['source_tables'][table]['fields']) for row in values))
        for table, values in records.items():
            props = schema['target_classes'][table_classes[table]]['properties']
            check(name + ': target field names ' + table, all(set(row) <= set(props) for row in values))
        blocked = expected['classification'].startswith('blocked')
        if blocked:
            check(name + ': blocked design has no accepted rows', not any(records.values()) and bool(expected['reason']))
        else:
            assignments = {a['Id']: a for a in records['Assignments']}
            for a in assignments.values():
                check(name + ': assignment ID versus section ordinal', a['SectionId'] == 501 and a['CourseId'] == 41)
                check(name + ': assignment nullable date order',
                      all(a[x] is None or a[y] is None or a[x] <= a[y]
                          for x, y in [('OpensAt', 'DueAt'), ('DueAt', 'CutoffAt'), ('OpensAt', 'CutoffAt')]))
            for s in records['Submissions']:
                entries = [e for e in records['file_entry'] if e['ItemId'] == s['Id'] and e['Name'] != '.' and e['DeletedAt'] is None]
                check(name + ': submission CHECK and FK', s['AssignmentId'] in assignments and
                      s['LearnerId'] in case['prerequisites']['users'] and s['Attempt'] == 0 and s['Version'] > 0 and
                      bool(s['Text'].strip() or s['FileCount']) and s['FileCount'] == len(entries) and
                      ((s['Status'] == 'draft' and s['SubmittedAt'] is None) or (s['Status'] == 'submitted' and s['SubmittedAt'] is not None)))
                raw = next(x for x in source['assign_submission'] if x['id'] == s['Id'])
                check(name + ': exact UTC modified time', datetime.fromtimestamp(raw['timemodified'], timezone.utc).isoformat().replace('+00:00', 'Z') == s['UpdatedAt'])
                plugins = [p for p in source['assignsubmission_file'] if p['submission'] == s['Id']]
                check(name + ': source file plugin count', not plugins or plugins[0]['numfiles'] == s['FileCount'])
            for rule in records['SubmissionRules']:
                check(name + ': rule references', rule['AssignmentId'] in assignments and rule['LearnerId'] in case['prerequisites']['users'])
            for grade in records['grd_assignment_grades']:
                check(name + ': assignment grade references', grade['AssignmentId'] in assignments and
                      grade['LearnerId'] in case['prerequisites']['users'] and grade['GraderId'] in case['prerequisites']['users'] and grade['Attempt'] == 0)
            categories = {x['Id']: x for x in records['grd_categories']}
            items = {x['Id']: x for x in records['grd_items']}
            for category in categories.values():
                check(name + ': category course and parent', category['CourseId'] in case['prerequisites']['courses'] and
                      (category['ParentId'] is None or category['ParentId'] in categories))
            for item in items.values():
                check(name + ': grade item constraints', item['CourseId'] in case['prerequisites']['courses'] and
                      item['MinScore'] <= item['MaxScore'] and
                      (item['CategoryId'] is None or categories[item['CategoryId']]['CourseId'] == item['CourseId']) and
                      (item['AssignmentId'] is None or item['AssignmentId'] in assignments))
            for grade in records['grd_grades']:
                check(name + ': learner grade references', grade['ItemId'] in items and grade['LearnerId'] in case['prerequisites']['users'])
            blobs = {b['ContentHash']: b for b in records['file_blob']}
            for entry in records['file_entry']:
                raw = next(x for x in source['files'] if x['id'] == entry['Id'])
                item = hashes[raw['contenthash']]
                check(name + ': metadata context/item/owner/hash',
                      entry['ContextId'] == 101 and entry['ItemId'] == 201 and entry['OwnerUserId'] == raw['userid'] and
                      entry['Component'] == 'mod_assign' and entry['Area'] == 'submission' and
                      entry['ContentHash'] == item['expected_sha256'] and entry['ContentHash'] in blobs and
                      entry['SizeBytes'] == blobs[entry['ContentHash']]['SizeBytes'] == item['expected_size'] and item['state'] == 'valid')
            tuples = [(e['ContextId'], e['Component'], e['Area'], e['ItemId'], e['Path'], e['Name']) for e in records['file_entry']]
            check(name + ': metadata unique tuple', len(tuples) == len(set(tuples)))
        check(name + ': physical counts distinct from metadata', expected['unique_physical_contents'] == len(set(expected['content_hashes'])) == len(records['file_blob']))
    cases = {c['id']: c for c in fixtures}
    g = cases['F07']['expected']['records']['grd_assignment_grades']
    check('null versus zero and pending sentinel decision', g[0]['Score'] is None and g[1]['Score'] == 0 and 'D07' in cases['F07']['open_decisions'])
    g = cases['F08']['expected']['records']['grd_grades']
    check('locked override and true source null retained', g[0]['RawScore'] == 0 and g[0]['FinalScore'] == 12 and g[0]['Locked'] and g[0]['Overridden'] and g[1]['RawScore'] is None and g[1]['FinalScore'] is None)
    check('dedup two metadata one physical content', cases['F09']['expected']['counts']['file_entry'] == 2 and cases['F09']['expected']['unique_physical_contents'] == 1)
    check('second run design has zero inserts', all(v == 0 for v in cases['F18']['expected']['new_rows_on_second_run'].values()))
    check('interruption not claimed executed', cases['F19']['fault_injection']['only_design'] is True)
    check('negative fixture missing learner is real', cases['F13']['source']['assign_submission'][0]['userid'] not in cases['F13']['prerequisites']['users'])
    check('negative fixture multi-attempt is real', {s['attemptnumber'] for s in cases['F14']['source']['assign_submission']} == {0, 1})
    check('negative fixture group is real', cases['F15']['source']['assign_submission'][0]['groupid'] > 0)
    check('negative fixture unsupported area is real', cases['F16']['source']['files'][0]['filearea'] != 'submission_files')
    paths = cases['F17']['source']['files']
    check('negative fixture flattening collision is real', paths[0]['filename'] == paths[1]['filename'] and paths[0]['filepath'] != paths[1]['filepath'])
    # Ensure only the owner's section changed in the common WBS document.
    doc = repo / 'docs/WBS-4-yeni-islevler-aktarim.md'
    baseline = subprocess.check_output(['git', 'show', (args.document_base_ref or schema['target_commit']) + ':docs/WBS-4-yeni-islevler-aktarim.md'], cwd=repo, text=True)
    remove_section = lambda t: re.sub(r'(?ms)^## 5\. Veri aktarımı 2 \(Aslı Ceren\).*?(?=^## 6\.)', '<CEREN_SECTION>\n', t)
    current = doc.read_text(encoding='utf-8')
    check('common WBS4 other sections byte-equivalent text', remove_section(baseline) == remove_section(current))
    for markdown in [doc, *sorted(folder.glob('*.md'))]:
        for link in re.findall(r'\]\(([^)]+)\)', markdown.read_text(encoding='utf-8')):
            if '://' in link or link.startswith('#'):
                continue
            target = markdown.parent / link.split('#')[0]
            # The report may link to itself on its first generation. A failed
            # output write still raises an exception below and fails the run.
            generated_report = args.output is not None and target.resolve() == args.output.resolve()
            check('local Markdown link: ' + link, target.exists() or generated_report)
    passed = sum(x['passed'] for x in checks)
    report = {'scope': 'Static fixture/schema/manifest validation only; no import, database, rollback, resume or load test executed.',
              'target_schema_commit': schema['target_commit'], 'moodle_source_commit': schema['source_commit'],
              'validated_worktree_base_commit': subprocess.check_output(['git', 'rev-parse', 'HEAD'], cwd=repo, text=True).strip(),
              'moodle_checkout_rehashed': bool(args.moodle_root), 'fixtures': len(fixtures), 'mapping_rows': len(mappings),
              'checks_passed': passed, 'checks_failed': len(checks) - passed, 'checks': checks}
    if args.output:
        args.output.write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(json.dumps({k: v for k, v in report.items() if k != 'checks'}, ensure_ascii=False))
    for item in checks:
        if not item['passed']:
            print('FAIL:', item['check'])
    raise SystemExit(0 if passed == len(checks) else 1)


if __name__ == '__main__':
    main()
