// T-ADV-07 hazırlık (depo dışı): öğrenciye ait gerekçeli reddedilmiş talep, görünür bir alternatif ve gizli bir ders.
// Ret, site yöneticisinin gerçek karar ucuyla verilir (adv.request.decide site bağlamında yalnız site yöneticisinde).
// Kimlikler adım adım STATE dosyasına yazılır; temizlik hata durumunda da bu dosyadan yapılır. Parola yazılmaz.
import { test, expect } from '@playwright/test';
import { credentials, saveState, session } from '../t07-helpers.mjs';

const PENDING = 1, REJECTED = 3;
const REASON = 'E2E T-ADV-07: danışman bu dönem için kaydı uygun görmedi.';

test('T-ADV-07 hazırlık: gerekçeli reddedilmiş talep, görünür alternatif, gizli ders', async ({ browser }) => {
  const c = await credentials();
  const state = { categoryId: null, courses: [], learnerId: c.learnerId };
  await saveState(state);
  const admin = await session(browser, c.username, c.password);
  const learner = await session(browser, c.learnerUsername, c.password);

  const created = await admin.api.post('/api/v1/categories', { headers: admin.headers, data: { name: 'E2E T-ADV-07 ' + crypto.randomUUID() } });
  expect(created.status()).toBe(201);
  state.categoryId = (await created.json()).id;
  await saveState(state);

  async function course(label, visible) {
    const unique = crypto.randomUUID().slice(0, 8);
    const shortName = `E2E-T07-${label}-${unique}`;
    const fullName = `E2E T-ADV-07 ${label} ${unique}`;
    const r = await admin.api.post('/api/v1/courses', { headers: admin.headers, data: { categoryId: state.categoryId, fullName, shortName, visible } });
    expect(r.status()).toBe(201);
    const value = { id: (await r.json()).id, shortName, fullName, visible };
    state.courses.push(value);
    await saveState(state);
    return value;
  }
  const rejected = await course('RED', true);
  const alternative = await course('ALT', true);
  const hidden = await course('GIZLI', false);

  // Reddedilen derste danışman onayı açık: öğrenci talebi Pending kalır.
  const current = await admin.api.get(`/api/v1/courses/${rejected.id}/advising-settings`);
  expect(current.status()).toBe(200);
  const settings = await admin.api.put(`/api/v1/courses/${rejected.id}/advising-settings`, {
    headers: admin.headers, data: { maxActiveStudents: null, requiresAdvisorApproval: true, version: (await current.json()).version } });
  expect(settings.status()).toBe(200);

  const submitted = await learner.api.post(`/api/v1/courses/${rejected.id}/enrollment-requests`, { headers: learner.headers });
  expect(submitted.status()).toBe(201);
  const mine = await learner.api.get('/api/v1/enrollment-requests/mine');
  expect(mine.status()).toBe(200);
  const request = (await mine.json()).find(r => r.courseId === rejected.id);
  expect(request?.status).toBe(PENDING);
  state.requestId = request.id;
  await saveState(state);

  const decided = await admin.api.post(`/api/v1/enrollment-requests/${request.id}/decision`, {
    headers: admin.headers, data: { decision: 'reject', reason: REASON, version: request.version } });
  expect(decided.status()).toBe(200);
  const decision = await decided.json();
  expect(decision.status).toBe(REJECTED);
  expect(decision.reason).toBe(REASON);

  // API düzeyi ön kontrol (tarayıcı senaryosundan bağımsız kanıt).
  const alternatives = await learner.api.get(`/api/v1/students/me/plan/alternatives/${rejected.id}`);
  expect(alternatives.status()).toBe(200);
  const ids = (await alternatives.json()).map(x => x.courseId);
  expect(ids).toContain(alternative.id);
  expect(ids).not.toContain(hidden.id);
  expect(ids).not.toContain(rejected.id);

  Object.assign(state, {
    rejectedCourseId: rejected.id, visibleShortName: alternative.shortName, hiddenShortName: hidden.shortName,
    reason: REASON, decisionStatus: decision.status, apiAlternativeCount: ids.length, prepared: true
  });
  await saveState(state);
  await admin.context.close();
  await learner.context.close();
});
