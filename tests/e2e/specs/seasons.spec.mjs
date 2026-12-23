// YZ destekli (Claude Code): "Effects" menüsü ve mevsim efektleri. Örnek veri kullanıcısıyla yalnız okur.
import { test, expect } from '@playwright/test';

// Otomasyonda süslü efektler varsayılan kapalıdır (js/*.js, navigator.webdriver); bu dosya efektin kendisini sınar ve açıkça açar.
const enableEffects = context => context.addInitScript(() => localStorage.setItem('moodle-fx-automation', 'on'));
test.beforeEach(async ({ context }) => { await enableEffects(context); });

const user = 'ogrenci1';
const summary = page => page.locator('details.app-effects > summary');
const season = page => page.evaluate(() => document.documentElement.dataset.season ?? null);
const painted = page => page.evaluate(() => {
  const c = document.querySelector('canvas.app-season');
  if (!c) return 0;
  const d = c.getContext('2d').getImageData(0, 0, c.width, c.height).data;
  let n = 0;
  for (let i = 3; i < d.length; i += 4) if (d[i]) n++;
  return n;
});

async function login(page) {
  const ready = page.waitForEvent('websocket', { predicate: ws => ws.url().includes('/_blazor') })
    .then(ws => ws.waitForEvent('framesent', { predicate: e => Buffer.from(e.payload).includes(Buffer.from('OnRenderCompleted')) }));
  await page.goto('/login');
  await ready;
  await page.getByLabel('Username', { exact: true }).fill(user);
  await page.getByLabel('Password', { exact: true }).fill(user);
  await page.getByRole('button', { name: 'Log in', exact: true }).click();
  await expect(page).toHaveURL(/\/$/);
}

test('the menu opens with the keyboard, arrows move between controls and Escape returns focus', async ({ page }) => {
  await login(page);
  await summary(page).focus();
  await page.keyboard.press('Enter');
  await expect(page.locator('details.app-effects')).toHaveAttribute('open', '');
  await page.keyboard.press('Tab');
  await expect(page.locator('[data-theme-toggle]')).toBeFocused();
  await page.keyboard.press('ArrowDown');
  await expect(page.locator('[data-trail-toggle], [data-season-toggle]').first()).toBeFocused();
  await page.keyboard.press('Escape');
  await expect(page.locator('details.app-effects')).not.toHaveAttribute('open', '');
  await expect(summary(page)).toBeFocused();
});

test('a chosen season paints particles that never block clicks, survives navigation and reload, and turns off', async ({ page }) => {
  await login(page);
  await summary(page).click();
  await page.locator('[data-season-select]').selectOption('autumn');
  expect(await season(page)).toBe('autumn');
  await expect.poll(() => painted(page)).toBeGreaterThan(0);
  expect(await page.evaluate(() => getComputedStyle(document.querySelector('canvas.app-season')).pointerEvents)).toBe('none');
  expect(await page.evaluate(() => document.elementFromPoint(innerWidth / 2, 400) !== document.querySelector('canvas.app-season'))).toBe(true);

  await page.evaluate(() => { window.__sameDocument = true; });
  await page.locator('.app-nav a', { hasText: 'Courses' }).first().click();
  await expect(page.getByRole('heading', { level: 1, name: 'Courses' })).toBeVisible();
  expect(await page.evaluate(() => window.__sameDocument)).toBe(true);
  expect(await season(page)).toBe('autumn');
  await expect.poll(() => painted(page)).toBeGreaterThan(0);

  await page.reload();
  expect(await season(page)).toBe('autumn');
  await summary(page).click();
  await expect(page.locator('[data-season-select]')).toHaveValue('autumn');

  await page.locator('[data-season-toggle]').click();
  await expect(page.locator('[data-season-toggle]')).toHaveAttribute('aria-pressed', 'false');
  expect(await season(page)).toBeNull();
  await expect.poll(() => painted(page)).toBe(0);
});

test('with reduced motion the particles stay off while the static decorations remain', async ({ browser }) => {
  const context = await browser.newContext({ reducedMotion: 'reduce' });
  await enableEffects(context);
  const page = await context.newPage();
  await login(page);
  expect(await season(page)).not.toBeNull();
  await page.waitForTimeout(1500);
  expect(await painted(page)).toBe(0);
  expect(await page.locator('.app-season-art svg:visible').count()).toBeGreaterThan(0);
  await context.close();
});
