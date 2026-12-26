-- WBS-6 preflight.py'deki not verisi: Moodle örnek verisindeki beş notun aynısı. Yalnız yalıtılmış olc-new-db içinde çalıştırılır.
BEGIN;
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
COMMIT;
