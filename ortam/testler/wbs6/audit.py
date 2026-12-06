"""Run after timing suites: role/version/data-size audit of isolated copies only."""
import json,pathlib,subprocess,time
ROOT=pathlib.Path(__file__).resolve().parents[3];OUT=ROOT/'ortam/testler/wbs6/evidence'
def d(*a):return subprocess.check_output(['docker',*a]).decode().strip()
def sql(c,q):
 p=subprocess.run(['docker','exec','-i',c,'psql','-X','-v','ON_ERROR_STOP=1','-Aqt','-U','moodle','-d','moodle'],input=q,text=True,capture_output=True)
 if p.returncode:raise RuntimeError(p.stderr)
 return p.stdout.strip()
def rows(c,q):return json.loads(sql(c,"SELECT coalesce(json_agg(x),'[]'::json) FROM ("+q+") x;"))
for c in ['wbs6-old-db','wbs6-new-db']:
 d('start',c)
 for _ in range(60):
  if subprocess.run(['docker','exec',c,'pg_isready','-U','moodle'],stdout=subprocess.DEVNULL).returncode==0:break
  time.sleep(1)
old=rows('wbs6-old-db',"SELECT u.username,co.shortname AS course,r.shortname AS role,ue.status AS suspended FROM m_user u JOIN m_user_enrolments ue ON ue.userid=u.id JOIN m_enrol e ON e.id=ue.enrolid JOIN m_course co ON co.id=e.courseid JOIN m_context ctx ON ctx.contextlevel=50 AND ctx.instanceid=co.id JOIN m_role_assignments ra ON ra.userid=u.id AND ra.contextid=ctx.id JOIN m_role r ON r.id=ra.roleid WHERE u.username ~ '^(ogrenci[0-9]+|ogretmen[0-9]+|asistan1|danisman1|yonetici1)$' ORDER BY u.username,co.shortname,r.shortname")
new=rows('wbs6-new-db','SELECT u."UserName" AS username,c."ShortName" AS course,e."Role" AS role,e."Suspended" AS suspended FROM crs_enrolments e JOIN "AspNetUsers" u ON u."Id"=e."UserId" JOIN crs_courses c ON c."Id"=e."CourseId" ORDER BY u."UserName",c."ShortName"')
result={'old_course_roles':old,'new_course_roles':new,'postgres':{c:sql(c,'SELECT version();') for c in ['wbs6-old-db','wbs6-new-db']},'db_bytes':{c:int(sql(c,"SELECT pg_database_size('moodle');")) for c in ['wbs6-old-db','wbs6-new-db']},'php':d('run','--rm','--entrypoint','php','moodlehq/moodle-php-apache:8.3','-v'),'dotnet':d('run','--rm','--entrypoint','dotnet','wbs6-modern:9b99f11','--info'),'source_containers_unchanged':{name:json.loads(d('inspect',name))[0]['State']['Running'] for name in ['moodle-docker-webserver-1','moodle-docker-db-1','asg-v2-modern-1','asg-v2-modern-db-1']}}
result['moodle_commit']=subprocess.check_output(['git','-C',str(ROOT.parent/'moodle-lab/moodle'),'rev-parse','HEAD'],text=True).strip()
result['new_commit']=subprocess.check_output(['git','-C',str(ROOT),'rev-parse','HEAD'],text=True).strip()
result['browser_runtime']=json.loads(d('run','--rm','--cpus','2','--memory','3g','-v',str(ROOT)+':/source:ro','mcr.microsoft.com/playwright:v1.56.1-noble','node','-e',"const p=require('/source/tests/e2e/node_modules/playwright');(async()=>{const b=await p.chromium.launch({headless:true,args:['--no-sandbox']});console.log(JSON.stringify({node:process.version,playwright:require('/source/tests/e2e/node_modules/playwright/package.json').version,chromium:b.version()}));await b.close();})();"))
# Ten students must be active in SENG101 in both copies.
assert sum(r['course']=='SENG101' and r['role']=='student' and r['suspended']==0 for r in old)==10
assert sum(r['course']=='SENG101' and r['role']=='Student' and not r['suspended'] for r in new)==10
(OUT/'roles-and-versions.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n');print('Ten active SENG101 student roles verified in both copies.')
