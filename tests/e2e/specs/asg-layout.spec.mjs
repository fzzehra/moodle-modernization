import {test, expect} from '@playwright/test';
import {readFile, mkdir} from 'node:fs/promises';
import {randomUUID} from 'node:crypto';

const phase = process.env.ASG_LAYOUT_PHASE || 'after';
const evidence = process.env.ASG_LAYOUT_EVIDENCE;
const fixturePath = process.env.E2E_ADMIN_FIXTURE;
test.skip(!fixturePath, 'Requires isolated E2E_ADMIN_FIXTURE');
let fixture, credentials, admin, headers, categoryId, courseId;
async function login(page, user) {
  const ready = page.waitForEvent('websocket', {predicate: ws => ws.url().includes('/_blazor')})
    .then(ws => ws.waitForEvent('framesent', {predicate: e => Buffer.from(e.payload).includes(Buffer.from('OnRenderCompleted'))}));
  await page.goto('/login'); await ready;
  await page.getByLabel('Username', {exact:true}).fill(user);
  await page.getByLabel('Password', {exact:true}).fill(credentials.password);
  await page.getByRole('button', {name:'Log in', exact:true}).click();
  await expect(page).toHaveURL(/\/$/);
  return {'X-CSRF-TOKEN':(await (await page.request.get('/api/v1/antiforgery')).json()).token};
}
test.beforeAll(async ({browser}) => {
  credentials = JSON.parse(await readFile(fixturePath, 'utf8'));
  const key = 'ASG-' + randomUUID();
  admin = await browser.newContext({baseURL:process.env.E2E_BASE_URL});
  headers = await login(await admin.newPage(), credentials.username);
  async function create(path, data) {
    const response = await admin.request.post('/api/v1/'+path, {headers,data});
    expect(response.status()).toBe(201);
    return response.json();
  }
  categoryId = (await create('categories',{name:key})).id;
  courseId = (await create('courses',{categoryId,fullName:key,shortName:key})).id;
  await create(`courses/${courseId}/enrolments`,{userId:credentials.teacherId,role:'EditingTeacher'});
  await create(`courses/${courseId}/enrolments`,{userId:credentials.learnerId,role:'Student'});
  const section = await create(`courses/${courseId}/sections`,{name:key});
  const context = await browser.newContext({baseURL:process.env.E2E_BASE_URL});
  const page = await context.newPage();
  try {
    const teacherHeaders = await login(page, credentials.teacherUsername);
    const title = 'ASG ' + key.slice(4,16);
    const created = await page.request.post(`/api/v1/courses/${courseId}/assignments`, {headers:teacherHeaders, data:{
      sectionId:section.id, title, instructions:'Yalnız izole tarayıcı testi için sentetik ödev.',
      requiresConfirmation:true, enabledSubmissionTypes:['text','file']}});
    expect(created.status()).toBe(201); const assignment = await created.json();
    const learnerHeaders = await login(page, credentials.learnerUsername);
    const saved = await page.request.put(`/api/v1/assignments/${assignment.id}/my-submission`, {
      headers:learnerHeaders, data:{text:'Sentetik öğrenci teslimi. '+('UzunMetin'.repeat(30)), version:0}});
    expect(saved.ok()).toBeTruthy(); const submission = await saved.json();
    fixture = {courseId, title, assignmentId:assignment.id, submissionId:submission.id};
  } finally {await context.close();}
});

test.afterAll(async () => {
  if (!admin) return;
  try {
    if (courseId) {
      const url = `/api/v1/courses/${courseId}`;
      const removed = await admin.request.delete(url,{headers});
      expect([204,202]).toContain(removed.status());
      if (removed.status() === 202)
        await expect.poll(async () => (await admin.request.get(url)).status(), {timeout:20000}).toBe(404);
    }
    if (categoryId) expect((await admin.request.delete(`/api/v1/categories/${categoryId}`,{headers})).status()).toBe(204);
  } finally { await admin.close(); }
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
    await page.setViewportSize({width,height:900}); await login(page,user==='ogretmen1' ? credentials.teacherUsername : credentials.learnerUsername); await page.goto(path(fixture));
    await expect(page.locator('h1')).toHaveCount(1); await expect(page.getByRole('alert')).toHaveCount(0);
    if (name.includes('assignment') || name==='list' || name==='student-list') await expect(page.getByText(fixture.title,{exact:true})).toBeVisible();
    if (name==='submit') await expect(page.getByLabel('Submission text')).toHaveValue(/Sentetik/);
    if (phase==='after') {
      await expect(page.getByRole('region', {name:await page.locator('h1').innerText(), exact:true})).toBeVisible();
      expect(await page.evaluate(()=>document.documentElement.scrollWidth <= innerWidth+1)).toBeTruthy();
      const root = page.locator('html');
      const originalTheme = await root.getAttribute('data-theme');
      for (const theme of ['light','dark']) {
        await root.evaluate((el,value) => el.setAttribute('data-theme',value),theme);
        await expect(page.locator('.asg-page')).toBeVisible();
        expect(await page.evaluate(()=>document.documentElement.scrollWidth <= innerWidth+1)).toBeTruthy();
        if (name==='submit') {
          const picker = page.locator('input[type=file]');
          await expect(picker).toBeVisible();
          const bounds = await picker.boundingBox();
          expect(bounds.x).toBeGreaterThanOrEqual(0);
          expect(bounds.x + bounds.width).toBeLessThanOrEqual(width+1);
        }
      }
      await root.evaluate((el,value) => {
        if (value === null) el.removeAttribute('data-theme');
        else el.setAttribute('data-theme',value);
      },originalTheme);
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
