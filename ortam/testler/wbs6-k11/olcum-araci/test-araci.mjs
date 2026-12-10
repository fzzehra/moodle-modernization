// Ölçüm aracının kendi testi. Moodle'a ya da yeni sisteme bağlanmaz: yerel bir deneme sayfasında yapay
// etkileşimlerle sayım ve süre kurallarını doğrular.
import assert from 'node:assert/strict';
import { mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { createServer } from 'node:http';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { chromium } from 'playwright';
import { Olcer, baglamiHazirla, siraKonumu, susPuani } from './olc.mjs';

const SAYFALAR = {
  '/': '<title>Deneme</title><a id="git" href="/iki?sesskey=abc123">İkinci sayfa</a><input id="ad" name="ad"><input id="parola" type="password" name="parola"><button id="dugme">Gönder</button><label id="etk" for="arama">Ara</label><input id="arama" name="arama">',
  '/iki': '<title>İki</title><p>İkinci</p>',
};
const sunucu = createServer((i, y) => { y.setHeader('content-type', 'text/html; charset=utf-8'); y.end(SAYFALAR[new URL(i.url, 'http://x').pathname] ?? ''); });
await new Promise((r) => sunucu.listen(0, '127.0.0.1', r));
const adres = `http://127.0.0.1:${sunucu.address().port}`;
const gecici = mkdtempSync(join(tmpdir(), 'k11-arac-'));
const bekle = (ms) => new Promise((r) => setTimeout(r, ms));
let gecti = 0;
const dene = async (ad, f) => { await f(); gecti += 1; console.log(`ok - ${ad}`); };

await dene('SUS formülü ve sıra konumu', () => {
  assert.equal(susPuani([4, 2, 5, 2, 4, 2, 5, 2, 4, 2]), 80); // sus-anketi.md örneği
  assert.equal(susPuani([5, 1, 5, 1, 5, 1, 5, 1, 5, 1]), 100);
  assert.equal(susPuani([1, 5, 1, 5, 1, 5, 1, 5, 1, 5]), 0);
  assert.equal(siraKonumu('A', 'eski'), 1); assert.equal(siraKonumu('A', 'yeni'), 2);
  assert.equal(siraKonumu('B', 'yeni'), 1); assert.equal(siraKonumu('B', 'eski'), 2);
});

const tarayici = await chromium.launch();
try {
  await dene('tıklama, klavyeyle alan, geri gezinme, F8/F9 ve gizlilik', async () => {
    const kayitYolu = join(gecici, 'oturum1');
    const o = new Olcer({ katilimci: 'Test-01', grup: 'B', sistem: 'yeni', url: adres, kayitYolu, arac: {} });
    const b = await tarayici.newContext(); await baglamiHazirla(b, o);
    const s = await b.newPage(); await s.goto(adres); await bekle(200);

    await s.click('#dugme'); await bekle(100);           // görev dışı: sayılmaz
    assert.equal(o.aktif, null);
    await s.keyboard.press('F8'); await bekle(150);       // kolaylaştırıcı başlatır
    assert.equal(o.aktif?.gorev, 'T1');
    await s.click('#ad'); await s.keyboard.type('ogretmen1');                  // 1 işaretçi, alan ek sayılmaz
    await s.keyboard.press('Tab'); await s.keyboard.type('gizli-deger-123');   // klavyeyle alan: 1
    await s.keyboard.press('Enter');                                          // sayılmaz
    await s.click('#git'); await s.waitForURL('**/iki**');                    // 1 işaretçi
    await bekle(150);
    await s.goBack(); await bekle(300);                                       // geri: 1
    await s.keyboard.press('F9'); await bekle(150);
    const g = o.oturum.gorevler[0];
    assert.deepEqual(g.tiklamaDokumu, { isaretci: 2, klavyeAlan: 1, geriIleri: 1 });
    assert.equal(g.tiklama, 4);
    assert.equal(g.tamamlandi, true); assert.equal(g.bitisNedeni, 'kolaylastirici-evet');
    assert.ok(g.saniye > 0 && g.saniye < 120);
    const ham = readFileSync(kayitYolu + '.jsonl', 'utf8') + readFileSync(kayitYolu + '.json', 'utf8');
    assert.ok(!ham.includes('gizli-deger-123') && !ham.includes('ogretmen1'), 'yazılan değer kayda geçmemeli');
    assert.ok(!ham.includes('abc123') && ham.includes('sesskey=***'), 'sesskey maskelenmeli');
    await b.close();
  });

  await dene('süre sınırı dolunca tamamlanamadı', async () => {
    const o = new Olcer({ katilimci: 'Test-02', grup: 'A', sistem: 'eski', url: adres, sureSiniriSn: 1, kayitYolu: join(gecici, 'oturum2'), arac: {} });
    const b = await tarayici.newContext(); await baglamiHazirla(b, o);
    const s = await b.newPage(); await s.goto(adres); await bekle(200);
    o.gorevBaslat('terminal'); await s.click('#dugme'); await bekle(1300);
    const g = o.oturum.gorevler[0];
    assert.equal(g.tamamlandi, false); assert.equal(g.bitisNedeni, 'sure-doldu');
    assert.equal(g.saniye, 1); assert.equal(g.tiklama, 1);
    await s.keyboard.press('F9'); await bekle(150);   // süre dolduktan sonra F9 yeni görevi bitirmez
    assert.equal(o.oturum.gorevler.length, 1);
    await b.close();
  });

  await dene('fare yan düğmesi ve etiket tıklaması çift sayılmaz, F10 tamamlanamadı', async () => {
    const o = new Olcer({ katilimci: 'Test-03', grup: 'B', sistem: 'yeni', url: adres, kayitYolu: join(gecici, 'oturum3'), arac: {} });
    const b = await tarayici.newContext(); await baglamiHazirla(b, o);
    const s = await b.newPage(); await s.goto(adres); await bekle(200);
    o.gorevBaslat('terminal');
    await s.evaluate(() => document.body.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, button: 3 })));
    await s.mouse.click(5, 5); await bekle(100);
    await s.click('#etk'); await s.keyboard.type('ders'); await bekle(100);   // etiket tıklaması: 1, alan ek sayılmaz
    await s.keyboard.press('F10'); await bekle(150);
    const g = o.oturum.gorevler[0];
    assert.deepEqual(g.tiklamaDokumu, { isaretci: 2, klavyeAlan: 0, geriIleri: 0 });
    assert.equal(g.tiklama, 2); assert.equal(g.tamamlandi, false); assert.equal(g.bitisNedeni, 'kolaylastirici-hayir');
    await b.close();
  });
} finally {
  await tarayici.close(); sunucu.close(); rmSync(gecici, { recursive: true, force: true });
}
console.log(`\n${gecti}/4 test geçti`);
