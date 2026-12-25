import http from 'k6/http';
import { sleep } from 'k6';
import exec from 'k6/execution';
import { Counter,Rate,Trend } from 'k6/metrics';
const cfg=JSON.parse(open('/results/targets.json')); cfg.new.base='http://ceren-f1:8080';
const system=__ENV.SYSTEM,target=__ENV.TARGET,vus=Number(__ENV.VUS),base=cfg[system].base;
const hits=new Counter('page_requests'), latency=new Trend('page_response_ms',true),failures=new Rate('page_failure_rate');
export const options={noCookiesReset:true,setupTimeout:'5m',summaryTrendStats:['avg','med','p(95)','p(99)'],scenarios:{read:{executor:'constant-vus',vus,duration:__ENV.SECONDS_PER_RUN+'s',gracefulStop:'15s'}}};
export function setup(){
  const sessions=[],jar=http.cookieJar();
  for(let i=0;i<vus;i++){
    jar.clear(base);const account='ogrenci'+((i%10)+1);
    let r;
    if(system==='old'){
      const form=http.get(base+'/login/index.php'); const token=form.body.match(/name="logintoken"[^>]*value="([^"]+)"/);if(!token)throw Error('missing login token');
      r=http.post(base+'/login/index.php',{username:account,password:account,logintoken:token[1]});
      if(r.status!==200||r.url.includes('/login/'))throw Error('old login failed');
    }else{
      r=http.post(base+'/api/v1/auth/login',JSON.stringify({username:account,password:account}),{headers:{'Content-Type':'application/json'}});
      if(r.status!==200||r.json().requiresPasswordChange)throw Error('new login failed');
      // Validate actual account-specific data separately from the initial HTML timing.
      const mine=http.get(base+'/api/v1/assignments/'+cfg.new.assignment+'/my-submission');
      const m=mine.json();const id=cfg.new.users[account];
      if(mine.status!==200||(m.submission&&m.submission.learnerId!==id))throw Error('wrong submission owner');
      const grade=http.get(base+'/api/v1/courses/'+cfg.new.course+'/my-grades');
      if(grade.status!==200||grade.json().items.length<1)throw Error('empty grade report');
      const expected=cfg.scores[account]??null;
      const item=grade.json().items.find(x=>x.name==='SENG101 Ödev 1');
      if(!item||item.score!==expected)throw Error('wrong grade data');
    }
    sessions.push(jar.cookiesForURL(base));
  }
  if(new Set(sessions.map(x=>JSON.stringify(x))).size!==vus)throw Error('sessions are not independent');
  return sessions;
}
export default function(sessions){
  const jar=http.cookieJar();if(exec.vu.iterationInScenario===0){const cookies=sessions[exec.vu.idInTest-1];for(const [name,values]of Object.entries(cookies))jar.set(base,name,values[0],{path:'/'});}
  const r=http.get(base+cfg[system].paths[target],{redirects:0,timeout:'10s'});
  const account='ogrenci'+((exec.vu.idInTest-1)%10+1),expected=cfg.scores[account];
  const ownGradeOk=system!=='old'||target!=='grades'||expected===undefined||(r.body||'').includes(String(expected));
  const ok=ownGradeOk&&r.status===200&&r.url===base+cfg[system].paths[target]&&r.body.replace(/&#xD6;/gi,"Ö").includes(cfg[system].htmlMarkers[target]);
  hits.add(1);latency.add(r.timings.duration);failures.add(!ok);sleep(1);
}
// k6 includes setup return values (cookies); persist metrics without authentication state.
export function handleSummary(data){const {setup_data,...publicData}=data;return {[__ENV.SUMMARY]:JSON.stringify(publicData,null,2)+'\n'};}
