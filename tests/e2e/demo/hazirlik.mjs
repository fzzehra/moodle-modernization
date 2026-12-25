// Senaryo 2'nin geçici dersi: iki sistemde de her koşuda yeniden açılır, koşu bitince silinir.
// Eski Moodle: resmi CLI araçları (veritabanından yalnız okunur). Yeni sistem: kendi HTTP API'si.
import { request } from '@playwright/test';
import { spawn } from 'node:child_process';
import config from './demo.config.mjs';

export const demoCourse = {
  fullName: 'Demo Dersi',
  assignment: 'Demo Ödevi',
  intro: 'Demo için kısa bir metin yazın.',
  text: 'Demo teslim metni: değişkenler ve döngüler.',
  score: '90',
  feedback: 'Güzel çalışma; döngü örneğin açık.',
};

const web = process.env.DEMO_OLD_WEB ?? 'moodle-docker-webserver-1';
const db = process.env.DEMO_OLD_DB ?? 'moodle-docker-db-1';
// Yalnız bu betiğin açtığı dersler silinir: kısa ad bu kalıpta VE kimlik numarası "yanyana-<kısa ad>" olmalı.
const shortNamePattern = /^DEMO-\d{8}-\d{6}$/;
const idNumber = shortName => `yanyana-${shortName}`;
const owned = course => shortNamePattern.test(course.shortName) && course.idNumber === idNumber(course.shortName);
const log = text => console.log(`  ${text}`);

function docker(args, input) {
  return new Promise((resolve, reject) => {
    const child = spawn('docker', args, { timeout: config.warmupTimeout });
    let output = '';
    child.stdout.on('data', data => { output += data; });
    child.stderr.on('data', data => { output += data; });
    child.on('error', reject);
    child.on('close', code => code === 0 ? resolve(output)
      : reject(new Error(`docker ${args.join(' ')} başarısız (${code}):\n${output.slice(-1500)}`)));
    child.stdin.end(input ?? '');
  });
}
const php = (...args) => docker(['exec', '-u', 'www-data', '-w', '/var/www/html', web, 'php', ...args]);

const oldSide = {
  async list() {
    const output = await docker(['exec', db, 'psql', '-U', 'moodle', '-d', 'moodle', '-At', '-c',
      "select shortname from m_course where shortname like 'DEMO-%' and idnumber = 'yanyana-' || shortname"]);
    return output.split('\n').map(line => line.trim()).filter(line => shortNamePattern.test(line));
  },
  async remove() {
    for (const shortName of await this.list()) {
      await php('admin/cli/delete_course.php', `--shortname=${shortName}`, '--disablerecyclebin', '--non-interactive');
      log(`[eski] ${shortName} silindi`);
    }
  },
  async create(shortName, submitted) {
    const feature = `Feature: Yan yana demo dersi
  Scenario: Gecici ders
    Given the following "courses" exist:
      | fullname | shortname | idnumber | category | numsections |
      | ${demoCourse.fullName} | ${shortName} | ${idNumber(shortName)} | SENG | 1 |
    And the following "course enrolments" exist:
      | user | course | role |
      | ogretmen1 | ${shortName} | editingteacher |
      | ogrenci7 | ${shortName} | student |
    And the following "activities" exist:
      | activity | course | name | intro | idnumber | section | assignsubmission_onlinetext_enabled | assignsubmission_file_enabled | assignfeedback_comments_enabled | submissiondrafts | requiresubmissionstatement |
      | assign | ${shortName} | ${demoCourse.assignment} | ${demoCourse.intro} | ${shortName}-odev | 1 | 1 | 0 | 1 | 0 | 0 |
`;
    // Teslim üreticisi ödevin aynı betik koşusunda açılmış olmasını ister (assign sınıfı o sırada yüklenir).
    const submission = `    And the following "mod_assign > submissions" exist:
      | assign | user | onlinetext |
      | ${shortName}-odev | ogrenci7 | ${demoCourse.text} |
`;
    await runFeature(submitted ? feature + submission : feature);
  },
};

async function runFeature(feature) {
    const file = '/tmp/demo-yanyana.feature';
    await docker(['exec', '-i', '-u', 'www-data', web, 'sh', '-c', `cat > ${file}`], feature);
    const output = await php('public/admin/tool/generator/cli/runtestscenario.php', `--feature=${file}`, '--disable-composer');
    // Araç kurulum ve ayrıştırma hatalarında da 0 ile çıkar; başarı iletisi aranır.
    if (!output.includes('All steps executed successfully')) throw new Error(`Eski Moodle'da demo dersi açılamadı:\n${output.slice(-1500)}`);
}

// Oturumlu API istemcisi (varsayılan yönetici). Örnek veride parola kullanıcı adıyla aynıdır (ortam/README.md).
async function withApi(work, user = 'yonetici1') {
  const context = await request.newContext({ baseURL: config.systems.new.url, timeout: config.navigationTimeout });
  try {
    let headers = {};
    const send = async (method, path, data) => {
      const response = await context.fetch(path, { method, data, headers });
      if (!response.ok()) throw new Error(`${method} ${path}: HTTP ${response.status()} ${(await response.text()).slice(0, 300)}`);
      return response.status() === 204 ? null : response.json();
    };
    // Token oturuma bağlıdır; girişten sonra yenisi alınır.
    const token = async () => { headers = { 'X-CSRF-TOKEN': (await send('GET', '/api/v1/antiforgery')).token }; };
    await token();
    await send('POST', '/api/v1/auth/login', { username: user, password: user });
    await token();
    return await work(send);
  } finally {
    await context.dispose();
  }
}

