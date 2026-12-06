"""T-ASG-03 / ASG-FR-03 (K): yetkili değerlendirici teslim listesinde teslim eden ve etmeyen öğrencileri ayırt eder.

Moodle'da yalnızca GET yapılır: `ogretmen1`, `/mod/assign/view.php?id=1` (SENG101 Ödev 1) değerlendirme
tablosunu açar; her öğrenci satırının durumu ("Submitted for grading" / "No submission") sayfa metninden
okunur. Yeni sistemde aynı ayrım `GET /assignments/{id}/submissions` sayfalarıyla okunur; her satırın
durumu `submitted` / `notSubmitted`'dır. Kimlikler adla eşleştirilmez (iki sistemin kullanıcı kimlikleri
farklıdır); karar yalnızca sayıların örtüşmesine bakar — tam da ASG-FR-03'ün ölçtüğü şey: liste doğru
sayıda teslim eden ve etmeyen öğrenciyi ayırt ediyor mu. Okuma senaryosudur; veri değiştirilmez.
"""
from __future__ import annotations

import datetime
import re

from karsilastirma import AYNI, BEKLIYOR, FARK, Baglam, Bekliyor, Gozlem, Senaryo, moodle_sql

KIMLIK = 'T-ASG-03'
MOODLE_DERS_ID = 2  # SENG101; T-AUTH-02/T-GRD-03 ile aynı.
MOODLE_ODEV_CMID = 1  # "SENG101 Ödev 1"; T-ASG-02 ile aynı, m_course_modules sorgusuyla doğrulandı.
KISA_AD = 'SENG101'
ODEV_ADI = 'SENG101 Ödev 1'
# Her tablo satırı mod_assign_grading-<kimlik>_r<satır>_c<sütun> kalıbıyla işaretlenir (Moodle 5.3.1
# gradingtable şablonu); bu, adı ve durumu YALNIZCA o satırın içinde arayarak bir öğrencinin durumunun
# bir sonraki öğrenciye sızmasını (önceki sürümdeki 1500 karakterlik pencere hatası) önler.
_SATIR = re.compile(r'<tr[^>]*id="mod_assign_grading-[\w-]*_r\d+[^"]*"[^>]*>(.*?)</tr>', re.S)
_OGRENCI_ADI = re.compile(r'Öğrenci (\d+)')
_MOODLE_DURUM = re.compile(r'Submitted for grading|No submission')


def moodle_durumlari(govde: str) -> dict[int, str]:
    """Her tablo satırındaki öğrenci numarası → durum metni (tanınmayan durumlar da `satır metni (ilk 40
    karakter)` olarak kaydedilir, sessizce atılmaz)."""
    sonuc: dict[int, str] = {}
    for satir in _SATIR.finditer(govde):
        icerik = satir.group(1)
        ad = _OGRENCI_ADI.search(icerik)
        if not ad:
            continue
        durum = _MOODLE_DURUM.search(icerik)
        sonuc[int(ad.group(1))] = durum.group(0) if durum else f'bilinmeyen: {icerik[:40]!r}'
    return sonuc


def _aktif_ogrenci_sayisi_moodle(ders_id: int) -> int:
    """Course-context'te askıya alınmamış, etkin 'student' rol atamalı kayıt sayısı (yeni sistemdeki
    `_aktif_ogrenci_sayisi`'nin Moodle karşılığı; aynı bağımsız doğrulama ilkesi)."""
    satir = moodle_sql(f'''
        SELECT count(*) FROM m_user_enrolments ue
        JOIN m_enrol e ON e.id = ue.enrolid
        JOIN m_context ctx ON ctx.instanceid = e.courseid AND ctx.contextlevel = 50
        JOIN m_role_assignments ra ON ra.userid = ue.userid AND ra.contextid = ctx.id
        JOIN m_role r ON r.id = ra.roleid AND r.shortname = 'student'
        WHERE e.courseid = {ders_id} AND ue.status = 0 AND e.status = 0
    ''')[0]
    return int(satir)


