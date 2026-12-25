// Senaryo 3 (geçici demo dersinde ogretmen1 ve ogrenci7, dört pencere): öğrenci bekler → öğretmen teslimi açar →
// not ve geri bildirim → yeni sistemde zil yenilemeden artar; eski sistemde ne olduğu ölçülür → notlar → çıkış.
import { demoCourse } from './hazirlik.mjs';
import { click, expect, ready, show, type, typeEditor } from './lib.mjs';
import { cikisAdimi, girisAdimi } from './ortak.mjs';

const { fullName: course, assignment, text, score, feedback } = demoCourse;
const graded = `Your assignment was graded: ${assignment}`;
const observeMs = 10_000;
// Zil başlangıç değerleri ve eski sistemdeki ölçüm; R ile tekrar denemede yeniden alınmaz.
const state = {};

const bell = page => page.locator('#app-bell');
const newCount = async page => Number(/(\d+) unread/.exec(await bell(page).locator('summary').getAttribute('aria-label'))?.[1] ?? 0);
const oldBell = page => page.locator('#nav-notification-popover-container');
const oldCount = async page => Number((await oldBell(page).locator('[data-region="count-container"]').textContent()).trim() || 0);
async function openBell(page) {
  if (await bell(page).getAttribute('open') === null) await click(bell(page).locator('summary'));
}
const gradedLink = page => bell(page).getByRole('link', { name: new RegExp(graded) });

const student = girisAdimi('ogrenci7');
const teacher = girisAdimi('ogretmen1');

async function openCourse(page) {
  await click(page.getByRole('navigation', { name: 'Main menu' }).getByRole('link', { name: 'Courses', exact: true }));
  await click(page.getByRole('table').getByRole('link', { name: course, exact: true }));
  await expect(page.getByRole('heading', { level: 2, name: course })).toBeVisible();
}

