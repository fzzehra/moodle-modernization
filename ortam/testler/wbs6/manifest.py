"""Collect only non-secret runtime metadata; run outside timed measurement windows."""
import hashlib,json,pathlib,subprocess
ROOT=pathlib.Path(__file__).resolve().parents[3];OUT=ROOT/'ortam/testler/wbs6/evidence'
def d(*a):return subprocess.check_output(['docker',*a]).decode()
info=json.loads(d('info','--format','{{json .}}'))
result={'docker':{k:info[k] for k in ['NCPU','MemTotal','ServerVersion','OperatingSystem','KernelVersion']},'containers':{},'scripts':{}}
for name in ['wbs6-old','wbs6-old-db','wbs6-new','wbs6-new-db']:
    c=json.loads(d('inspect',name))[0];h=c['HostConfig'];env=dict(v.split('=',1) for v in c['Config']['Env'] if '=' in v)
    image=json.loads(d('image','inspect',c['Image']))[0]
    result['containers'][name]={'image_id':c['Image'],'image_digests':image.get('RepoDigests',[]),'cpu_nanocpus':h['NanoCpus'],'memory_bytes':h['Memory'],'memory_swap_bytes':h['MemorySwap'],'shm_bytes':h['ShmSize'],'settings':{k:v for k,v in env.items() if k in ['SEED_SAMPLE_DATA','ASG_SEED_SAMPLE','ASPNETCORE_ENVIRONMENT','Files__CleanupEnabled','Database__Initialize']},'state':{k:c['State'][k] for k in ['OOMKilled','ExitCode','Running']}}
for path in (ROOT/'ortam/testler/wbs6').glob('*'):
    if path.suffix in ['.py','.js','.cjs']:result['scripts'][path.name]=hashlib.sha256(path.read_bytes()).hexdigest()
generator=json.loads(d('image','inspect','mcr.microsoft.com/playwright:v1.56.1-noble'))[0]
result['generator']={'image_id':generator['Id'],'image_digests':generator.get('RepoDigests',[]),'cpu_nanocpus':2000000000,'memory_bytes':3*1024**3,'shm_bytes':1024**3}
result['k6']=subprocess.check_output(['/home/asl_ceren_can/moodle-lab/bin/k6','version']).decode().strip()
(OUT/'runtime-manifest.json').write_text(json.dumps(result,indent=2)+'\n')
print('Runtime metadata written without credentials/cookies.')
