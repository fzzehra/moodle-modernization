"""After setup + preflight: retain seeded DB/files and disable seed during measurements."""
import pathlib,subprocess,json
ROOT=pathlib.Path(__file__).resolve().parents[3];PRIVATE=ROOT/'coverage/wbs6-private'
def d(*a):return subprocess.check_output(['docker',*a]).decode().strip()
state=json.loads(d('inspect','wbs6-new'))[0]
if any(v=='SEED_SAMPLE_DATA=false' for v in state['Config']['Env']):
    print('Runtime already frozen; no action');raise SystemExit(0)
if state['State']['Running']:d('stop','wbs6-new')
assert not (PRIVATE/'new-files').exists(),'Refusing to overwrite saved isolated files'
d('cp','wbs6-new:/app/files',str(PRIVATE/'new-files'))
d('rm','wbs6-new')
d('run','-d','--name','wbs6-new','--network','wbs6-net','--cpus','4','--memory','2g','-p','127.0.0.1:8380:8080','-v',str(PRIVATE/'new-files')+':/app/files','-e','SEED_SAMPLE_DATA=false','-e','Database__Initialize=true','-e','ASPNETCORE_ENVIRONMENT=Development','-e','Files__CleanupEnabled=false','-e','AsgApi__BaseUrl=http://wbs6-new:8080','-e','ConnectionStrings__Default=Host=wbs6-new-db;Database=moodle;Username=moodle;Password=wbs6_isolated_only','wbs6-modern:9b99f11')
print('Seed disabled in isolated measurement runtime; DB/files retained.')
