// T-ADV-07 hazırlık/temizlik yardımcıları (depo dışı). Giriş yöntemi adv-acceptance.spec.mjs ile aynıdır.
import { expect } from '@playwright/test';
import { readFile, writeFile } from 'node:fs/promises';

export const STATE = '/out/t07-state.json';

export async function credentials() {
  return JSON.parse(await readFile(process.env.E2E_ADMIN_FIXTURE, 'utf8'));
}

export async function readState() {
  return JSON.parse(await readFile(STATE, 'utf8'));
}

export async function saveState(state) {
  await writeFile(STATE, JSON.stringify(state, null, 2));
}

export async function session(browser, user, password) {
  const context = await browser.newContext({ baseURL: process.env.E2E_BASE_URL });
  const page = await context.newPage();
  const ready = page.waitForEvent('websocket', { predicate: ws => ws.url().includes('/_blazor') })
    .then(ws => ws.waitForEvent('framesent', { predicate: e => Buffer.from(e.payload).includes(Buffer.from('OnRenderCompleted')) }));
  await page.goto('/login');
  await ready;
  await page.getByLabel('Kullanıcı adı', { exact: true }).fill(user);
  await page.getByLabel('Parola', { exact: true }).fill(password);
  await page.getByRole('button', { name: 'Giriş yap', exact: true }).click();
  await expect(page).toHaveURL(/\/$/, { timeout: 30_000 });
  const response = await page.request.get('/api/v1/antiforgery');
  expect(response.ok()).toBeTruthy();
  return { context, api: page.request, headers: { 'X-CSRF-TOKEN': (await response.json()).token } };
}
