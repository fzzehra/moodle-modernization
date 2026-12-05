"""Verify/seed only the isolated synthetic WBS6 fixture, then write non-secret targets."""
import json,pathlib,subprocess,time
ROOT=pathlib.Path(__file__).resolve().parents[3]; OUT=ROOT/'ortam/testler/wbs6/evidence'
def sql(container,q):
    p=subprocess.run(['docker','exec','-i',container,'psql','-X','-v','ON_ERROR_STOP=1','-Aqt','-U','moodle','-d','moodle'],input=q,text=True,capture_output=True)
    if p.returncode: raise RuntimeError(p.stderr)
    return p.stdout.strip()
def rows(c,q):return json.loads(sql(c,'SELECT coalesce(json_agg(x),\'[]\'::json) FROM ('+q+') x;'))
for _ in range(120):
    try:
        if sql('wbs6-new-db','SELECT count(*) FROM "Assignments";')=='4': break
    except RuntimeError: pass
    time.sleep(1)
else:raise RuntimeError('new sample readiness failed')
# Grade fixture: exact five numeric grades in SampleDataset.Create, no production seed change.
sql('wbs6-new-db','''BEGIN;
INSERT INTO grd_items ("CourseId","AssignmentId","Type","Name","MinScore","MaxScore","Hidden","Locked")
 SELECT "CourseId","Id",'Assignment',"Title",0,100,false,false FROM "Assignments" a
 WHERE NOT EXISTS(SELECT 1 FROM grd_items i WHERE i."AssignmentId"=a."Id");
WITH fixture(title,username,score) AS (VALUES ('SENG101 Ödev 1','ogrenci1',85),('SENG101 Ödev 1','ogrenci2',72),('SENG101 Ödev 1','ogrenci3',90),('SENG101 Ödev 1','ogrenci4',55),('SENG201 Ödev 1','ogrenci1',78))
INSERT INTO grd_grades ("ItemId","LearnerId","RawScore","FinalScore","Hidden","Locked","Overridden","UpdatedAt","Version")
 SELECT i."Id",u."Id",f.score,f.score,false,false,false,'2026-11-19T00:00:00Z',1 FROM fixture f JOIN grd_items i ON i."Name"=f.title JOIN "AspNetUsers" u ON u."UserName"=f.username
 ON CONFLICT ("ItemId","LearnerId") DO NOTHING;
WITH fixture(title,username,score) AS (VALUES ('SENG101 Ödev 1','ogrenci1',85),('SENG101 Ödev 1','ogrenci2',72),('SENG101 Ödev 1','ogrenci3',90),('SENG101 Ödev 1','ogrenci4',55),('SENG201 Ödev 1','ogrenci1',78))
INSERT INTO grd_assignment_grades ("AssignmentId","LearnerId","Attempt","GraderId","Score","GradedAt","Version")
 SELECT a."Id",u."Id",0,t."Id",f.score,'2026-11-19T00:00:00Z',1 FROM fixture f JOIN "Assignments" a ON a."Title"=f.title JOIN "AspNetUsers" u ON u."UserName"=f.username CROSS JOIN "AspNetUsers" t WHERE t."UserName"='ogretmen1'
 ON CONFLICT ("AssignmentId","LearnerId","Attempt") DO NOTHING;
COMMIT;''')
oldcourse=int(sql('wbs6-old-db',"SELECT id FROM m_course WHERE shortname='SENG101';"))
oldcm=int(sql('wbs6-old-db',"SELECT id FROM m_course_modules WHERE idnumber='seng101a1';"))
newcourse=int(sql('wbs6-new-db',"SELECT \"Id\" FROM crs_courses WHERE \"ShortName\"='SENG101';"))
newassignment=int(sql('wbs6-new-db',"SELECT \"Id\" FROM \"Assignments\" WHERE \"Title\"='SENG101 Ödev 1';"))
users=rows('wbs6-new-db','SELECT "UserName" AS username,"Id" AS id FROM "AspNetUsers" WHERE "UserName" LIKE \'ogrenci%\'')
oldgrades=rows('wbs6-old-db',"SELECT u.username,g.finalgrade AS score FROM m_grade_grades g JOIN m_grade_items i ON i.id=g.itemid JOIN m_user u ON u.id=g.userid WHERE i.itemmodule='assign' AND i.itemname='SENG101 Ödev 1' AND g.finalgrade IS NOT NULL ORDER BY u.username")
assert {r['username']:r['score'] for r in oldgrades}=={'ogrenci1':85,'ogrenci2':72,'ogrenci3':90,'ogrenci4':55},oldgrades
counts={
 'old':rows('wbs6-old-db',"SELECT (SELECT count(*) FROM m_user WHERE username ~ '^(ogrenci[0-9]+|ogretmen[0-9]+|asistan1|danisman1|yonetici1)$') AS users,(SELECT count(*) FROM m_course WHERE shortname IN ('SENG101','SENG201','CENG301')) AS courses,(SELECT count(*) FROM m_assign) AS assignments,(SELECT count(*) FROM m_assign_submission WHERE status IN ('draft','submitted')) AS content_submissions,(SELECT count(*) FROM m_assign_submission WHERE status='new') AS new_rows,(SELECT count(*) FROM m_grade_grades g JOIN m_grade_items i ON i.id=g.itemid WHERE i.itemmodule='assign' AND g.finalgrade IS NOT NULL) AS numeric_grades"),
 'new':rows('wbs6-new-db','SELECT (SELECT count(*) FROM "AspNetUsers") AS users,(SELECT count(*) FROM crs_courses) AS courses,(SELECT count(*) FROM "Assignments") AS assignments,(SELECT count(*) FROM "Submissions") AS content_submissions,(SELECT count(*) FROM grd_grades WHERE "FinalScore" IS NOT NULL) AS numeric_grades')}
(OUT/'fixture.json').write_text(json.dumps({'counts':counts,'SENG101_expected_scores':oldgrades,'grade_fixture':'five SampleDataset grades inserted ONLY in isolated new DB; new seed does not seed GRD','old_new_rows':'Moodle structural new rows not represented in new ASG'},indent=2)+'\n')
cfg={'scores':{'ogrenci1':85,'ogrenci2':72,'ogrenci3':90,'ogrenci4':55},'old':{'base':'http://wbs6-old','course':oldcourse,'paths':{'list':'/course/index.php','course':f'/course/view.php?id={oldcourse}','assignment':f'/mod/assign/view.php?id={oldcm}','grades':f'/grade/report/user/index.php?id={oldcourse}'},'htmlMarkers':{'list':'page-course-index','course':'page-course-view-','assignment':'page-mod-assign-view','grades':'page-grade-report-user-index'}},'new':{'base':'http://wbs6-new:8080','course':newcourse,'assignment':newassignment,'users':{u['username']:u['id'] for u in users},'paths':{'list':'/courses','course':f'/courses/{newcourse}','assignment':f'/assignments/{newassignment}','grades':f'/courses/{newcourse}/my-grades'},'htmlMarkers':{'list':'Dersler','course':'Ders detayı','assignment':'SENG101 Ödev 1','grades':'Notlarım'}}}
(OUT/'targets.json').write_text(json.dumps(cfg,ensure_ascii=False,indent=2)+'\n')
print(json.dumps(counts));print('Fixture/target validation passed; HTTP/browser smoke pending.')
