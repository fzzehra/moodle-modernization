"""Read-only validation of the isolated current benchmark, never an importer."""
import hashlib
import json
import pathlib
import subprocess

ROOT = pathlib.Path(__file__).resolve().parents[3]
PRIMARY = ROOT.parents[1]
OUT = ROOT / 'ortam/testler/wbs6-current-latest/evidence'

def sql(container, query):
    p = subprocess.run(['docker','exec','-i',container,'psql','-X','-v','ON_ERROR_STOP=1','-Aqt','-U','moodle','-d','moodle'],
        input='BEGIN READ ONLY;\n'+query+';\nCOMMIT;', text=True, capture_output=True)
    if p.returncode:
        raise RuntimeError('Read-only fixture query failed; no sensitive runtime details printed')
    return p.stdout.strip()

def rows(container, query):
    return json.loads(sql(container, "SELECT coalesce(json_agg(x),'[]'::json) FROM ("+query+") x"))

old = rows('wbs6-old-db', "SELECT (SELECT count(*) FROM m_user WHERE username ~ '^(ogrenci[0-9]+|ogretmen[0-9]+|asistan1|danisman1|yonetici1)$') users,(SELECT count(*) FROM m_course WHERE shortname IN ('SENG101','SENG201','CENG301')) courses,(SELECT count(*) FROM m_assign) assignments,(SELECT count(*) FROM m_assign_submission WHERE status IN ('draft','submitted')) content_submissions,(SELECT count(*) FROM m_grade_grades g JOIN m_grade_items i ON i.id=g.itemid WHERE i.itemmodule='assign' AND g.finalgrade IS NOT NULL) numeric_grades")
new = rows('wbs6-new-db', 'SELECT (SELECT count(*) FROM "AspNetUsers") users,(SELECT count(*) FROM crs_courses) courses,(SELECT count(*) FROM "Assignments") assignments,(SELECT count(*) FROM "Submissions") content_submissions,(SELECT count(*) FROM grd_grades WHERE "FinalScore" IS NOT NULL) numeric_grades')
assert old == new == [{'users':15,'courses':3,'assignments':4,'content_submissions':10,'numeric_grades':5}], (old,new)
blobs = rows('wbs6-new-db', 'SELECT "ContentHash" hash,"StorageKey" storage_key,"SizeBytes" size FROM file_blob ORDER BY "ContentHash"')
entries = rows('wbs6-new-db', 'SELECT "Component" component,"Area" area,count(*) entries FROM file_entry WHERE "DeletedAt" IS NULL AND "Name"<>\'.\' GROUP BY "Component","Area" ORDER BY "Component","Area"')
for item in blobs:
    data = (PRIMARY/'coverage/night-perf-private/new-files'/item['storage_key']).read_bytes()
    assert len(data) == item['size'] and hashlib.sha256(data).hexdigest() == item['hash']
oldfiles = rows('wbs6-old-db', "SELECT component,filearea,count(*) entries FROM m_files WHERE filename<>'.' GROUP BY component,filearea ORDER BY component,filearea")
assert subprocess.run(['docker','exec','wbs6-clamav','clamdscan','--ping=1'],capture_output=True).returncode == 0
fixture = {'counts':{'old':old,'new':new},'new_file_blobs':blobs,'new_active_file_entries':entries,
    'old_file_area_inventory':oldfiles,'source_db_preserved':'wbs6-new-db-9b99f11-preserved',
    'new_db_volume':'ceren-wbs6-current-new-db','actual_import':False,'file_reads_verified_sha256':True,
    'clamav_ping':'PONG','file_equivalence_note':'Four read scenarios do not download blobs; file-area differences are inventoried, not equated.'}
(OUT/'fixture-current.json').write_text(json.dumps(fixture,ensure_ascii=False,indent=2)+'\n')
containers = {}
for name in ['wbs6-old','wbs6-old-db','wbs6-new','wbs6-new-db']:
    d = json.loads(subprocess.check_output(['docker','inspect',name],text=True))[0]
    containers[name] = {'image_id':d['Image'],'cpus':d['HostConfig']['NanoCpus']/1e9,'memory_bytes':d['HostConfig']['Memory']}
meta = {'application_commit':'faea29755b3b3abe007ba6a7543e6838c9a6131a','application_pr':109,'application_pr_merged':False,
    'base_main':'011f1f60e28df7fd1b4abbd984d68996565d4c24','mode':'Release image, Development environment; production PLAN gate retained',
    'containers':containers,'generator':{'cpus':4,'memory_bytes':3*1024**3,'shm_bytes':1024**3,
    'reason':'Fresh old/new pair uses4CPU instead of historical2CPU; historical160 is reference only.'},
    'host_cpus':int(subprocess.check_output(['docker','info','--format','{{.NCPU}}'],text=True)),
    'host_memory_bytes':int(subprocess.check_output(['docker','info','--format','{{.MemTotal}}'],text=True)),
    'seed_enabled':False,'cleanup_enabled':False,'local_ui_tests_stopped':True}
(OUT/'environment-latest.json').write_text(json.dumps(meta,ensure_ascii=False,indent=2)+'\n')
print(json.dumps({'equivalent_counts':new,'new_file_areas':entries,'verified_blobs':len(blobs),'old_file_areas':oldfiles},ensure_ascii=False))
