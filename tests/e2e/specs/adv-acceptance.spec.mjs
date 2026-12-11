// YZ destekli (Claude Code). ADV 1 nihai kabul senaryoları (WBS-5): T-ADV-01, T-ADV-02, T-ADV-03, T-ADV-06 ve gizli
// ön koşul maskelemesi. Gerçek AUTH/CRS/ADV ve gerçek tarayıcı; README'deki izole fixture ile koşulur (E2E_ADMIN_FIXTURE).
// Kapsam dışı: ADV-FR-07 ve ADV 2 (danışman onayı). Her derste danışman onayı kapalıdır; talepler otomatik onaylanır.
// Önkoşul: ön koşul yönetimi arayüzü (/courses/{id}/manage-prerequisites) ve öğrenci kayıt arayüzü
// (/courses/{id}/enrollment) main'de olmalıdır. İkisi merge edilmeden nihai kabul koşusu yapılmaz.
// T-ADV-06 kontenjanı fixture'ın ikinci öğrencisiyle (learner2Id) doldurur.
// Öğretmen hesabı Student olarak kullanılmaz.
// Temizlik U-8 sözleşmesini izler (ADV ortak sözleşmesi §6): başka dersin ön koşulu olan ders silinemez
// (409 course_required_as_prerequisite) ve ADV temizliği silme commit'inden sonra olayla çalışır. Bu yüzden önce kurallar
// API ile silinir, sonra dersler. Talepler tarihsel kayıttır: ders silinince satır kalır (onaylı talebin kararı değişmez,
// Pending olan CourseDeleted olur); dersin ön koşulları, kontenjanı ve tamamlama kayıtları temizlenir.
import { test, expect } from '@playwright/test';
import { readFile } from 'node:fs/promises';

// Çok kullanıcılı gerçek tarayıcı senaryoları yavaş ortamda 30 sn varsayılanını aşar (09.12.2026 ilk koşu).
// Yalnız bu dosyanın süre bütçesi; doğrulamalar ve ortak playwright.config.mjs değişmez (onay: Sinem).
test.describe.configure({ timeout: 120_000 });

const baseURL = process.env.E2E_BASE_URL || 'http://localhost:8080';
const HARD = 1, SOFT = 2;
const AUTO_APPROVED = 4; // EnrolmentRequestStatus.AutoApproved (sayısal)
const SUBMIT = /^(Create enrolment request|Complete unfinished request)$/;
const HIDDEN_MESSAGE = 'This course has a prerequisite you do not have permission to view; contact your advisor.';

async function login(page, user, password) {
  // InteractiveServer render onayını bekle (asg-file.spec.mjs ile aynı yöntem).
  const ready = page.waitForEvent('websocket', { predicate: ws => ws.url().includes('/_blazor') })
    .then(ws => ws.waitForEvent('framesent', { predicate: e => Buffer.from(e.payload).includes(Buffer.from('OnRenderCompleted')) }));
  await page.goto('/login');
  await ready;
  await page.getByLabel('Username', { exact: true }).fill(user);
  await page.getByLabel('Password', { exact: true }).fill(password); // izole, rastgele fixture parolası
  await page.getByRole('button', { name: 'Log in', exact: true }).click();
  // Giriş sonrası yönlendirme: yavaş ortamda 5 sn varsayılanı aşıldı (2. koşu); yalnız bekleme süresi (onay: Sinem).
  await expect(page).toHaveURL(/\/$/, { timeout: 30_000 });
  const response = await page.request.get('/api/v1/antiforgery');
  expect(response.ok()).toBeTruthy();
  return { 'X-CSRF-TOKEN': (await response.json()).token };
}

