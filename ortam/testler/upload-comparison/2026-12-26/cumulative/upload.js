import http from 'k6/http';
import crypto from 'k6/crypto';
import {Counter,Rate,Trend} from 'k6/metrics';
import {sleep} from 'k6';
const pool=JSON.parse(open('/private/sessions.json'));
const data=open('/private/fixture.txt','b');
const digest=crypto.sha256(data,'hex');
const old=__ENV.SYSTEM==='old';
const vus=Number(__ENV.USERS);
const ms=new Trend('file_ms',true),errors=new Rate('file_errors'),requests=new Counter('file_requests');
const bad=new Counter('hash_or_read_errors'),rejected=new Counter('upload_errors');
export const options={
 scenarios:{upload:{executor:'constant-vus',vus,duration:__ENV.SECONDS+'s',gracefulStop:'90s'}},
 summaryTrendStats:['med','p(95)','p(99)','avg','max'],discardResponseBodies:false
};
export default function(){
 const s=pool[__VU-1],name='load'+__ITER+'.txt';
 const h={Host:s.host,Cookie:s.cookie};
 const body=old?{repo_id:s.repo,ctx_id:s.ctx,itemid:s.id,sesskey:s.token,savepath:'/',title:name,maxbytes:52428800,areamaxbytes:-1,'accepted_types[]':'*',overwrite:0,repo_upload_file:http.file(data,name,'text/plain')}:{path:'/',file:http.file(data,name,'text/plain')};
 if(!old)h['X-CSRF-TOKEN']=s.token;
 const r=http.post(s.base+(old?'/repository/repository_ajax.php?action=upload':'/api/v1/file-drafts/'+s.id+'/files'),body,{headers:h,redirects:0,timeout:'60s'});
 ms.add(r.timings.duration); requests.add(1);
 let j;
 try {j=r.json();}catch{j=null;}
 const ok=!!(j&&!j.error&&(old?r.status===200&&j.file===name:r.status===201&&j.fileId));
 rejected.add(ok?0:1);
 if(!ok) console.warn('upload',r.status,String(j?.errorcode||j?.code||(j?.error?'application_error':'unexpected')).replace(/[^a-zA-Z0-9_]/g,'').slice(0,35));
 let verified=false;
 if(ok){
  const path=old?'/draftfile.php/'+s.ctx+'/user/draft/'+s.id+'/'+name:'/api/v1/files/'+j.fileId+'/content';
  const check=http.get(s.base+path,{headers:{Host:s.host,Cookie:s.cookie},redirects:0,responseType:'binary'});
  verified=check.status===200&&check.body?.byteLength===1048576&&crypto.sha256(check.body,'hex')===digest;
 }
 bad.add(ok&&!verified?1:0);errors.add(!verified);sleep(1);
}
export function handleSummary({metrics,state}){
 return {[__ENV.SUMMARY]:JSON.stringify({metrics,state},null,2)+'\n'};
}