export default [
  {
    title: 'Öğrenci girişi (ogrenci7): sayfa açık bekler',
    oldStudent: async page => {
      await student.old(page);
      await expect(oldBell(page)).toBeVisible();
      state.oldBase = await oldCount(page);
    },
    newStudent: async page => {
      // Zilin canlı bağlantısı (SignalR) kurulmadan not girilirse artış yenilemesiz görülemez.
      const hub = page.waitForEvent('websocket', { predicate: ws => ws.url().includes('/hubs/notifications'), timeout: 60_000 })
        .then(ws => ws.waitForEvent('framereceived'));
      hub.catch(() => { });
      await student.new(page);
      await hub;
      await openBell(page);
      await expect(bell(page).locator('li').first().or(bell(page).getByText('You have no notifications.'))).toBeVisible();
      await expect(gradedLink(page)).toHaveCount(0);
      state.newBase = await newCount(page);
      await click(bell(page).locator('summary'));
      // Sayfa sonradan tamamen yenilenirse bu işaret kaybolur.
      await page.evaluate(() => { window.__demoNoReload = true; });
    },
  },
  {
    title: 'Öğretmen girişi (ogretmen1)',
    oldTeacher: teacher.old,
    newTeacher: teacher.new,
  },
  {
    title: 'Öğretmen teslimi açar',
    async oldTeacher(page) {
      await click(page.locator('#region-main').getByRole('link', { name: course }).first());
      await click(page.locator('#region-main').getByRole('link', { name: assignment }).first());
      await click(page.locator('#region-main').getByRole('link', { name: 'Grade', exact: true }));
      await expect(page).toHaveURL(/action=grader/);
      // Not paneli sayfa açıldıktan sonra AJAX ile gelir.
      await ready(page);
      await show(page.getByText(text, { exact: true }));
    },
    async newTeacher(page) {
      await openCourse(page);
      await click(page.getByRole('link', { name: 'Assignments', exact: true }));
      await click(page.getByRole('link', { name: assignment, exact: true }));
      await click(page.getByRole('link', { name: 'Submissions', exact: true }));
      await click(page.getByRole('link', { name: /Open the submission/ }));
      await expect(page.locator('.asg-content')).toHaveText(text);
      await show(page.locator('.asg-content'));
    },
  },
  {
    title: `Not ${score} ve geri bildirim`,
    async oldTeacher(page) {
      await type(page.locator('#id_grade'), score);
      await typeEditor(page, '#id_assignfeedbackcomments_editor_ifr', feedback);
      await click(page.getByRole('button', { name: 'Save changes' }).first());
      await ready(page);
      await expect(page.getByText('The changes to the grade and feedback were saved')).toBeVisible();
    },
    async newTeacher(page) {
      // Yeni sistemde teslim sayfasından not ekranına bağlantı yoktur; not defterinden gidilir.
      await openCourse(page);
      await click(page.getByRole('link', { name: 'Gradebook', exact: true }));
      await click(page.getByRole('link', { name: /Öğrenci 7, Demo Ödevi/ }));
      await type(page.getByLabel(/^Grade \(/), score);
      await type(page.getByLabel('Feedback (optional)'), feedback);
      await click(page.getByRole('button', { name: 'Save', exact: true }));
      await expect(page.getByText(/^Grade saved/)).toBeVisible();
      await expect(page.getByTestId('current-score')).toHaveText(score);
      await show(page.getByTestId('current-score'));
    },
  },
  {
    title: 'Bildirim: öğrenci pencereleri',
    noReload: true,
    async newStudent(page) {
      await expect.poll(() => newCount(page), { message: 'yeni sistemde zil sayısı artmadı' }).toBeGreaterThan(state.newBase);
      expect(await page.evaluate(() => window.__demoNoReload)).toBe(true);
      await show(bell(page).locator('summary'));
      await openBell(page);
      await expect(gradedLink(page)).toHaveAttribute('data-unread', '');
      await show(gradedLink(page));
    },
    // Ölçüm: beklenen bir değer yoktur; ne görüldüyse pencerenin altına o yazılır.
    async oldStudent(page) {
      if (state.withoutReload === undefined) {
        await page.waitForTimeout(observeMs);
        state.withoutReload = await oldCount(page);
      }
      if (state.afterReload === undefined) {
        await page.reload();
        await expect(oldBell(page)).toBeVisible();
        state.afterReload = await oldCount(page);
      }
      const change = count => count === state.oldBase ? `değişmedi (${count})` : `${state.oldBase} → ${count}`;
      const note = `Ölçüm, not kaydından sonra — yenilemeden ${observeMs / 1000} sn: zil ${change(state.withoutReload)}; `
        + `sayfa yenilenince: ${change(state.afterReload)}.`
        + (state.afterReload <= state.oldBase ? ' Moodle bu bildirim için: cron çalışınca gider.' : '');
      console.log(`   [eski] ${note}`);
      await page.evaluate(value => window.__demoNote(value), note);
      await show(oldBell(page).locator('.popover-region-toggle'));
    },
  },
  {
    title: `Notlar: ${score}`,
    async newStudent(page) {
      await openBell(page);
      await click(gradedLink(page));
      await expect(page).toHaveURL(/\/my-grades$/);
      const row = page.getByRole('row', { name: new RegExp(assignment) });
      await expect(row.locator('.grd-score')).toHaveText(score);
      await show(row);
    },
    async oldStudent(page) {
      await click(page.locator('#user-menu-toggle'));
      await click(page.locator('#user-action-menu, .usermenu').getByRole('menuitem', { name: 'Grades', exact: true }));
      await click(page.locator('#region-main').getByRole('link', { name: course }));
      const row = page.getByRole('row', { name: new RegExp(assignment) });
      await expect(row.locator('td.column-grade')).toContainText(`${score}.00`);
      await show(row);
    },
  },
  {
    title: 'Çıkış',
    // Not ekranında kullanıcı menüsü yoktur; çıkıştan önce panoya dönülür.
    async oldTeacher(page) {
      await page.goto('/my/');
      await cikisAdimi.old(page);
    },
    oldStudent: cikisAdimi.old,
    newTeacher: cikisAdimi.new,
    newStudent: cikisAdimi.new,
  },
];
