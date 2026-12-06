"""Read-only post-load role/version validation; run only after load has finished."""
import json
from pathlib import Path
import subprocess
import time

HERE=Path(__file__).resolve().parent
def sql(container,query):
    result=subprocess.run(['docker','exec','-i',container,'psql','-X','-v','ON_ERROR_STOP=1','-Aqt','-U','moodle','-d','moodle'],
        input='BEGIN READ ONLY;\n'+query+';\nCOMMIT;',text=True,capture_output=True)
    if result.returncode: raise RuntimeError('Read-only postflight query failed; sensitive details suppressed')
    return result.stdout.strip()
def rows(container,query):
    return json.loads(sql(container,"SELECT coalesce(json_agg(x),'[]'::json) FROM ("+query+") x"))
for name in ['wbs6-old-db','wbs6-new-db']:
    subprocess.run(['docker','start',name],check=True,stdout=subprocess.DEVNULL)
    for attempt in range(60):
        if subprocess.run(['docker','exec',name,'pg_isready','-U','moodle'],capture_output=True).returncode==0: break
        time.sleep(1)
    else: raise RuntimeError('Isolated DB readiness failed')
old=rows('wbs6-old-db',"SELECT u.username,co.shortname AS course,r.shortname AS role,ue.status AS suspended FROM m_user u JOIN m_user_enrolments ue ON ue.userid=u.id JOIN m_enrol e ON e.id=ue.enrolid JOIN m_course co ON co.id=e.courseid JOIN m_context ctx ON ctx.contextlevel=50 AND ctx.instanceid=co.id JOIN m_role_assignments ra ON ra.userid=u.id AND ra.contextid=ctx.id JOIN m_role r ON r.id=ra.roleid WHERE u.username ~ '^(ogrenci[0-9]+|ogretmen[0-9]+|asistan1|danisman1|yonetici1)$' ORDER BY u.username,co.shortname,r.shortname")
new=rows('wbs6-new-db','SELECT u."UserName" AS username,c."ShortName" AS course,e."Role" AS role,e."Suspended" AS suspended FROM crs_enrolments e JOIN "AspNetUsers" u ON u."Id"=e."UserId" JOIN crs_courses c ON c."Id"=e."CourseId" ORDER BY u."UserName",c."ShortName"')
assert sum(r['course']=='SENG101' and r['role']=='student' and r['suspended']==0 for r in old)==10
assert sum(r['course']=='SENG101' and r['role']=='Student' and not r['suspended'] for r in new)==10
result={'old_course_roles':old,'new_course_roles':new,'ten_active_students_both':True,
    'postgres':{c:sql(c,'SELECT version()') for c in ['wbs6-old-db','wbs6-new-db']},
    'actual_import':False,'queries_read_only':True,'scope':'Post-load validation of isolated copies, not a load test or an importer.'}
(HERE/'evidence/postflight.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n')
print('Ten active SENG101 students verified in both isolated copies')
