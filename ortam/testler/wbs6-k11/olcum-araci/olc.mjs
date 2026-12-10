// K11 insan katılımcı ölçüm aracı (protokol: ../protokol.md).
//
// Araç görev YAPMAZ. Yalnızca katılımcının kullanacağı temiz bir Chromium penceresi açar, sistemin başlangıç
// adresini yükler ve katılımcının gerçek etkileşimlerini kaydeder:
//   - süre: kolaylaştırıcı görev metnini okuyup F8'e (veya terminalde Enter'a) bastığı andan, katılımcı "bitirdim"
//     dediğinde F9 (tamamlandı) / F10 (tamamlanamadı) basılana ya da 120 sn dolana kadar;
//   - tıklama: fare tıklaması/dokunma (pointerdown), klavyeyle girilip yazılan metin alanı (alan başına 1) ve
//     tarayıcının geri/ileri gezinmesi. Klavyeyle yazılan karakterler sayılmaz.
// Yazılan metin ve parola değerleri hiçbir zaman kaydedilmez.
import { chromium } from 'playwright';
import { createHash } from 'node:crypto';
import { appendFileSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { homedir, platform, release } from 'node:os';
import { join, resolve } from 'node:path';
import { performance } from 'node:perf_hooks';
import { createInterface } from 'node:readline';
import { fileURLToPath } from 'node:url';

export const SURUM = '1.0.0';
export const GOREVLER = [
  { gorev: 'T1', metin: "Sisteme `ogretmen1` kullanıcı adı ve `ogretmen1` parolasıyla giriş yapın.", olcut: 'Oturum açılır, pano/ana sayfa görüntülenir.' },
  { gorev: 'T2', metin: 'Programlamaya Giriş (SENG101) dersini bulup açın.', olcut: 'SENG101 ders sayfası görüntülenir.' },
  { gorev: 'T3', metin: "Bu derste 'Ödev 1' isimli ödevi bulup açın.", olcut: 'Ödev detay/görünüm sayfası açılır.' },
  { gorev: 'T4', metin: 'Bu dersin not defterini (notların listelendiği sayfayı) açın.', olcut: 'Not defteri / notlar tablosu görüntülenir.' },
  { gorev: 'T5', metin: 'Sistemden güvenli bir şekilde çıkış yapın.', olcut: 'Oturum kapanır, giriş sayfasına dönülür.' },
];
export const YONTEM = {
  degerlendirme: 'İnsan',
  aciklama: 'Görevleri katılımcı tarayıcıda kendisi yaptı; araç yalnızca süre ve tıklamaları kaydetti (protokol.md).',
  sureKurali: 'Görev metni okunduktan sonra F8/Enter ile başlar; F9 (tamamlandı) veya F10 (tamamlanamadı) ile ya da 120 sn dolunca biter. 120 sn dolan görev tamamlanamadı sayılır.',
  tiklamaKurali: 'pointerdown (fare/dokunma; fare yan düğmeleri hariç) + klavyeyle girilip yazılan metin alanı başına 1 + tarayıcı geri/ileri gezinmesi başına 1. Karakter girişi ve Enter sayılmaz.',
  gizlilik: 'Metin alanı ve parola değerleri kaydedilmez; adreslerde sesskey maskelenir.',
};
const KONTROL_TUSLARI = new Set(['F8', 'F9', 'F10']);
const YAN_DUGMELER = new Set([3, 4]); // fare geri/ileri düğmeleri: gezinme ayrıca sayılır

// Her sayfa ve çerçevede çalışan dinleyiciler. Yalnızca olay türü, zaman ve hedefin kısa tanımı gönderilir.
export const ENSTRUMAN = String.raw`(() => {
  if (window.__k11Kuruldu) return; window.__k11Kuruldu = true;
  const ust = window === window.top;
  const maskele = (s) => s.replace(/sesskey=[^&#]*/g, 'sesskey=***');
  const yol = () => maskele(location.pathname + location.search);
  const rapor = (p) => { try { if (window.__k11) window.__k11(Object.assign({ yol: yol(), ust, sayfaZamani: Date.now() }, p)); } catch (e) {} };
  const SEC = 'a,button,[role=button],[role=link],[role=menuitem],[role=tab],[role=option],input,select,textarea,label,summary';
  const hedef = (el) => {
    if (!el || !el.closest) return { etiket: '?' };
    const h = el.closest(SEC) || el;
    const d = { etiket: h.tagName.toLowerCase() };
    if (h.id) d.id = h.id.slice(0, 60);
    const rol = h.getAttribute('role'); if (rol) d.rol = rol;
    if (h.tagName === 'INPUT' || h.tagName === 'TEXTAREA' || h.tagName === 'SELECT') {
      d.tip = h.type || h.tagName.toLowerCase(); if (h.name) d.ad = h.name.slice(0, 40);
    } else {
      const m = (h.getAttribute('aria-label') || h.innerText || '').replace(/\s+/g, ' ').trim().slice(0, 60);
      if (m) d.metin = m;
    }
    if (h.href) { try { const u = new URL(h.href, location.href); d.href = maskele(u.pathname + u.search); } catch (e) {} }
    return d;
  };
  const yazilabilir = (el) => el && (el.isContentEditable || el.tagName === 'TEXTAREA' ||
    (el.tagName === 'INPUT' && !['button','submit','reset','checkbox','radio','image','file','range','color','hidden'].includes((el.type || 'text').toLowerCase())));
  let sonIsaretci = 0; let sonHedef = null;
  addEventListener('pointerdown', (e) => {
    sonIsaretci = Date.now(); sonHedef = e.target;
    rapor({ tur: 'isaretci', dugme: e.button, aygit: e.pointerType, hedef: hedef(e.target) });
  }, true);
  // Alan, yalnızca son tıklama o alanın kendisine (ya da içine/etiketine) yapıldıysa tıklamayla girilmiş sayılır.
  const tiklamaylaOdak = (el) => {
    if (!sonHedef || Date.now() - sonIsaretci > 1000) return false;
    const etiket = sonHedef.closest ? sonHedef.closest('label') : null;
    return sonHedef === el || el.contains(sonHedef) || (etiket && etiket.control === el);
  };
  const odak = new WeakMap();
  addEventListener('focusin', (e) => {
    if (yazilabilir(e.target)) odak.set(e.target, { isaretciyle: tiklamaylaOdak(e.target), yazildi: false });
  }, true);
  addEventListener('input', (e) => {
    const o = odak.get(e.target);
    if (o && !o.yazildi) { o.yazildi = true; if (!o.isaretciyle) rapor({ tur: 'klavye-alan', hedef: hedef(e.target) }); }
  }, true);
  addEventListener('keydown', (e) => {
    if (['F8','F9','F10'].includes(e.key)) { e.preventDefault(); e.stopPropagation(); rapor({ tur: 'kontrol', tus: e.key }); return; }
    if (e.key === 'Enter') rapor({ tur: 'enter', hedef: hedef(e.target) });
  }, true);
  if (ust) addEventListener('pageshow', (e) => {
    const g = performance.getEntriesByType('navigation')[0];
    rapor({ tur: 'sayfa', gezinme: e.persisted ? 'back_forward' : (g ? g.type : 'navigate'), baslik: document.title.slice(0, 80) });
  });
})();`;

const sha256 = (s) => createHash('sha256').update(s).digest('hex');
export const susPuani = (c) => 2.5 * c.reduce((t, x, i) => t + (i % 2 === 0 ? x - 1 : 5 - x), 0);
export const siraKonumu = (grup, sistem) => ((grup === 'A') === (sistem === 'eski') ? 1 : 2);

// Görev durumunu ve sayımı tutar; tarayıcıdan ve kolaylaştırıcıdan gelen olayları işler.
export class Olcer {
  constructor({ katilimci, grup, sistem, url, sureSiniriSn = 120, kayitYolu, arac }) {
    this.oturum = {
      arac, katilimci, grup, sistem, siraKonumu: siraKonumu(grup, sistem), url, sureSiniriSn,
      baslangicUtc: new Date().toISOString(), bitisUtc: null, durum: 'devam', yontem: YONTEM, gorevler: [], sus: null,
    };
    this.kayitYolu = kayitYolu; this.sira = 0; this.aktif = null; this.sonEtkilesim = 0; this.sonYol = null;
    this.dinleyici = () => {};
  }
  get siradaki() { return GOREVLER[this.sira] || null; }
  olayYaz(o) { if (this.kayitYolu) appendFileSync(this.kayitYolu + '.jsonl', JSON.stringify(o) + '\n'); }
  kaydet() { if (this.kayitYolu) writeFileSync(this.kayitYolu + '.json', JSON.stringify(this.oturum, null, 2) + '\n'); }

  gorevBaslat(kaynak) {
    if (this.aktif || !this.siradaki) return false;
    const g = this.siradaki;
    this.aktif = {
      gorev: g.gorev, baslangicUtc: new Date().toISOString(), bitisUtc: null, saniye: null,
      tamamlandi: null, bitisNedeni: null, tiklama: 0, tiklamaDokumu: { isaretci: 0, klavyeAlan: 0, geriIleri: 0 },
      uyarilar: [], baslangicYolu: this.sonYol, bitisYolu: null, olaylar: [], not: '', _t0: performance.now(), baslatan: kaynak,
    };
    this.zamanlayici = setTimeout(() => this.gorevBitir(false, 'sure-doldu'), this.oturum.sureSiniriSn * 1000);
    this.olayYaz({ zamanUtc: this.aktif.baslangicUtc, tur: 'gorev-basladi', gorev: g.gorev, kaynak });
    this.dinleyici('basladi', this.aktif);
    return true;
  }

  gorevBitir(tamamlandi, neden) {
    const a = this.aktif; if (!a) return null;
    clearTimeout(this.zamanlayici);
    const gecen = (performance.now() - a._t0) / 1000;
    a.saniye = Math.round(Math.min(gecen, this.oturum.sureSiniriSn) * 1000) / 1000;
    a.tamamlandi = neden === 'sure-doldu' ? false : tamamlandi;
    a.bitisNedeni = neden; a.bitisUtc = new Date().toISOString(); a.bitisYolu = this.sonYol;
    delete a._t0;
    this.oturum.gorevler.push(a); this.aktif = null; this.sira += 1;
    this.olayYaz({ zamanUtc: a.bitisUtc, tur: 'gorev-bitti', gorev: a.gorev, tamamlandi: a.tamamlandi, neden, saniye: a.saniye, tiklama: a.tiklama });
    this.kaydet();
    this.dinleyici('bitti', a);
    return a;
  }

  notEkle(metin) { const g = this.oturum.gorevler.at(-1); if (g) { g.not = metin.trim(); this.kaydet(); } }

  susKaydet(cevaplar) {
    this.oturum.sus = cevaplar ? { cevaplar, puan: susPuani(cevaplar) } : null; this.kaydet();
  }

  bitir(durum) { clearTimeout(this.zamanlayici); this.oturum.durum = durum; this.oturum.bitisUtc = new Date().toISOString(); this.kaydet(); }

  // Tarayıcıdan gelen olay.
  tarayiciOlayi(p, sayfaNo) {
    const simdi = new Date().toISOString();
    const kayit = { zamanUtc: simdi, sayfa: sayfaNo, gorev: this.aktif?.gorev ?? null, ...p };
    delete kayit.sayfaZamani;
    if (p.ust && p.yol) this.sonYol = p.yol;
    if (p.tur === 'kontrol') {
      this.olayYaz(kayit);
      if (p.tus === 'F8') this.gorevBaslat('F8');
      else if (p.tus === 'F9') this.gorevBitir(true, 'kolaylastirici-evet');
      else if (p.tus === 'F10') this.gorevBitir(false, 'kolaylastirici-hayir');
      return;
    }
    let sayildi = false;
    const a = this.aktif;
    if (p.tur === 'isaretci') {
      this.sonEtkilesim = Date.now();
      if (a && !YAN_DUGMELER.has(p.dugme)) { a.tiklamaDokumu.isaretci += 1; sayildi = true; }
    } else if (p.tur === 'klavye-alan') {
      this.sonEtkilesim = Date.now();
      if (a) { a.tiklamaDokumu.klavyeAlan += 1; sayildi = true; }
    } else if (p.tur === 'enter') {
      this.sonEtkilesim = Date.now();
    } else if (p.tur === 'sayfa') {
      if (p.gezinme === 'back_forward') {
        if (a) { a.tiklamaDokumu.geriIleri += 1; sayildi = true; }
      } else if (a && (p.gezinme === 'reload' || Date.now() - this.sonEtkilesim > 3000)) {
        a.uyarilar.push(`${p.gezinme === 'reload' ? 'Sayfa yenilendi' : 'Etkileşimsiz gezinme (adres çubuğu olabilir)'}: ${p.yol}`);
      }
    }
    kayit.sayildi = sayildi;
    if (a) { a.tiklama = a.tiklamaDokumu.isaretci + a.tiklamaDokumu.klavyeAlan + a.tiklamaDokumu.geriIleri; a.olaylar.push(kayit); }
    this.olayYaz(kayit);
    this.dinleyici('olay', kayit);
  }
}

// Tarayıcı bağlamını hazırlar: her sayfa ve çerçeveye dinleyicileri ekler, olayları ölçere iletir.
export async function baglamiHazirla(baglam, olcer) {
  const sayfaNo = new WeakMap(); let sayac = 0;
  await baglam.exposeBinding('__k11', (kaynak, p) => {
    if (!sayfaNo.has(kaynak.page)) sayfaNo.set(kaynak.page, ++sayac);
    olcer.tarayiciOlayi(p, sayfaNo.get(kaynak.page));
  });
  await baglam.addInitScript(ENSTRUMAN);
}

function argumanlar(argv) {
  const a = {};
  for (let i = 0; i < argv.length; i++) if (argv[i].startsWith('--')) a[argv[i].slice(2)] = argv[i + 1]?.startsWith('--') || argv[i + 1] === undefined ? true : argv[++i];
  return a;
}

async function ana() {
  const a = argumanlar(process.argv.slice(2));
  const hata = [];
  if (!/^[A-Za-z0-9._-]{1,40}$/.test(a.katilimci || '')) hata.push('--katilimci (ör. Sinem-01)');
  if (!['A', 'B'].includes(a.grup)) hata.push('--grup A|B');
  if (!['eski', 'yeni'].includes(a.sistem)) hata.push('--sistem eski|yeni');
  if (!/^https?:\/\/(localhost|127\.0\.0\.1)(:\d+)?\/?/.test(a.url || '')) hata.push('--url http://localhost:PORT');
  if (hata.length) {
    console.error('Kullanım: node olc.mjs --katilimci Sinem-01 --grup B --sistem yeni --url http://localhost:8080 [--cikti KLASÖR]\nEksik/geçersiz: ' + hata.join(', '));
    process.exit(2);
  }
  const cikti = resolve(a.cikti || join(homedir(), 'moodle-lab-k11', 'oturumlar'));
  mkdirSync(cikti, { recursive: true });
  const damga = new Date().toISOString().replace(/[:.]/g, '-');
  const kayitYolu = join(cikti, `${a.katilimci}_${a.sistem}_${damga}`);
  const betik = readFileSync(fileURLToPath(import.meta.url), 'utf8');

  const tarayici = await chromium.launch({ headless: false, args: ['--start-maximized'] });
  const arac = {
    ad: 'wbs6-k11-olcum-araci', surum: SURUM, betikSha256: sha256(betik),
    playwright: JSON.parse(readFileSync(new URL('./node_modules/playwright/package.json', import.meta.url), 'utf8')).version,
    tarayici: `Chromium ${tarayici.version()}`, isletimSistemi: `${platform()} ${release()}`,
  };
  const olcer = new Olcer({ katilimci: a.katilimci, grup: a.grup, sistem: a.sistem, url: a.url, kayitYolu, arac });
  const baglam = await tarayici.newContext({ viewport: null, locale: 'tr-TR' });
  await baglamiHazirla(baglam, olcer);
  const sayfa = await baglam.newPage();
  await sayfa.goto(a.url); // yalnızca başlangıç sayfası; giriş dahil her adımı katılımcı yapar
  olcer.kaydet();

  const rl = createInterface({ input: process.stdin, output: process.stdout });
  let durum = 'hazir'; let susCevap = null;
  const yaz = (s) => console.log(s);
  const goreviGoster = () => {
    const g = olcer.siradaki;
    yaz(`\n── ${g.gorev} ── Katılımcıya okuyun:\n   "${g.metin}"\n   Başarı ölçütü (yalnızca sizin için): ${g.olcut}\n   Okuduktan sonra tarayıcıda F8'e ya da burada Enter'a basın.`);
  };
  const susSor = () => { durum = 'sus'; yaz('\nSUS formundaki 10 yanıtı sırayla girin (1–5, boşlukla). Form doldurulmadıysa boş bırakıp Enter (puan uydurulmaz):'); };
  const sonraki = () => { if (olcer.siradaki) { durum = 'hazir'; goreviGoster(); } else susSor(); };
  const kapat = async (d) => { olcer.bitir(d); rl.close(); await tarayici.close().catch(() => {}); yaz(`\nKayıt: ${kayitYolu}.json\nOlay günlüğü: ${kayitYolu}.jsonl`); process.exit(0); };

  olcer.dinleyici = (tur, v) => {
    if (tur === 'basladi') { durum = 'gorevde'; yaz(`▶ ${v.gorev} başladı (${olcer.oturum.sureSiniriSn} sn sınır). Bitince: F9/e = tamamlandı, F10/h = tamamlanamadı.`); }
    else if (tur === 'bitti') {
      durum = 'not';
      yaz(`■ ${v.gorev}: ${v.tamamlandi ? 'tamamlandı' : 'tamamlanamadı'} · ${v.saniye.toFixed(3)} sn · ${v.tiklama} tıklama (işaretçi ${v.tiklamaDokumu.isaretci}, klavyeyle alan ${v.tiklamaDokumu.klavyeAlan}, geri/ileri ${v.tiklamaDokumu.geriIleri})` +
        (v.bitisNedeni === 'sure-doldu' ? ' · 2 dakika doldu' : '') + (v.uyarilar.length ? `\n  Uyarı: ${v.uyarilar.join(' | ')}` : '') + `\n  Son sayfa: ${v.bitisYolu}`);
      yaz('Not (isteğe bağlı; tereddüt, yanlış tıklama, şikâyet). Yoksa Enter:');
    } else if (tur === 'olay' && v.sayildi) process.stdout.write(`  · tıklama ${olcer.aktif?.tiklama ?? ''}\r`);
  };

  yaz(`K11 ölçüm aracı ${SURUM} · ${a.katilimci} · grup ${a.grup} · sistem ${a.sistem} (${olcer.oturum.siraKonumu}. sistem) · ${a.url}`);
  yaz('Tarayıcıyı katılımcı kullanır; araç hiçbir görevi yapmaz. Çıkmak için "q".');
  goreviGoster();

  rl.on('line', (satir) => {
    const s = satir.trim();
    if (s === 'q' && durum !== 'not') { kapat('yarida-kesildi'); return; }
    if (durum === 'hazir' && s === '') olcer.gorevBaslat('terminal');
    else if (durum === 'gorevde' && s === 'e') olcer.gorevBitir(true, 'kolaylastirici-evet');
    else if (durum === 'gorevde' && s === 'h') olcer.gorevBitir(false, 'kolaylastirici-hayir');
    else if (durum === 'not') { olcer.notEkle(s); sonraki(); }
    else if (durum === 'sus') {
      if (s === '') { olcer.susKaydet(null); yaz('SUS girilmedi.'); kapat('tamamlandi'); return; }
      const c = s.split(/[\s,;]+/).map(Number);
      if (c.length !== 10 || c.some((x) => !Number.isInteger(x) || x < 1 || x > 5)) { yaz('10 adet 1–5 arası tam sayı gerekli; tekrar girin:'); return; }
      susCevap = c; durum = 'sus-onay'; yaz(`SUS puanı ${susPuani(c)}. Yanıtlar: ${c.join(' ')}. Doğruysa "e", yeniden girmek için "h":`);
    } else if (durum === 'sus-onay') {
      if (s === 'e') { olcer.susKaydet(susCevap); kapat('tamamlandi'); } else susSor();
    }
  });
  tarayici.on('disconnected', () => { if (olcer.oturum.durum === 'devam') { olcer.bitir('tarayici-kapandi'); yaz('\nTarayıcı kapandı; kayıt saklandı.'); process.exit(0); } });
  process.on('SIGINT', () => kapat('yarida-kesildi'));
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) ana();
