// YZ destekli (Claude Code): bildirim zili uçtan uca (docs/NTF-Ortak-Olay-Sozlesmesi.md §6, §8). Danışman onaylı kayıt talebi
// gerçek ADV olayıyla bildirime dönüşür. Örnek veri: ogrenci1'in danışmanı danisman1; ders E2E yöneticisiyle açılır ve silinir.
import { test, expect } from '@playwright/test';
import { readFile } from 'node:fs/promises';

test.describe.configure({ timeout: 120_000 });
const baseURL = process.env.E2E_BASE_URL || 'http://localhost:8080';
const bell = page => page.locator('#app-bell');
const summary = page => page.locator('#app-bell > summary');
const items = (page, text) => page.locator('#app-bell li a').filter({ hasText: text });

async function unread(page) {
  const response = await page.request.get('/api/v1/notifications/unread-count');
  expect(response.status()).toBe(200);
  return (await response.json()).count;
}

async function withRequestCourse(browser, run) {
  const credentials = JSON.parse(await readFile(process.env.E2E_ADMIN_FIXTURE, 'utf8'));
  const contexts = [];
  async function session(user, password = user) {
    const context = await browser.newContext({ baseURL });
    contexts.push(context);
    const page = await context.newPage();
    const login = await page.request.post('/api/v1/auth/login', { data: { username: user, password } });
    expect(login.status()).toBe(200);
    const csrf = await page.request.get('/api/v1/antiforgery');
    return { page, headers: { 'X-CSRF-TOKEN': (await csrf.json()).token } };
  }
  const admin = await session(credentials.username, credentials.password);
  const advisor = await session('danisman1');
  const student = await session('ogrenci1');
  const api = admin.page.request;
  let category, course;
  try {
    const name = 'E2E NTF ' + crypto.randomUUID();
    category = await (await api.post('/api/v1/categories', { headers: admin.headers, data: { name } })).json();
    course = await (await api.post('/api/v1/courses', { headers: admin.headers, data: { categoryId: category.id, fullName: name, shortName: name, visible: true } })).json();
    const { version } = await (await api.get(`/api/v1/courses/${course.id}/advising-settings`)).json();
    expect((await api.put(`/api/v1/courses/${course.id}/advising-settings`, { headers: admin.headers, data: { maxActiveStudents: null, requiresAdvisorApproval: true, version } })).status()).toBe(200);

    // İki sayfa da olaydan önce açık ve hub'a bağlı; aşağıda hiçbir yenileme yapılmaz.
    for (const { page } of [advisor, student]) {
      const connected = page.waitForEvent('websocket', { predicate: ws => ws.url().includes('/hubs/notifications') });
      await page.goto('/courses');
      await (await connected).waitForEvent('framereceived');
    }
    async function submit() {
      const submitted = await student.page.request.post(`/api/v1/courses/${course.id}/enrollment-requests`, { headers: student.headers });
      expect(submitted.ok()).toBeTruthy();
    }
    async function pendingRequest() {
      const response = await advisor.page.request.get('/api/v1/enrollment-requests?status=pending');
      expect(response.ok()).toBeTruthy();
      const pending = (await response.json()).find(r => r.courseId === course.id);
      expect(pending).toBeDefined();
      return pending;
    }
    await run({ advisor, student, name, submit, pendingRequest });
  } finally {
    if (course) await api.delete(`/api/v1/courses/${course.id}`, { headers: admin.headers });
    if (category) await api.delete(`/api/v1/categories/${category.id}`, { headers: admin.headers });
    for (const context of contexts) await context.close();
  }
}

test('request and decision reach the bell live; opening keeps it unread, clicking marks it read', async ({ browser }) => {
  await withRequestCourse(browser, async ({ advisor, student, name, submit, pendingRequest }) => {
    const before = await unread(advisor.page);
    await submit();
    await expect(summary(advisor.page)).toHaveAccessibleName(`Notifications, ${before + 1} unread`, { timeout: 15_000 });

    await summary(advisor.page).click();
    await expect(items(advisor.page, name)).toHaveText(/requested enrolment in/);
    expect(await unread(advisor.page)).toBe(before + 1);
    await advisor.page.keyboard.press('Escape');
    await expect(bell(advisor.page)).not.toHaveAttribute('open', '');
    await expect(summary(advisor.page)).toBeFocused();

    await summary(advisor.page).press('Enter');
    await items(advisor.page, name).click();
    await expect(advisor.page).toHaveURL(/\/advising\/requests$/);
    await expect.poll(() => unread(advisor.page)).toBe(before);

    const pending = await pendingRequest();
    const decision = await advisor.page.request.post(`/api/v1/enrollment-requests/${pending.id}/decision`, { headers: advisor.headers, data: { decision: 'reject', reason: 'E2E', version: pending.version } });
    expect(decision.status()).toBe(200);
    await summary(student.page).click();
    await expect(items(student.page, name)).toHaveText(/was rejected/, { timeout: 15_000 });

    // Başkasının bildirimi yokmuş gibi davranır; jetonsuz yazma reddedilir.
    const mine = (await (await student.page.request.get('/api/v1/notifications?limit=1')).json()).items[0];
    expect((await advisor.page.request.post(`/api/v1/notifications/${mine.id}/read`, { headers: advisor.headers })).status()).toBe(404);
    expect((await student.page.request.post(`/api/v1/notifications/${mine.id}/read`)).status()).toBe(400);

    await student.page.getByRole('button', { name: 'Mark all as read' }).click();
    await expect(summary(student.page)).toHaveAccessibleName('Notifications');
    expect(await unread(student.page)).toBe(0);
  });
});

test('advisor approval reaches the open student bell live and links to the approved request', async ({ browser }) => {
  await withRequestCourse(browser, async ({ advisor, student, name, submit, pendingRequest }) => {
    await submit();
    const pending = await pendingRequest();
    const { page } = student;
    const before = await unread(page);
    const loaded = page.waitForResponse(r => new URL(r.url()).pathname === '/api/v1/notifications' && r.ok());
    await summary(page).click();
    await loaded;
    const item = items(page, name);
    await expect(item).toHaveCount(0);
    const document = await page.evaluateHandle(() => window.document);

    const decision = await advisor.page.request.post(`/api/v1/enrollment-requests/${pending.id}/decision`, {
      headers: advisor.headers, data: { decision: 'approve', version: pending.version }
    });
    expect(decision.status()).toBe(200);
    await expect(item).toHaveText(/was approved/, { timeout: 15_000 });
    await expect(summary(page)).toHaveAccessibleName(`Notifications, ${before + 1} unread`);
    expect(await document.evaluate(original => original === window.document)).toBe(true);

    await item.click();
    await expect(page).toHaveURL(`/my-enrollment-requests/${pending.id}`);
    await expect(page.getByRole('heading', { name: `Request #${pending.id}`, exact: true })).toBeVisible();
    await expect(page.getByTestId('status')).toHaveText('Approved');
  });
});
