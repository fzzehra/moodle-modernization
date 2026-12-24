// YZ destekli (Claude Code): sayfalar arası geçiş (View Transitions + Blazor gelişmiş gezinmesi).
// Örnek veri (ogrenci1) gerekir; sarmalayıcı yalnız çağrıları sayar, geçişi değiştirmez.
import { test, expect } from '@playwright/test';

// Otomasyonda süslü efektler varsayılan kapalıdır (js/*.js, navigator.webdriver); bu dosya efektin kendisini sınar ve açıkça açar.
const enableEffects = context => context.addInitScript(() => localStorage.setItem('moodle-fx-automation', 'on'));
test.beforeEach(async ({ context }) => { await enableEffects(context); });

const user = 'ogrenci1';

async function login(page) {
  const ready = page.waitForEvent('websocket', { predicate: ws => ws.url().includes('/_blazor') })
    .then(ws => ws.waitForEvent('framesent', { predicate: e => Buffer.from(e.payload).includes(Buffer.from('OnRenderCompleted')) }));
  await page.goto('/login');
  await ready;
  await page.getByLabel('Username', { exact: true }).fill(user);
  await page.getByLabel('Password', { exact: true }).fill(user);
  await page.getByRole('button', { name: 'Log in', exact: true }).click();
  await expect(page).toHaveURL(/\/$/);
  await expect(page.locator('main')).toBeVisible();
}

const count = (page) => page.evaluate(() => window.__vtCalls || 0);
async function instrument(page) {
  await page.evaluate(() => {
    window.__vtCalls = 0; window.__vtNames = [];
    const original = document.startViewTransition.bind(document);
    document.startViewTransition = (cb) => {
      window.__vtCalls++;
      const t = original(cb);
      t.ready.then(() => window.__vtNames.push(document.documentElement.getAnimations({ subtree: true })
        .map(a => a.effect.pseudoElement).filter(Boolean))).catch(() => {});
      return t;
    };
  });
}
const menu = (page, href) => page.locator(`nav[aria-label="Main menu"] a[href="${href}"]`);

test('enhanced navigation to another page runs one view transition and cleans up', async ({ page }) => {
  await login(page); await instrument(page);
  await menu(page, 'courses').click();
  await expect(page.getByRole('heading', { level: 1, name: 'Courses' })).toBeVisible();
  await expect.poll(() => count(page)).toBe(1);
  await expect(page.locator('html')).not.toHaveClass(/vt-active/);
  const names = (await page.evaluate(() => window.__vtNames)).flat().join(' ');
  expect(names).toContain('app-main');
});

test('same-path navigation does not start a transition', async ({ page }) => {
  await login(page);
  await menu(page, 'courses').click();
  await expect(page.getByRole('heading', { level: 1, name: 'Courses' })).toBeVisible();
  await instrument(page);
  await menu(page, 'courses').click();
  await page.waitForTimeout(600);
  expect(await count(page)).toBe(0);
});

test('a course link morphs into the course page (course-hero) and the name is removed afterwards', async ({ page }) => {
  await login(page);
  await menu(page, 'courses').click();
  await expect(page.getByRole('heading', { level: 1, name: 'Courses' })).toBeVisible();
  await instrument(page);
  await page.locator('table a[href="courses/1"]').first().click();
  await expect(page).toHaveURL(/\/courses\/1$/);
  await expect.poll(() => count(page)).toBe(1);
  await expect.poll(async () => (await page.evaluate(() => window.__vtNames)).flat().join(' ')).toContain('course-hero');
  await expect(page.locator('[data-vt-hero]')).toHaveCount(0);
  await expect(page.locator('[style*="view-transition-name"]')).toHaveCount(0);
});

test('prefers-reduced-motion: navigation works without any transition', async ({ browser }) => {
  const context = await browser.newContext({ reducedMotion: 'reduce' });
  await enableEffects(context);
  const page = await context.newPage();
  await login(page); await instrument(page);
  await menu(page, 'courses').click();
  await expect(page.getByRole('heading', { level: 1, name: 'Courses' })).toBeVisible();
  expect(await count(page)).toBe(0);
  await context.close();
});

test('without View Transitions support navigation is normal', async ({ browser }) => {
  const context = await browser.newContext();
  await enableEffects(context);
  await context.addInitScript(() => { Object.defineProperty(Document.prototype, 'startViewTransition', { value: undefined, configurable: true }); });
  const page = await context.newPage();
  await login(page);
  await menu(page, 'courses').click();
  await expect(page.getByRole('heading', { level: 1, name: 'Courses' })).toBeVisible();
  await expect(page.locator('html')).not.toHaveClass(/vt-active/);
  await context.close();
});

test('unknown address shows the 404 card (status 404)', async ({ page }) => {
  await login(page);
  const response = await page.goto('/olmayan-sayfa');
  expect(response.status()).toBe(404);
  await expect(page.getByRole('heading', { level: 1, name: 'Page not found' })).toBeVisible();
});
