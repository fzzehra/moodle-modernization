// YZ destekli (Claude Code): gezinmeden sonra odak başlığa gider; çerçeve fareyle gizli, klavyeyle görünür.
import { test, expect } from '@playwright/test';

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
}

async function expectHeading(page, name, outline) {
  const heading = page.getByRole('heading', { level: 1, name });
  await expect(heading).toBeFocused();
  await expect(heading).toHaveCSS('outline-style', outline);
}

test('the heading ring is hidden for the mouse and shown for the keyboard', async ({ page }) => {
  await login(page);
  await page.locator('.app-nav a', { hasText: 'Courses' }).click();
  await expectHeading(page, 'Courses', 'none');
  await page.locator('.app-nav a', { hasText: 'Grades' }).focus();
  await page.keyboard.press('Enter');
  await expectHeading(page, 'Grades', 'solid');
  await page.locator('.app-nav a', { hasText: 'My plan' }).click();
  await expectHeading(page, /plan/i, 'none');
});
