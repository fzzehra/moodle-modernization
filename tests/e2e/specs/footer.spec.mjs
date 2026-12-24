// YZ destekli (Claude Code): alt şerit şeffaftır; arka plan (mevsim süsleri dahil) sayfanın altına kadar sürer.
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

test('the footer strip is transparent with no border, and its text sits on a light glass pill', async ({ page }) => {
  await page.setViewportSize({ width: 1366, height: 900 });
  await login(page);
  const styles = await page.evaluate(() => {
    const footer = getComputedStyle(document.querySelector('.app-footer'));
    const text = getComputedStyle(document.querySelector('.app-footer-text'));
    return { bg: footer.backgroundColor, border: footer.borderTopWidth, pill: text.backgroundColor };
  });
  expect(styles.bg).toBe('rgba(0, 0, 0, 0)');
  expect(styles.border).toBe('0px');
  expect(styles.pill).not.toBe('rgba(0, 0, 0, 0)');
});
