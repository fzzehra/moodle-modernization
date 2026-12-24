// YZ destekli (Claude Code): maskot "Bilge": görünürlük, tıklama, menü tercihi, başarı tepkileri, konfeti, dar ekran.
// Gerçek ödev/not/onay akışı bu dosyada sürülmez (fixture gerektirir); tepki, sayfaların kullandığı bildirim biçimiyle
// (p.crs-notice[role=status]) DOM'a eklenerek sınanır. Metinler SubmissionForm, GradeEditor ve AdvisorRequests kaynağından alınmıştır.
import { test, expect } from '@playwright/test';

// Otomasyonda süslü efektler varsayılan kapalıdır (js/*.js, navigator.webdriver); bu dosya efektin kendisini sınar ve açıkça açar.
const enableEffects = context => context.addInitScript(() => localStorage.setItem('moodle-fx-automation', 'on'));
test.beforeEach(async ({ context }) => { await enableEffects(context); });

const user = 'ogrenci1';
const owl = page => page.locator('.app-mascot');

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

const notify = (page, text) => page.evaluate(t => {
  const p = document.createElement('p');
  p.className = 'crs-notice'; p.setAttribute('role', 'status'); p.textContent = t;
  document.querySelector('main').appendChild(p);
}, text);
const confetti = page => page.locator('canvas.app-confetti');

test('the owl is a small labelled button in the bottom right and waves when clicked', async ({ page }) => {
  await page.setViewportSize({ width: 1366, height: 900 });
  await login(page);
  await expect(owl(page)).toBeVisible();
  const box = await owl(page).boundingBox();
  expect(Math.round(box.width)).toBe(72);
  expect(box.x + box.width).toBeGreaterThan(1366 - 40);
  expect(box.y + box.height).toBeGreaterThan(900 - 40);
  await expect(owl(page)).toHaveAttribute('aria-label', /Bilge the owl/);
  await owl(page).click();
  await expect(owl(page)).toHaveClass(/is-wave/);
  await expect(owl(page)).not.toHaveClass(/is-wave/, { timeout: 4000 });
});

test('success notices make the owl react and confetti lasts about 1.5 s without blocking clicks', async ({ page }) => {
  await page.setViewportSize({ width: 1366, height: 900 });
  await login(page);
  await notify(page, 'Grade saved and transferred to the gradebook.');
  await expect(owl(page)).toHaveClass(/is-thumb/);
  await notify(page, 'Request approved; Ada Lovelace has been enrolled in the course.');
  await expect(owl(page)).toHaveClass(/is-cheer/);
  await notify(page, 'Submission saved.');
  await expect(owl(page)).not.toHaveClass(/is-jump/);
  await notify(page, 'Submission sent.');
  await expect(owl(page)).toHaveClass(/is-jump/);
  await expect(confetti(page)).toHaveCount(1);
  expect(await page.evaluate(() => getComputedStyle(document.querySelector('canvas.app-confetti')).pointerEvents)).toBe('none');
  expect(await page.evaluate(() => document.elementFromPoint(300, 300) !== document.querySelector('canvas.app-confetti'))).toBe(true);
  await expect(confetti(page)).toHaveCount(0, { timeout: 3000 });
});

test('the menu toggle hides the owl, survives navigation and reload, and turns it back on', async ({ page }) => {
  await page.setViewportSize({ width: 1366, height: 900 });
  await login(page);
  await page.locator('details.app-effects > summary').click();
  await page.locator('[data-mascot-toggle]').click();
  await expect(page.locator('[data-mascot-toggle]')).toHaveAttribute('aria-pressed', 'false');
  await expect(owl(page)).toBeHidden();
  await page.evaluate(() => { window.__sameDocument = true; });
  await page.locator('.app-nav a', { hasText: 'Courses' }).first().click();
  await expect(page.getByRole('heading', { level: 1, name: 'Courses' })).toBeVisible();
  expect(await page.evaluate(() => window.__sameDocument)).toBe(true);
  await expect(owl(page)).toBeHidden();
  await page.reload();
  await expect(owl(page)).toBeHidden();
  await page.locator('details.app-effects > summary').click();
  await page.locator('[data-mascot-toggle]').click();
  await expect(owl(page)).toBeVisible();
});

test('narrow screens hide the owl', async ({ page }) => {
  await page.setViewportSize({ width: 800, height: 900 });
  await login(page);
  await expect(owl(page)).toBeHidden();
});

test('with reduced motion the owl stays still and nothing reacts', async ({ browser }) => {
  const context = await browser.newContext({ reducedMotion: 'reduce', viewport: { width: 1366, height: 900 } });
  await enableEffects(context);
  const page = await context.newPage();
  await login(page);
  await expect(owl(page)).toBeVisible();
  expect(await page.evaluate(() => getComputedStyle(document.querySelector('.mc')).animationName)).toBe('none');
  await notify(page, 'Submission sent.');
  await page.waitForTimeout(500);
  await expect(owl(page)).not.toHaveClass(/is-jump/);
  await expect(confetti(page)).toHaveCount(0);
  await context.close();
});

