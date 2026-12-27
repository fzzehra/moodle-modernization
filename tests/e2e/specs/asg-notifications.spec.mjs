import {test, expect} from '@playwright/test';
import {readFile} from 'node:fs/promises';
import {randomUUID} from 'node:crypto';

const fixturePath = process.env.E2E_ADMIN_FIXTURE;
test.skip(!fixturePath, 'Requires isolated E2E_ADMIN_FIXTURE');
let section, credentials, admin, headers, categoryId, courseId;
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
  section = await create(`courses/${courseId}/sections`,{name:key});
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


test('ASG notification recipients and links',async ({browser,baseURL})=>{
  test.setTimeout(90000);
  const teacher=await browser.newPage({baseURL});
  const student=await browser.newPage({baseURL});
  try {
    await login(teacher,credentials.teacherUsername);
    const studentHeaders = await login(student,credentials.learnerUsername);
    const list = `/courses/${courseId}/assignments`;
    await student.goto(list);
    await expect(student.getByRole('heading',{name:'Course assignments'})).toBeVisible();
    await expect(student.locator(`a[href="${list}/new"]`)).toHaveCount(0);
    await student.goto(list+'/new');
    await expect(student.getByText('You do not have permission to create assignments in this course.')).toBeVisible();
    await expect(student.getByLabel('Notify students')).toHaveCount(0);
    const denied=await student.request.post('/api/v1'+list,{headers:studentHeaders,data:{
      sectionId:section.id,title:'Denied',instructions:'',enabledSubmissionTypes:['text'],notifyStudents:true
    }});
    expect(denied.status()).toBe(403);
    expect((await denied.json()).error.code).toBe('forbidden');
    const links=(page,title)=>page.locator('#app-bell li a').filter({hasText:title});
    async function bell(page){
      await page.goto('/');
      await page.locator('#app-bell summary').click();
      await expect(page.locator('#app-bell li a').first()).toBeVisible();
    }
    async function create(notify,confirm){
      const title='Task '+randomUUID().slice(0,10);
      await teacher.goto(list);
      await teacher.getByRole('link',{name:'Create assignment',exact:true}).click();
      const box=teacher.getByLabel('Notify students');
      await expect(box).not.toBeChecked();
      const sections = teacher.getByRole('combobox', {name:'Section', exact:true});
      await expect(sections).toHaveValue('');
      await expect(sections.locator('option')).toHaveText(['Select a section',section.name]);
      await sections.selectOption({label:section.name});
      await expect(sections).toHaveValue(String(section.id));
      await teacher.getByLabel('Title',{exact:true}).fill(title);
      await box.setChecked(notify);
      await teacher.getByLabel('Require submit confirmation').setChecked(confirm);
      await teacher.getByRole('button',{name:'Create',exact:true}).click();
      const href=await teacher.getByText('Open assignment').getAttribute('href');
      return {title,href};
    }
    const silent=await create(false,false);
    const task=await create(true,true);
    await expect(async()=>{await bell(student);await expect(links(student,task.title)).toHaveAttribute('href',task.href);}).toPass({timeout:15000});
    await expect(links(student,silent.title)).toHaveCount(0);
    async function save(item,value){
      await student.goto(item.href+'/submit');
      await student.getByLabel('Submission text').fill(value);
      await student.getByRole('button',{name:'Save',exact:true}).click();
      await expect.poll(async()=> (await (await student.request.get('/api/v1'+item.href+'/my-submission')).json()).submission?.text).toBe(value);
    }
    await save(task,'Draft');
    await teacher.goto('/');
    await teacher.locator('#app-bell summary').click();
    await expect(teacher.locator('.app-bell-status')).toHaveText('You have no notifications.');
    await expect(links(teacher,task.title)).toHaveCount(0);
    await bell(student);
    await expect(links(student,task.title)).toHaveCount(1);
    await student.goto(task.href+'/submit');
    await student.getByLabel(/I want to submit/).check();
    await student.getByText('Submit assignment',{exact:true}).click();
    await expect(student.getByText(/submission can no longer be edited/)).toBeVisible();
    async function check(item,count){
      const sub=(await (await student.request.get('/api/v1'+item.href+'/my-submission')).json()).submission;
      for(const [page,target,word] of [[teacher,item.href+'/submissions/'+sub.id,'submitted'],[student,item.href,'was received']]){
        await expect(async()=>{
          await bell(page);
          const rows=links(page,item.title).filter({hasText:word});
          await expect(rows).toHaveCount(count,{timeout:1500});
          await expect(rows.first()).toHaveAttribute('href',target);
        }).toPass({timeout:16000});
      }
    }
    await check(task,1);
    await save(silent,'First');
    await check(silent,1);
    await save(silent,'Second');
    await check(silent,2);
  } finally {await Promise.all([teacher.close(),student.close()]);}
});