/** Yönetici, öğretmen ve öğrenci oturumları; test başına yeni kategori ve dersler. Temizlik başarıda da hatada da yapılır. */
async function advData(browser) {
  const credentials = JSON.parse(await readFile(process.env.E2E_ADMIN_FIXTURE, 'utf8'));
  const contexts = [];
  async function session(user) {
    const context = await browser.newContext({ baseURL });
    contexts.push(context);
    const page = await context.newPage();
    return { page, headers: await login(page, user, credentials.password) };
  }
  const courses = [];
  let category;
  let admin;
  let cleaned = false;
  try {
    admin = await session(credentials.username);
    const teacher = await session(credentials.teacherUsername);
    const learner = await session(credentials.learnerUsername);
    const created = await admin.page.request.post('/api/v1/categories', { headers: admin.headers, data: { name: 'E2E ADV ' + crypto.randomUUID() } });
    expect(created.status()).toBe(201);
    category = await created.json();
    const api = admin.page.request;
    return {
      credentials, admin, teacher, learner,
      async course({ visible = true, label = 'Ders' } = {}) {
        const unique = crypto.randomUUID();
        const fullName = `E2E ADV ${label} ${unique}`;
        const shortName = 'E2E-ADV-' + unique;
        const r = await api.post('/api/v1/courses', { headers: admin.headers, data: { categoryId: category.id, fullName, shortName, visible } });
        expect(r.status()).toBe(201);
        const value = await r.json();
        courses.push(value.id);
        return { id: value.id, fullName, shortName };
      },
      async enrol(courseId, userId, role) {
        const r = await api.post(`/api/v1/courses/${courseId}/enrolments`, { headers: admin.headers, data: { userId, role } });
        expect(r.status()).toBe(201);
      },
      async complete(courseId, userId) {
        const r = await api.put(`/api/v1/courses/${courseId}/completions/${userId}`, { headers: admin.headers, data: { completedAt: new Date().toISOString() } });
        expect(r.status()).toBe(200);
      },
      async prerequisite(courseId, requiredCourseId, kind, note = null) {
        const r = await api.post(`/api/v1/courses/${courseId}/prerequisites`, { headers: admin.headers, data: { requiredCourseId, kind, note } });
        expect(r.status()).toBe(201);
        return r.json();
      },
      async settings(courseId, maxActiveStudents) {
        const current = await api.get(`/api/v1/courses/${courseId}/advising-settings`);
        expect(current.status()).toBe(200);
        const { version } = await current.json();
        const r = await api.put(`/api/v1/courses/${courseId}/advising-settings`, { headers: admin.headers, data: { maxActiveStudents, requiresAdvisorApproval: false, version } });
        expect(r.status()).toBe(200);
      },
      /** Kurallar → dersler (ters sıra) → kategori; afterDelete, oturumlar kapanmadan silme sonrası doğrulama içindir. */
      async cleanup(afterDelete) {
        if (cleaned) return;
        cleaned = true;
        try {
          for (const id of courses) {
            const rules = await api.get(`/api/v1/courses/${id}/prerequisites`);
            expect(rules.status()).toBe(200);
            for (const rule of await rules.json())
              expect((await api.delete(`/api/v1/courses/${id}/prerequisites/${rule.id}?version=${rule.version}`, { headers: admin.headers })).status()).toBe(204);
          }
          for (const id of [...courses].reverse()) expect((await api.delete(`/api/v1/courses/${id}`, { headers: admin.headers })).status()).toBe(204);
          expect((await api.delete(`/api/v1/categories/${category.id}`, { headers: admin.headers })).status()).toBe(204);
          if (afterDelete) await afterDelete();
        } finally { for (const c of contexts) await c.close(); }
      }
    };
  } catch (error) {
    if (admin) {
      for (const id of [...courses].reverse()) await admin.page.request.delete(`/api/v1/courses/${id}`, { headers: admin.headers });
      if (category) await admin.page.request.delete(`/api/v1/categories/${category.id}`, { headers: admin.headers });
    }
    for (const c of contexts) await c.close();
    throw error;
  }
}

/** Öğrenci uygunluk sayfasını açar; tarayıcının aldığı gerçek ağ yanıtını (ham gövde ve JSON) döndürür. */
async function openEligibility(learner, courseId) {
  const response = learner.page.waitForResponse(r =>
    r.request().method() === 'GET' && new URL(r.url()).pathname.endsWith(`/api/v1/courses/${courseId}/enrollment-eligibility`));
  await learner.page.goto(`/courses/${courseId}/enrollment`);
  const r = await response;
  expect(r.status()).toBe(200);
  const raw = await r.text();
  await expect(learner.page.getByRole('heading', { name: 'Eligibility' })).toBeVisible();
  return { raw, body: JSON.parse(raw) };
}

/** canSubmit=false: tarayıcıda tıklanabilir talep düğmesi yoktur ve gerekçe listelenir. */
async function expectSubmitClosed(page, reason) {
  await expect(page.getByTestId('blocking-reasons')).toContainText(reason);
  await expect(page.getByRole('button', { name: SUBMIT, disabled: false })).toHaveCount(0);
}

/** API düzeyinde talep (tarayıcı dışında); öğrenci kimliği gönderilmez, oturumdan gelir. */
async function submitByApi(learner, courseId) {
  const r = await learner.page.request.post(`/api/v1/courses/${courseId}/enrollment-requests`, { headers: learner.headers });
  return { status: r.status(), raw: await r.text() };
}