test('the owl never blocks a button at the bottom right of a long page', async ({ page }) => {
  await page.setViewportSize({ width: 1366, height: 700 });
  await login(page);
  await page.evaluate(() => {
    const b = document.createElement('button');
    b.id = 'e2e-corner'; b.type = 'button'; b.textContent = 'Corner';
    b.style.cssText = 'display:block;margin:900px 0 0 auto;';
    b.addEventListener('click', () => { b.dataset.clicked = '1'; });
    document.querySelector('main').appendChild(b);
  });
  await page.locator('#e2e-corner').scrollIntoViewIfNeeded();
  await page.mouse.wheel(0, 3000);
  await page.locator('#e2e-corner').click({ timeout: 5000 });
  await expect(page.locator('#e2e-corner')).toHaveAttribute('data-clicked', '1');
});

test('over content the owl is half transparent, lets clicks through, shows fully on hover and keeps reacting', async ({ page }) => {
  await page.setViewportSize({ width: 1366, height: 900 });
  await login(page);
  await page.evaluate(() => {
    const p = document.createElement('p');
    p.id = 'e2e-under'; p.textContent = 'Content under the owl';
    p.style.cssText = 'position:fixed;right:1rem;bottom:1.5rem;z-index:1;margin:0;padding:1rem;';
    document.querySelector('main').appendChild(p);
  });
  await expect.poll(() => owl(page).evaluate(el => Number(getComputedStyle(el).opacity)), { timeout: 4000 }).toBeCloseTo(0.35, 1);
  await expect(owl(page)).toBeVisible();
  expect(await page.evaluate(() => getComputedStyle(document.querySelector('.app-mascot')).pointerEvents)).toBe('none');
  const box = await owl(page).boundingBox();
  const hit = await page.evaluate(({ x, y }) => document.elementFromPoint(x, y)?.id, { x: box.x + box.width / 2, y: box.y + box.height / 2 });
  expect(hit).toBe('e2e-under');
  await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2);
  await expect.poll(() => owl(page).evaluate(el => Number(getComputedStyle(el).opacity))).toBeCloseTo(1, 1);
  await page.mouse.move(100, 100);
  await expect.poll(() => owl(page).evaluate(el => Number(getComputedStyle(el).opacity))).toBeCloseTo(0.35, 1);
  await notify(page, 'Grade saved and transferred to the gradebook.');
  await expect(owl(page)).toHaveClass(/is-thumb/);
  await expect.poll(() => owl(page).evaluate(el => Number(getComputedStyle(el).opacity))).toBeCloseTo(1, 1);
});

test('the keyboard can focus the owl and make it wave, fully visible even over content', async ({ page }) => {
  await page.setViewportSize({ width: 1366, height: 900 });
  await login(page);
  await page.evaluate(() => {
    const p = document.createElement('p');
    p.textContent = 'Content under the owl';
    p.style.cssText = 'position:fixed;right:1rem;bottom:1.5rem;z-index:1;margin:0;padding:1rem;';
    document.querySelector('main').appendChild(p);
  });
  await expect.poll(() => owl(page).evaluate(el => Number(getComputedStyle(el).opacity)), { timeout: 4000 }).toBeCloseTo(0.35, 1);
  await owl(page).focus();
  await page.keyboard.press('Enter');
  await expect(owl(page)).toHaveClass(/is-wave/);
  await expect.poll(() => owl(page).evaluate(el => Number(getComputedStyle(el).opacity))).toBeCloseTo(1, 1);
});

test('the owl outline and lines are near-black in the dark theme and unchanged in the light theme; the eyes stay readable', async ({ page }) => {
  await page.setViewportSize({ width: 1366, height: 900 });
  await login(page);
  const read = () => page.evaluate(() => {
    const css = (sel, prop) => getComputedStyle(document.querySelector(sel))[prop];
    return { theme: document.documentElement.getAttribute('data-theme'), body: css('.mc .mc-body', 'stroke'), line: css('.mc .mc-line', 'stroke'),
      cap: css('.mc .mc-cap', 'stroke'), wing: css('.mc .mc-wing-r .mc-body', 'stroke'), eye: css('.mc .mc-eye', 'fill'), pupil: css('.mc .mc-pupil', 'fill') };
  });
  for (const theme of ['dark', 'light']) {
    await page.evaluate(t => localStorage.setItem('moodle-theme', t), theme);
    await page.reload();
    await expect(owl(page)).toBeVisible();
    const c = await read();
    expect(c.theme).toBe(theme);
    const ink = theme === 'dark' ? 'rgb(18, 17, 22)' : 'rgb(0, 29, 57)';
    for (const stroke of [c.body, c.line, c.cap, c.wing]) expect(stroke).toBe(ink);
    expect(c.pupil).toBe(ink);
    expect(c.eye).toBe(theme === 'dark' ? 'rgb(244, 242, 248)' : 'rgb(255, 255, 255)'); // eye white differs from pupil
  }
});
