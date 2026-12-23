// YZ destekli (Claude Code): sim izi ve arka plan hareketi gelişmiş gezinme, F5 ve çıkış/giriş sonrasında sürer.
// Örnek veri kullanıcısıyla yalnız okur. Gelişmiş gezinme tuvali siliyordu; fare hareket ettikçe iz geri gelmiyordu.
import { test, expect } from '@playwright/test';

// Otomasyonda süslü efektler varsayılan kapalıdır (js/*.js, navigator.webdriver); bu dosya efektin kendisini sınar ve açıkça açar.
const enableEffects = context => context.addInitScript(() => localStorage.setItem('moodle-fx-automation', 'on'));
test.beforeEach(async ({ context }) => { await enableEffects(context); });

const user = 'ogrenci1';

const canvas = page => page.locator('canvas.app-trail');
const toggle = page => page.locator('[data-trail-toggle]');

// Düğmeler "Effects" menüsündedir; kapalıysa açar (açıksa dokunmaz).
async function openEffects(page) {
  if (!(await page.locator('details.app-effects').evaluate(el => el.open))) await page.locator('details.app-effects > summary').click();
}

// Fareyi oynatır ve hemen ardından bağlı tuvaldeki çizili piksel sayısını okur (parçacıklar 600 ms yaşar).
let step = 0;
async function moveAndCount(page) {
  for (let i = 0; i < 5; i++) {
    step++;
    await page.mouse.move(300 + (step % 40) * 15, 330 + (step % 5) * 12);
  }
  return page.evaluate(async () => {
    await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
    const trail = document.querySelector('canvas.app-trail');
    if (!trail) return 0;
    const data = trail.getContext('2d').getImageData(0, 0, trail.width, trail.height).data;
    let count = 0;
    for (let i = 3; i < data.length; i += 4) if (data[i]) count++;
    return count;
  });
}

const drawing = (page, message) => expect.poll(() => moveAndCount(page), { message }).toBeGreaterThan(0);

const backgroundTimes = page => page.evaluate(() => Object.fromEntries(document.getAnimations()
  .filter(a => (a.animationName === 'motion-glow' || a.animationName === 'motion-wave') && a.playState === 'running')
  .map(a => [a.animationName, Number(a.currentTime)])));

// Giriş formu etkileşimlidir; devre bağlanmadan doldurulan alanlar sıfırlanır.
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

// Menüden gezinme. İşaret, geçişin tam sayfa yüklemesi değil gelişmiş gezinme olduğunu gösterir.
async function navigate(page, name, heading) {
  await page.evaluate(() => { window.__sameDocument = true; });
  await page.locator('.app-nav a', { hasText: name }).first().click();
  await expect(page.getByRole('heading', { level: 1, name: heading })).toBeVisible();
  expect(await page.evaluate(() => window.__sameDocument), name).toBe(true);
}

// Her adımdan sonra verilen denetimi çalıştırır: menüden gezinme, F5, çıkış ve yeniden giriş.
async function journey(page, check) {
  await navigate(page, 'Courses', 'Courses'); await check('Courses');
  await navigate(page, 'Grades', 'Grades'); await check('Grades');
  await navigate(page, 'My plan', /plan/i); await check('My plan');
  await page.reload(); await check('F5');
  await page.locator('.app-account summary').click();
  await page.locator('.app-logout').click();
  await expect(page.locator('a.app-login')).toBeVisible(); await check('çıkış');
  await login(page); await check('tekrar giriş');
  await navigate(page, 'Courses', 'Courses'); await check('girişten sonra gezinme');
}

test.beforeEach(async ({ page }) => {
  test.setTimeout(120_000); // yedi adımlı yolculuk; yavaş CI makinesinde 30 sn yetmez
  await login(page);
  expect(await page.evaluate(() => matchMedia('(pointer: fine)').matches && !matchMedia('(prefers-reduced-motion: reduce)').matches)).toBe(true);
});

test('the sparkle trail keeps drawing after navigation, reload, logout and login', async ({ page }) => {
  await drawing(page, 'ilk sayfa');
  let fresh = false;
  await journey(page, async label => {
    // Yeni belgede (F5, giriş) tuval ilk harekette oluşur; gelişmiş gezinmede fare oynamadan yerinde olmalı.
    fresh = label === 'F5' || label === 'tekrar giriş';
    if (!fresh) await expect(canvas(page), label).toHaveCount(1);
    await drawing(page, label);
    await expect(toggle(page), label).toHaveAttribute('aria-pressed', 'true');
  });
});

test('the off choice survives navigation, reload, logout and login, and the trail can be turned on again', async ({ page }) => {
  await openEffects(page);
  await toggle(page).click();
  await journey(page, async label => {
    await expect(toggle(page), label).toHaveAttribute('aria-pressed', 'false');
    expect(await moveAndCount(page), label).toBe(0);
  });
  await openEffects(page);
  await toggle(page).click();
  await expect(toggle(page)).toHaveAttribute('aria-pressed', 'true');
  await drawing(page, 'yeniden açıldı');
});

test('the background animation keeps running after navigation', async ({ page }) => {
  await journey(page, async label => {
    await expect.poll(async () => Object.keys(await backgroundTimes(page)).sort().join(), { message: label }).toBe('motion-glow,motion-wave');
    const before = await backgroundTimes(page);
    await expect.poll(async () => (await backgroundTimes(page))['motion-glow'], { message: label }).toBeGreaterThan(before['motion-glow']);
  });
});