function escape(text) { return text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&'); }

function noRequiredCourse(raw, courseId) {
  expect(raw).not.toMatch(new RegExp(`"requiredCourseId"\\s*:\\s*${courseId}\\b`));
}

test('T-ADV-01 (ADV-FR-01): öğretmen ön koşulu arayüzden tanımlar, öğrenci uygunluk ekranında görür', async ({ browser }) => {
  const data = await advData(browser);
  try {
    const required = await data.course({ label: 'Temel' });
    const target = await data.course({ label: 'Hedef' });
    await data.enrol(target.id, data.credentials.teacherId, 'EditingTeacher');
    const { page } = data.teacher;

    await page.goto(`/courses/${target.id}`);
    await page.getByRole('link', { name: 'Manage prerequisites' }).click();
    await expect(page.getByRole('heading', { name: 'Course prerequisites' })).toBeVisible();
    await page.getByRole('button', { name: 'Add prerequisite' }).click();
    await page.getByLabel('Required course ID').fill(String(required.id));
    await page.getByLabel('Required course ID').press('Tab');
    await page.getByLabel('Type').selectOption(String(HARD));
    await page.getByLabel('Note (optional)').fill('E2E zorunlu');
    await page.getByLabel('Note (optional)').press('Tab');
    const posted = page.waitForResponse(r => r.request().method() === 'POST' && new URL(r.url()).pathname.endsWith(`/courses/${target.id}/prerequisites`));
    await page.getByRole('button', { name: 'Save', exact: true }).click();
    expect((await posted).status()).toBe(201);
    await expect(page.getByText('Prerequisite added.')).toBeVisible();
    await expect(page.locator('tbody tr')).toHaveCount(1);
    await expect(page.locator('tbody tr')).toContainText(`Course #${required.id}`);
    await expect(page.locator('tbody tr')).toContainText('E2E zorunlu');

    // WBS-2 §3.3 API'sinde görünür.
    const list = await (await data.admin.page.request.get(`/api/v1/courses/${target.id}/prerequisites`)).json();
    expect(list).toEqual([expect.objectContaining({ courseId: target.id, requiredCourseId: required.id, kind: HARD, note: 'E2E zorunlu' })]);

    const { body } = await openEligibility(data.learner, target.id);
    expect(body.prerequisites.hardSatisfied).toBe(false);
    expect(body.prerequisites.unmetHard).toEqual([expect.objectContaining({ requiredCourseId: required.id, kind: HARD })]);
    const hard = data.learner.page.getByTestId('hard-prerequisites');
    await expect(hard).toContainText('Not met');
    await expect(hard.locator('li')).toHaveCount(1);
    // Öğrenci arayüzü dersi "Ad (KısaAd)" olarak gösterir; CRS adı okunamazsa "Ders #id".
    await expect(hard.locator('li')).toHaveText(new RegExp(`^(${escape(required.fullName)} \\(${escape(required.shortName)}\\)|Course #${required.id}) — E2E zorunlu$`));
  } finally { await data.cleanup(); }
});

test('T-ADV-02 (ADV-FR-02): zorunlu ön koşul sağlanmadan talep engellenir; tarayıcıda düğme kapalı, API 422', async ({ browser }) => {
  const data = await advData(browser);
  try {
    const required = await data.course({ label: 'Zorunlu' });
    const target = await data.course({ label: 'Hedef' });
    await data.prerequisite(target.id, required.id, HARD);

    const { body } = await openEligibility(data.learner, target.id);
    expect(body).toMatchObject({ requiresAdvisorApproval: false, canSubmit: false, alreadyActiveStudent: false, pendingRequest: null });
    expect(body.prerequisites.hardSatisfied).toBe(false);
    await expectSubmitClosed(data.learner.page, 'You do not meet the required prerequisites yet.');

    const rejected = await submitByApi(data.learner, target.id);
    expect(rejected.status).toBe(422);
    const error = JSON.parse(rejected.raw).error;
    expect(error.code).toBe('adv_prerequisite_not_met');
    expect(error.message).toContain(required.fullName);
    const mine = await (await data.learner.page.request.get('/api/v1/enrollment-requests/mine')).json();
    expect(JSON.stringify(mine)).not.toMatch(new RegExp(`"courseId"\\s*:\\s*${target.id}\\b`));

    // Kontrol: ön koşul tamamlanınca aynı öğrenci için düğme açılır (engelin nedeni ön koşuldu).
    await data.complete(required.id, data.credentials.learnerId);
    const after = await openEligibility(data.learner, target.id);
    expect(after.body.canSubmit).toBe(true);
    await expect(data.learner.page.getByRole('button', { name: 'Create enrolment request', disabled: false })).toBeVisible();
  } finally { await data.cleanup(); }
});

test('T-ADV-03 (ADV-FR-03): yumuşak ön koşul uyarısına rağmen kayıt yapılır', async ({ browser }) => {
  const data = await advData(browser);
  try {
    const hardDone = await data.course({ label: 'Tamamlanan' });
    const soft = await data.course({ label: 'Önerilen' });
    const target = await data.course({ label: 'Hedef' });
    await data.prerequisite(target.id, hardDone.id, HARD);
    await data.prerequisite(target.id, soft.id, SOFT, 'E2E önerilen');
    await data.complete(hardDone.id, data.credentials.learnerId);

    const { body } = await openEligibility(data.learner, target.id);
    expect(body).toMatchObject({ requiresAdvisorApproval: false, canSubmit: true });
    expect(body.prerequisites.hardSatisfied).toBe(true);
    expect(body.prerequisites.unmetSoft).toEqual([expect.objectContaining({ requiredCourseId: soft.id, kind: SOFT })]);
    const page = data.learner.page;
    await expect(page.getByTestId('soft-prerequisites')).toContainText('Does not block the request.');

    const posted = page.waitForResponse(r => r.request().method() === 'POST' && new URL(r.url()).pathname.endsWith(`/courses/${target.id}/enrollment-requests`));
    await page.getByRole('button', { name: 'Create enrolment request', disabled: false }).click();
    const response = await posted;
    expect(response.status()).toBe(201);
    const result = await response.json();
    expect(result.created).toBe(true);
    expect(result.softWarnings).toEqual([expect.objectContaining({ requiredCourseId: soft.id })]);
    await expect(page.getByTestId('submit-result')).toContainText('You are enrolled;');
    await expect(page.getByTestId('submit-result')).toContainText('Recommended courses you have not completed yet');

    const enrolled = await (await page.request.get(`/api/v1/courses/${target.id}/enrollment-eligibility`)).json();
    expect(enrolled).toMatchObject({ alreadyActiveStudent: true, canSubmit: false });

    // U-8: ders silindikten sonra otomatik onaylı talep tarihsel kayıt olarak kalır, durumu ve kararı değişmez.
    const before = (await (await page.request.get('/api/v1/enrollment-requests/mine')).json()).find(r => r.id === result.request.id);
    expect(before).toMatchObject({ courseId: target.id, status: AUTO_APPROVED });
    await data.cleanup(async () => {
      const after = (await (await page.request.get('/api/v1/enrollment-requests/mine')).json()).find(r => r.id === result.request.id);
      expect(after).toMatchObject({ courseId: target.id, status: AUTO_APPROVED, decidedAt: before.decidedAt, decidedByUserId: before.decidedByUserId });
    });
  } finally { await data.cleanup(); }
});

test('T-ADV-06 (ADV-FR-06): kontenjan doluyken talep engellenir; tarayıcıda düğme kapalı, API 409', async ({ browser }) => {
  const data = await advData(browser);
  try {
    const filler = data.credentials.learner2Id;
    expect(filler, 'Fixture ikinci öğrenci (learner2Id) içermiyor; T-ADV-06 öğretmen hesabını Student olarak kullanmaz.').toBeGreaterThan(0);
    const target = await data.course({ label: 'Kontenjan' });
    await data.settings(target.id, 1);
    await data.enrol(target.id, filler, 'Student');

    const { body } = await openEligibility(data.learner, target.id);
    expect(body).toMatchObject({ requiresAdvisorApproval: false, canSubmit: false, alreadyActiveStudent: false });
    expect(body.capacity).toMatchObject({ maxActiveStudents: 1, activeStudents: 1, isFull: true });
    expect(body.prerequisites.hardSatisfied).toBe(true);
    await expect(data.learner.page.getByTestId('capacity')).toHaveText('Full (1/1)');
    await expectSubmitClosed(data.learner.page, 'The course is full.');

    const rejected = await submitByApi(data.learner, target.id);
    expect(rejected.status).toBe(409);
    expect(JSON.parse(rejected.raw).error.code).toBe('adv_course_full');
    const after = await (await data.learner.page.request.get(`/api/v1/courses/${target.id}/enrollment-eligibility`)).json();
    expect(after).toMatchObject({ alreadyActiveStudent: false, pendingRequest: null });
    expect(after.capacity.activeStudents).toBe(1);
  } finally { await data.cleanup(); }
});

test('Gizli ön koşul maskelemesi: tarayıcıda ve ağ yanıtlarında gizli ders kimliği ve adı görünmez', async ({ browser }) => {
  const data = await advData(browser);
  try {
    const hidden = await data.course({ visible: false, label: 'Gizli' });
    const hardTarget = await data.course({ label: 'Zorunlu hedef' });
    const softTarget = await data.course({ label: 'Önerilen hedef' });
    // Yönetici gizli dersi görebildiği için kuralı tanımlayabilir (K9).
    await data.prerequisite(hardTarget.id, hidden.id, HARD, 'gizli not');
    await data.prerequisite(softTarget.id, hidden.id, SOFT, 'gizli not');
    await data.enrol(hardTarget.id, data.credentials.teacherId, 'EditingTeacher');
    const page = data.learner.page;
    const leaks = [hidden.fullName, hidden.shortName, `Course #${hidden.id}`, 'gizli not'];

    // Zorunlu gizli ön koşul: uygunluk yanıtı ve sayfa.
    const hard = await openEligibility(data.learner, hardTarget.id);
    noRequiredCourse(hard.raw, hidden.id);
    for (const leak of leaks) expect(hard.raw).not.toContain(leak);
    expect(hard.body.canSubmit).toBe(false);
    expect(hard.body.prerequisites).toMatchObject({
      hardSatisfied: false, unmetHard: [], hasHiddenHardPrerequisite: true, hiddenPrerequisiteMessage: HIDDEN_MESSAGE });
    await expect(page.getByTestId('hidden-hard')).toBeVisible();
    await expect(page.getByTestId('hidden-prerequisite')).toBeVisible();
    for (const leak of leaks) await expect(page.locator('body')).not.toContainText(leak);
    await expectSubmitClosed(page, 'You do not meet the required prerequisites yet.');

    // API 422 gövdesi de maskelenir.
    const rejected = await submitByApi(data.learner, hardTarget.id);
    expect(rejected.status).toBe(422);
    expect(JSON.parse(rejected.raw).error).toMatchObject({ code: 'adv_prerequisite_not_met', message: HIDDEN_MESSAGE });
    noRequiredCourse(rejected.raw, hidden.id);
    for (const leak of leaks) expect(rejected.raw).not.toContain(leak);

    // Önerilen gizli ön koşul: talep engellenmez; tarayıcıdaki POST yanıtında uyarı maskelenir.
    const soft = await openEligibility(data.learner, softTarget.id);
    noRequiredCourse(soft.raw, hidden.id);
    for (const leak of leaks) expect(soft.raw).not.toContain(leak);
    expect(soft.body).toMatchObject({ canSubmit: true });
    expect(soft.body.prerequisites).toMatchObject({ unmetSoft: [], hasHiddenSoftPrerequisite: true });
    await expect(page.getByTestId('hidden-soft')).toBeVisible();
    const posted = page.waitForResponse(r => r.request().method() === 'POST' && new URL(r.url()).pathname.endsWith(`/courses/${softTarget.id}/enrollment-requests`));
    await page.getByRole('button', { name: 'Create enrolment request', disabled: false }).click();
    const response = await posted;
    expect(response.status()).toBe(201);
    const raw = await response.text();
    noRequiredCourse(raw, hidden.id);
    for (const leak of leaks) expect(raw).not.toContain(leak);
    expect(JSON.parse(raw)).toMatchObject({ created: true, softWarnings: [], hasHiddenSoftPrerequisite: true, hiddenPrerequisiteMessage: HIDDEN_MESSAGE });
    await expect(page.getByTestId('submit-hidden-prerequisite')).toBeVisible();
    for (const leak of leaks) await expect(page.locator('body')).not.toContainText(leak);

    // K9b: gizli dersi göremeyen öğretmenin yönetim listesinde kural yoktur; yönetici görür (kontrol).
    const teacherPage = data.teacher.page;
    const listed = teacherPage.waitForResponse(r => r.request().method() === 'GET' && new URL(r.url()).pathname.endsWith(`/courses/${hardTarget.id}/prerequisites`));
    await teacherPage.goto(`/courses/${hardTarget.id}/manage-prerequisites`);
    const teacherRaw = await (await listed).text();
    expect(JSON.parse(teacherRaw)).toEqual([]);
    for (const leak of leaks) expect(teacherRaw).not.toContain(leak);
    await expect(teacherPage.getByText('This course has no prerequisites.')).toBeVisible();
    for (const leak of leaks) await expect(teacherPage.locator('body')).not.toContainText(leak);
    const adminList = await (await data.admin.page.request.get(`/api/v1/courses/${hardTarget.id}/prerequisites`)).json();
    expect(adminList).toEqual([expect.objectContaining({ requiredCourseId: hidden.id })]);
  } finally { await data.cleanup(); }
});
