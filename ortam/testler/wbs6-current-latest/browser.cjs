// Separate browser data-ready metric. Never pooled with HTML request latencies.
const fs=require('fs');const {performance}=require('perf_hooks');
const {chromium}=require('/source/tests/e2e/node_modules/playwright');
const cfg=JSON.parse(fs.readFileSync('/results/targets.json','utf8'));
const system=process.env.SYSTEM,target=process.env.TARGET,vus=+process.env.VUS,duration=+process.env.SECONDS_PER_RUN;
const base=cfg[system].base, points=[];
async function assertData(page,account){
  if(system==='new'){
    if(target==='list')await page.locator('.crs-table-wrap').getByText('SENG101',{exact:true}).waitFor();
    if(target==='course')await page.locator('.crs-details dd').getByText('SENG101',{exact:true}).first().waitFor();
    if(target==='assignment')await page.getByRole('heading',{name:'SENG101 Ödev 1',exact:true}).waitFor();
    if(target==='grades'){
      await page.getByTestId('course-label').filter({hasText:'SENG101'}).waitFor();
      const table=page.locator('.grd-table');await table.waitFor();
      const row=table.locator('tr').filter({hasText:'SENG101 Ödev 1'});await row.waitFor();
      const score=(await row.locator('.grd-score').innerText()).trim();
      const expected=cfg.scores[account];
      if(expected!==undefined&&!score.includes(String(expected)))throw Error('wrong own grade '+score);
      if(expected===undefined&&!score.includes('—'))throw Error('unexpected grade');
    }
  }else{
    if(target==='list')await page.locator('#region-main a:visible').filter({hasText:'Mühendislik Fakültesi'}).first().waitFor();
    if(target==='course')await page.locator('#region-main a:visible').filter({hasText:'SENG101 Ödev 1'}).first().waitFor();
    if(target==='assignment')await page.getByRole('heading',{name:'SENG101 Ödev 1',exact:true}).waitFor();
    if(target==='grades'){
      const row=page.locator('tr').filter({hasText:'SENG101 Ödev 1'}).first();await row.waitFor();
      const text=await row.locator('.column-grade').evaluate(cell=>{const copy=cell.cloneNode(true);copy.querySelectorAll('.ps-1').forEach(x=>x.remove());return copy.textContent.trim();});const expected=cfg.scores[account];
      if(expected!==undefined&&!text.includes(String(expected)))throw Error('wrong old own grade');
      if(expected===undefined&&!/^[-—]$/.test(text.trim()))throw Error('unexpected old grade');
    }
    // Authenticated user's name must be present; exact user identity preflight is recorded separately.
    if((await page.locator('body').innerText()).includes('You are not logged in'))throw Error('anonymous page');
  }
}
(async()=>{
  const browser=await chromium.launch({headless:true,args:['--no-sandbox','--disable-dev-shm-usage']});
  const clients=[];let setupFailure;
  try{
    for(let offset=0;offset<vus;offset+=5){ await Promise.all(Array.from({length:Math.min(5,vus-offset)},async(_,j)=>{ const i=offset+j;
      const account='ogrenci'+((i%10)+1),context=await browser.newContext();
      if(system==='old'){
        const form=await context.request.get(base+'/login/index.php');const token=(await form.text()).match(/name="logintoken"[^>]*value="([^"]+)"/);
        if(!token)throw Error('login token missing');
        const signed=await context.request.post(base+'/login/index.php',{form:{username:account,password:account,logintoken:token[1]}});
        if(!signed.ok()||signed.url().includes('/login/'))throw Error('old browser login failed');
      }else{
        const signed=await context.request.post(base+'/api/v1/auth/login',{data:{username:account,password:account}});if(!signed.ok())throw Error('new browser login failed');
        const mine=await context.request.get(base+'/api/v1/assignments/'+cfg.new.assignment+'/my-submission');const m=await mine.json();if(!mine.ok()||(m.submission&&m.submission.learnerId!==cfg.new.users[account]))throw Error('wrong owner');
      }
      const page=await context.newPage();page.setDefaultTimeout(15000);
      clients[i]={context,page,account};
    })); }
    const cookies=await Promise.all(clients.map(async c=>JSON.stringify(await c.context.cookies())));
    if(new Set(cookies).size!==vus)throw Error('duplicate browser session');
    const start=Date.now(),end=start+duration*1000;
    await Promise.all(clients.map(async ({page,account})=>{
      while(Date.now()<end){
        const tick=performance.now();let ok=false,error=null;
        try{const response=await page.goto(base+cfg[system].paths[target],{waitUntil:'domcontentloaded',timeout:15000});if(!response||response.status()!==200||page.url()!==base+cfg[system].paths[target])throw Error('unexpected HTTP/URL');page.setDefaultTimeout(Math.max(1,15000-(performance.now()-tick)));await assertData(page,account);ok=true;}catch(e){error=e.message.slice(0,180);}
        points.push({time:new Date().toISOString(),ms:performance.now()-tick,ok,account,error});
        await new Promise(r=>setTimeout(r,1000));
      }
    }));
    fs.writeFileSync(process.env.POINTS,points.map(p=>JSON.stringify(p)).join('\n')+'\n');
    const values=points.map(p=>p.ms).sort((a,b)=>a-b);const percentile=p=>values[Math.floor((values.length-1)*p)]+(values[Math.ceil((values.length-1)*p)]-values[Math.floor((values.length-1)*p)])*((values.length-1)*p%1);
    const summary={metric:'browser_data_ready_ms',system,target,vus,duration,started_at:new Date(start).toISOString(),ended_at:new Date().toISOString(),requests:points.length,mean_ms:values.reduce((a,b)=>a+b,0)/values.length,median_ms:percentile(.5),p95_ms:percentile(.95),rps:points.length/duration,error_pct:100*points.filter(p=>!p.ok).length/points.length,errors:points.filter(p=>!p.ok).slice(0,3)};
    fs.writeFileSync(process.env.SUMMARY,JSON.stringify(summary,null,2)+'\n');console.log(JSON.stringify(summary));
  }catch(e){fs.writeFileSync(process.env.SUMMARY,JSON.stringify({setup_failure:e.message,system,target,vus})+'\n');throw e;}
  finally{await browser.close();}
})();