const demoCourseOf = async (send, shortName) => {
  const course = (await send('GET', '/api/v1/courses')).find(c => c.shortName === shortName);
  if (!course) throw new Error(`Yeni sistemde ${shortName} bulunamadı.`);
  return course;
};

const newSide = {
  setVisible: (shortName, visible) => withApi(async send => {
    const course = await demoCourseOf(send, shortName);
    if (!owned(course)) throw new Error(`${shortName} bu betiğin dersi değil.`);
    await send('PATCH', `/api/v1/courses/${course.id}`, { visible });
  }),
  submit: shortName => withApi(async send => {
    const course = await demoCourseOf(send, shortName);
    const [assignment] = await send('GET', `/api/v1/courses/${course.id}/assignments`);
    await send('PUT', `/api/v1/assignments/${assignment.id}/my-submission`, { text: demoCourse.text, version: 0 });
  }, 'ogrenci7'),
  list: () => withApi(async send => (await send('GET', '/api/v1/courses')).filter(owned).map(course => course.shortName)),
  remove: () => withApi(async send => {
    const mine = async () => (await send('GET', '/api/v1/courses')).filter(owned);
    for (const course of await mine()) {
      await send('DELETE', `/api/v1/courses/${course.id}`);
      log(`[yeni] ${course.shortName} silindi`);
    }
    // Arka planda silme açıksa (202) ders listeden düşene kadar beklenir.
    const deadline = Date.now() + config.warmupTimeout;
    while ((await mine()).length) {
      if (Date.now() > deadline) throw new Error('Yeni sistemde demo dersi süresinde silinmedi.');
      await new Promise(resolve => setTimeout(resolve, 1000));
    }
  }),
  create: (shortName, submitted) => withApi(async send => {
    const sample = (await send('GET', '/api/v1/courses')).find(course => course.shortName === 'SENG101');
    if (!sample) throw new Error('Yeni sistemde SENG101 yok; örnek veri gerekli.');
    // Kullanıcı kimlikleri API'den bulunur: SENG101'in tek EditingTeacher kaydı ogretmen1, not defterindeki "Öğrenci 7" ogrenci7.
    const only = (items, what) => {
      if (items.length !== 1) throw new Error(`Yeni sistemde ${what} tek olarak bulunamadı (${items.length}).`);
      return items[0];
    };
    const teacher = only((await send('GET', `/api/v1/courses/${sample.id}/enrolments`))
      .filter(e => e.role === 'EditingTeacher'), 'ogretmen1').userId;
    const student = only((await send('GET', `/api/v1/courses/${sample.id}/gradebook?limit=100`))
      .learners.filter(l => l.displayName === 'Öğrenci 7'), 'ogrenci7').learnerId;
    const course = await send('POST', '/api/v1/courses',
      { categoryId: sample.categoryId, fullName: demoCourse.fullName, shortName, idNumber: idNumber(shortName) });
    const section = await send('POST', `/api/v1/courses/${course.id}/sections`, { name: 'Demo' });
    await send('POST', `/api/v1/courses/${course.id}/enrolments`, { userId: teacher, role: 'EditingTeacher' });
    await send('POST', `/api/v1/courses/${course.id}/enrolments`, { userId: student, role: 'Student' });
    await send('POST', `/api/v1/courses/${course.id}/assignments`, {
      sectionId: section.id, title: demoCourse.assignment, instructions: demoCourse.intro,
      requiresConfirmation: false, enabledSubmissionTypes: ['text'],
    });
  }).then(() => submitted && newSide.submit(shortName)),
};

// İki sistem ayrı ayrı temizlenir; birindeki hata diğerini atlatmaz.
export async function temizle() {
  const results = await Promise.allSettled([oldSide.remove(), newSide.remove()]);
  const errors = results.flatMap((r, i) => r.status === 'rejected' ? [`[${i ? 'yeni' : 'eski'}] ${r.reason.message}`] : []);
  if (errors.length) throw new Error(`Demo dersi temizlenemedi (DEMO- ile başlayan ders kalmış olabilir):\n${errors.join('\n')}`);
}

// teslim: senaryo 3 tek başına çalışırken ogrenci7'nin teslimi de hazırlıkta yapılır.
export async function dersAc({ teslim = false } = {}) {
  const now = new Date();
  const pad = n => String(n).padStart(2, '0');
  const shortName = `DEMO-${now.getFullYear()}${pad(now.getMonth() + 1)}${pad(now.getDate())}-${pad(now.getHours())}${pad(now.getMinutes())}${pad(now.getSeconds())}`;
  log(`Geçici ders açılıyor: ${shortName}`);
  await Promise.all([['eski', oldSide], ['yeni', newSide]].map(async ([key, side]) => {
    const since = Date.now();
    await side.create(shortName, teslim);
    log(`[${key}] ders${teslim ? ' ve teslim' : ''} hazır (${((Date.now() - since) / 1000).toFixed(1)} sn)`);
  }));
  return shortName;
}

// Yeni sistem öğrenciye tüm görünür dersleri listeler; senaryo 1 boyunca geçici ders gizlenir.
export async function yeniGorunurluk(shortName, visible) {
  await newSide.setVisible(shortName, visible);
  log(`[yeni] ${shortName} ${visible ? 'görünür' : 'gizli'}`);
}
