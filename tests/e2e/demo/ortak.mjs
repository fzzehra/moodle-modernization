// Senaryoların ortak parçaları: Blazor hazır olma beklemesi, giriş ve çıkış adımları.
import config from './demo.config.mjs';
import { click, expect, show, type } from './lib.mjs';

// Blazor giriş formu etkileşimli olmadan yazılan metin silinir; devrenin ilk çizimi beklenir.
export function blazorReady(page, timeout = config.navigationTimeout) {
  const ready = page.waitForEvent('websocket', { predicate: ws => ws.url().includes('/_blazor'), timeout })
    .then(ws => ws.waitForEvent('framesent', { predicate: e => Buffer.from(e.payload).includes(Buffer.from('OnRenderCompleted')), timeout }));
  // goto önce hata verirse bekleyen söz sahipsiz kalıp süreci kapatmasın.
  ready.catch(() => { });
  return ready;
}

const greetings = { ogretmen1: 'Hi, Ayşe!' };

export const girisAdimi = user => ({
  title: `Öğrenci girişi (${user})`,
  async old(page) {
    await page.goto('/login/index.php');
    await type(page.locator('#username'), user);
    await type(page.locator('#password'), user);
    await click(page.locator('#loginbtn'));
    await expect(page).toHaveURL(/\/my\//);
    await show(page.getByText(greetings[user] ?? 'Hi, Öğrenci!'));
  },
  async new(page) {
    const ready = blazorReady(page);
    await page.goto('/login');
    await ready;
    await type(page.getByLabel('Username', { exact: true }), user);
    await type(page.getByLabel('Password', { exact: true }), user);
    await click(page.getByRole('button', { name: 'Log in', exact: true }));
    await expect(page).toHaveURL(/:\d+\/$/);
    await show(page.getByRole('heading', { level: 1, name: new RegExp(user) }));
  },
});

export const cikisAdimi = {
  title: 'Çıkış',
  async old(page) {
    await click(page.locator('#user-menu-toggle'));
    await click(page.locator('#user-action-menu, .usermenu').getByRole('menuitem', { name: 'Log out' }));
    await expect(page.locator('#user-menu-toggle')).toHaveCount(0);
    await show(page.locator('#loginbtn'));
  },
  async new(page) {
    await click(page.locator('details.app-account > summary'));
    await click(page.getByRole('link', { name: 'Log out', exact: true }));
    await expect(page).toHaveURL(/\/login/);
    await show(page.getByRole('button', { name: 'Log in', exact: true }));
  },
};