def eski(baglam: Baglam) -> list[Gozlem]:
    ogretmen = baglam.moodle('ogretmen1')
    yol = f'/mod/assign/view.php?id={MOODLE_ODEV_CMID}&action=grading'
    yanit = ogretmen.get(yol, takip=True)
    if ODEV_ADI not in yanit.govde:
        raise Bekliyor(f'Moodle ödev {MOODLE_ODEV_CMID} {ODEV_ADI} olarak doğrulanamadı (HTTP {yanit.kod})')
    durumlar = moodle_durumlari(yanit.govde)
    if not durumlar:
        raise Bekliyor('Moodle değerlendirme tablosunda öğrenci satırı bulunamadı')
    beklenen_sayi = _aktif_ogrenci_sayisi_moodle(MOODLE_DERS_ID)
    teslim = sum(1 for d in durumlar.values() if d == 'Submitted for grading')
    teslimsiz = sum(1 for d in durumlar.values() if d == 'No submission')
    diger = len(durumlar) - teslim - teslimsiz
    return [Gozlem(
        KIMLIK, 'moodle', 'okuma', 'ogretmen1', f'GET {yol}', http=yanit.kod, son_http=yanit.kod, son_url=yol,
        mesaj=f'{len(durumlar)} öğrenci satırı ({beklenen_sayi} aktif öğrenci kaydı): {teslim} teslim etti, '
              f'{teslimsiz} teslim etmedi, {diger} diğer',
        sonra={'toplam': len(durumlar), 'beklenen_toplam': beklenen_sayi, 'teslim': teslim,
               'teslimsiz': teslimsiz, 'diğer_durum': diger},
        korunan_içerik_döndü=True)]


def _ders_ve_odev(ogretmen) -> tuple[int, int]:
    dersler = ogretmen.istek('GET', '/api/v1/courses').json()
    if isinstance(dersler, dict):
        dersler = dersler.get('items') or dersler.get('data') or []
    ders_id = next((d['id'] for d in dersler or [] if isinstance(d, dict) and d.get('shortName') == KISA_AD), None)
    if ders_id is None:
        raise Bekliyor(f'Yeni sistemde {KISA_AD} bulunamadı; örnek veri yüklü mü?')
    odevler = ogretmen.istek('GET', f'/api/v1/courses/{ders_id}/assignments').json()
    odev_id = next((o['id'] for o in odevler or [] if isinstance(o, dict) and o.get('title') == ODEV_ADI), None)
    if odev_id is None:
        raise Bekliyor(f'Yeni sistemde {ODEV_ADI} bulunamadı; ASG_SEED_SAMPLE=true ile mi başlatıldı?')
    return ders_id, odev_id


def _tarih(deger: str | None) -> datetime.datetime | None:
    return datetime.datetime.fromisoformat(deger.replace('Z', '+00:00')) if deger else None


def _aktif_ogrenci_sayisi(ogretmen, ders_id: int) -> int:
    """Yalnızca askıya alınmamış VE kayıt tarih aralığı içindeki Student kayıtları (bkz. T-GRD-03
    `etkin_kayitlar`'daki aynı ilke: askıya alınmamış olmak tek başına "etkin" için yetmez)."""
    kayitlar = ogretmen.istek('GET', f'/api/v1/courses/{ders_id}/enrolments').json()
    if not isinstance(kayitlar, list):
        raise Bekliyor('Yeni sistem kayıt listesi okunamadı')
    simdi = datetime.datetime.now(datetime.timezone.utc)
    sayi = 0
    for k in kayitlar:
        if k.get('role') != 'Student' or k.get('suspended'):
            continue
        bas, bit = _tarih(k.get('startsAt')), _tarih(k.get('endsAt'))
        if (bas is None or bas <= simdi) and (bit is None or simdi < bit):
            sayi += 1
    return sayi


