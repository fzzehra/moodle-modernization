import {test, expect} from '@playwright/test';
import {readFile, writeFile, mkdir} from 'node:fs/promises';

const phase = process.env.ASG_LAYOUT_PHASE || 'after';
const evidence = process.env.ASG_LAYOUT_EVIDENCE;
const fixturePath = process.env.ASG_LAYOUT_FIXTURE;
test.skip(!fixturePath, 'Opt-in screenshots require a named isolated ASG_LAYOUT_FIXTURE; see docs/asg-arayuz/README.md');
let fixture;
async function login(page, user) {
  const ready = page.waitForEvent('websocket', {predicate: ws => ws.url().includes('/_blazor')})
    .then(ws => ws.waitForEvent('framesent', {predicate: e => Buffer.from(e.payload).includes(Buffer.from('OnRenderCompleted'))}));
  await page.goto('/login'); await ready;
  await page.getByLabel('Username', {exact:true}).fill(user);
  await page.getByLabel('Password', {exact:true}).fill(user);
  await page.getByRole('button', {name:'Log in', exact:true}).click();
  await expect(page).toHaveURL(/\/$/);
  return {'X-CSRF-TOKEN':(await (await page.request.get('/api/v1/antiforgery')).json()).token};
}
test.beforeAll(async ({browser}) => {
  if (!fixturePath) throw new Error('ASG_LAYOUT_FIXTURE must point to an ignored isolated fixture file');
  try { fixture = JSON.parse(await readFile(fixturePath, 'utf8')); return; } catch (error) { if (error.code !== 'ENOENT') throw error; }
  const context = await browser.newContext({baseURL:process.env.E2E_BASE_URL});
  const page = await context.newPage();
  try {
    const headers = await login(page, 'ogretmen1');
    const courses = await (await page.request.get('/api/v1/courses')).json();
    const course = courses.find(x => x.shortName === 'SENG101'); expect(course).toBeTruthy();
    const assignments = await (await page.request.get(`/api/v1/courses/${course.id}/assignments`)).json();
    const created = await page.request.post(`/api/v1/courses/${course.id}/assignments`, {headers, data:{
      sectionId:assignments[0].sectionId, title:'ASG arayüz doğrulaması', instructions:'Yalnız izole tarayıcı testi için sentetik ödev.',
      requiresConfirmation:true, enabledSubmissionTypes:['text','file']}});
    expect(created.status()).toBe(201); const assignment = await created.json();
    const learnerHeaders = await login(page, 'ogrenci1');
    const saved = await page.request.put(`/api/v1/assignments/${assignment.id}/my-submission`, {
      headers:learnerHeaders, data:{text:'Sentetik öğrenci teslimi. '+('UzunMetin'.repeat(30)), version:0}});
    expect(saved.ok()).toBeTruthy(); const submission = await saved.json();
    fixture = {courseId:course.id, assignmentId:assignment.id, submissionId:submission.id};
    await writeFile(fixturePath, JSON.stringify(fixture));
  } finally {await context.close();}
});

const screens = [
  ['ogretmen1','list', f=>`/courses/${f.courseId}/assignments`],
  ['ogretmen1','create', f=>`/courses/${f.courseId}/assignments/new`],
  ['ogretmen1','assignment', f=>`/assignments/${f.assignmentId}`],
  ['ogretmen1','submissions', f=>`/assignments/${f.assignmentId}/submissions`],
  ['ogretmen1','detail', f=>`/assignments/${f.assignmentId}/submissions/${f.submissionId}`],
  ['ogrenci1','student-list', f=>`/courses/${f.courseId}/assignments`],
  ['ogrenci1','student-assignment', f=>`/assignments/${f.assignmentId}`],
  ['ogrenci1','submit', f=>`/assignments/${f.assignmentId}/submit`]
];
for (const width of [375,1280]) for (const [user,name,path] of screens) {
  test(`${phase} ${name} ${width}`, async ({page}) => {
    await page.setViewportSize({width,height:900}); await login(page,user); await page.goto(path(fixture));
    await expect(page.locator('h1')).toHaveCount(1); await expect(page.getByRole('alert')).toHaveCount(0);
    if (name.includes('assignment') || name==='list' || name==='student-list') await expect(page.getByText('ASG arayüz doğrulaması',{exact:true})).toBeVisible();
    if (name==='submit') await expect(page.getByLabel('Submission text')).toHaveValue(/Sentetik/);
    if (phase==='after') {
      await expect(page.getByRole('region', {name:await page.locator('h1').innerText(), exact:true})).toBeVisible();
      expect(await page.evaluate(()=>document.documentElement.scrollWidth <= innerWidth+1)).toBeTruthy();
      if (name==='submissions') {
        await expect(page.getByRole('table',{name:'Student submissions'})).toBeVisible();
        await expect(page.locator('th[scope=col]')).toHaveCount(6);
        await page.getByRole('region',{name:'Submission table'}).focus();
        await expect(page.getByRole('region',{name:'Submission table'})).toBeFocused();
      }
      if (name==='create') {
        for (const label of ['Section ID','Title','Description','Allow submissions from (UTC)','Due date (UTC)','Cut-off date (UTC)'])
          await expect(page.getByLabel(label,{exact:true})).toHaveCount(1);
        await page.getByLabel('Title',{exact:true}).focus(); await page.keyboard.press('Tab');
        await expect(page.getByLabel('Description',{exact:true})).toBeFocused();
      }
    }
    if (evidence) {await mkdir(evidence,{recursive:true});await page.screenshot({path:`${evidence}/${phase}-${name}-${width}.png`,fullPage:true});}
  });
}