def yeni(baglam: Baglam) -> list[Gozlem]:
    ogretmen = baglam.yeni('ogretmen1')
    ders_id, odev_id = _ders_ve_odev(ogretmen)
    yol = f'/api/v1/assignments/{odev_id}/submissions'
    satirlar, imlec, sayfa = [], None, 0
    while True:
        yanit = ogretmen.istek('GET', f'{yol}?limit=4' + (f'&cursor={imlec}' if imlec else ''))
        icerik = yanit.json()
        if yanit.kod != 200 or not isinstance(icerik, dict):
            raise Bekliyor(f'Yeni sistem teslim listesi okunamadı (HTTP {yanit.kod})')
        sayfa += 1
        satirlar += icerik.get('items') or []
        imlec = icerik.get('nextCursor')
        if not imlec or sayfa >= 50:
            break
    beklenen_sayi = _aktif_ogrenci_sayisi(ogretmen, ders_id)
    durumlar = [s.get('status') for s in satirlar]
    teslim = sum(1 for d in durumlar if d == 'submitted')
    teslimsiz = sum(1 for d in durumlar if d == 'notSubmitted')
    diger = len(durumlar) - teslim - teslimsiz
    yinelenen = len({s.get('learnerId') for s in satirlar}) != len(satirlar)
    return [Gozlem(
        KIMLIK, 'yeni', 'okuma', 'ogretmen1', f'GET {yol}?limit=4 ({sayfa} sayfa)', http=200, son_http=200,
        son_url=yol, mesaj=f'{len(satirlar)} satır ({beklenen_sayi} aktif öğrenci kaydı): '
                           f'{teslim} submitted, {teslimsiz} notSubmitted, {diger} diğer',
        sonra={'toplam': len(satirlar), 'beklenen_toplam': beklenen_sayi, 'teslim': teslim,
               'teslimsiz': teslimsiz, 'diğer_durum': diger, 'yinelenen': yinelenen},
        korunan_içerik_döndü=True)]


def karar(eski_g: list[Gozlem], yeni_g: list[Gozlem]) -> tuple[str, str]:
    """Liste yalnızca teslim eden/etmeyen durumlarını ayırt etmeli; sayılar iki sistemde örtüşmeli."""
    if len(eski_g) != 1 or len(yeni_g) != 1:
        return BEKLIYOR, 'Bir sistemde okuma kaydı yok.'
    e, y = eski_g[0].sonra, yeni_g[0].sonra
    if e['diğer_durum'] or e['toplam'] != e['beklenen_toplam']:
        return FARK, ('Moodle değerlendirme tablosunda "Submitted for grading"/"No submission" dışında durum '
                      'bulundu veya satır sayısı aktif öğrenci kaydı sayısından farklı.')
    if y['diğer_durum'] or y['yinelenen'] or y['toplam'] != y['beklenen_toplam']:
        return FARK, ('Yeni sistem listesi beklenmeyen durum, yinelenen öğrenci veya aktif kayıt sayısından '
                      'farklı bir toplam döndürdü.')
    if e['toplam'] != y['toplam']:
        return FARK, f"Satır sayısı farklı: Moodle {e['toplam']}, yeni sistem {y['toplam']}."
    if e['teslim'] == y['teslim'] and e['teslimsiz'] == y['teslimsiz']:
        return AYNI, (f"İki sistem de {e['toplam']} öğrenciyi {e['teslim']} teslim etti / "
                      f"{e['teslimsiz']} teslim etmedi olarak ayırt etti.")
    return FARK, f"Teslim/teslimsiz sayıları farklı: Moodle {e['teslim']}/{e['teslimsiz']}, yeni {y['teslim']}/{y['teslimsiz']}."


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='ASG-FR-03', sinif='K',
    baslangic='Ortak örnek veri; SENG101 Ödev 1\'e 6 öğrenci teslim etti, 4\'ü etmedi. `ogretmen1` teslim listesini açar.',
    beklenen='Liste teslim eden ve teslim etmeyen öğrencileri doğru sayıda ayırt eder.',
    eski=eski, yeni=yeni, karar=karar)
