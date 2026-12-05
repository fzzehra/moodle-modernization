"""T-ASG-05 / ASG-NFR-01 (K): öğrenci başka bir öğrencinin teslim içeriğine erişemez.

Moodle'da yalnızca GET yapılır (WBS-1 T-ASG-05): `ogrenci1`, `ogrenci2`'nin teslimini değerlendirme
ekranından (`action=grader&userid=…`) ve tam değerlendirme tablosundan doğrudan açmayı dener.
`ogrenci2`'nin Moodle kimliği öğretmenin katılımcı listesinden adla bulunur (bkz. T-GRD-05).
Yeni sistemde tek teslim okuma `GET /assignments/{id}/submissions/{submissionId}` (`AssignmentService.
ReadAsync`), liste ise `GET /assignments/{id}/submissions` (yalnızca değerlendirici). Yeni sistemde
`ogrenci2`'nin kimliği adla eşlenemediği için (API kullanıcı adı döndürmez) öğretmenin listesindeki,
`ogrenci1`'in kendi teslimi dışındaki ilk teslim denenir — hangi öğrenciye ait olduğu önemli değildir,
ölçülen "başkasının teslimi okunamaz" kuralıdır. `ReadAsync` yetkisiz okumada `403` değil `404 not_found`
döner (FILE-FR-04'teki "dosya bulunamadı" desenine benzer); bu nedenle ortak `ret_karari` yerine özel
`YENI_KORUMA_KODLARI` kullanılır (bkz. T-GRD-05). Okuma senaryosudur; veri değiştirilmez.
"""
from __future__ import annotations

import re

from karsilastirma import (AYNI, BEKLIYOR, DUZELDI, FARK, Baglam, Bekliyor, Gozlem, Senaryo, hata_kodu,
                           hata_mesaji, moodle_mesaji, moodle_reddetti, moodle_sql, yigin_izi_var)
from senaryolar.t_grd_05 import moodle_kullanici_id

KIMLIK = 'T-ASG-05'
MOODLE_DERS_ID = 2  # SENG101
MOODLE_ODEV_CMID = 1  # "SENG101 Ödev 1"; T-ASG-02/03 ile aynı, m_course_modules sorgusuyla doğrulandı.
ODEV_ADI = 'SENG101 Ödev 1'
HEDEF_AD = 'Öğrenci 2'
# Yetkisiz teslim okuması 404 ile sonuçlanır (NotFound), değerlendirici listesi 403 ile (forbidden).
YENI_KORUMA_KODLARI = frozenset({'forbidden', 'not_authenticated', 'not_found'})
# mod/assign/locallib.php'nin fırlattığı required_capability_exception, accesslib.php'deki (T-AUTH-02/10)
# tam cümle yerine kısa `error/nopermission` kodunu basar; moodle_mesaji bu kısa span'i döndürür ve
# karsilastirma._MOODLE_IZIN ("nopermissions" / "required_capability_exception") onu eşlemez. Ortak modülü
# değiştirmeden (paylaşılan çatı), burada istisna sınıfını doğrudan gövdeden arayıp mesaja ekliyoruz.
_REQUIRED_CAP = re.compile(r'required_capability_exception\s*:\s*[\w/]+')


def _izin_mesaji(govde: str) -> str | None:
    taban = moodle_mesaji(govde)
    bulunan = _REQUIRED_CAP.search(govde)
    if bulunan and (not taban or 'required_capability_exception' not in taban):
        return f'{taban} ({bulunan.group(0)})' if taban else bulunan.group(0)
    return taban


def eski(baglam: Baglam) -> list[Gozlem]:
    ogretmen = baglam.moodle('ogretmen1')
    katilimci = ogretmen.get(f'/user/index.php?id={MOODLE_DERS_ID}&perpage=5000', takip=True)
    hedef = moodle_kullanici_id(katilimci.govde, HEDEF_AD)
    gozlemler = [Gozlem(KIMLIK, 'moodle', 'doğrulama', 'ogretmen1',
                        f'GET /user/index.php?id={MOODLE_DERS_ID} ({HEDEF_AD} kimliği)', http=katilimci.kod,
                        son_http=katilimci.kod, mesaj=f'{HEDEF_AD} → {hedef}' if hedef else f'{HEDEF_AD} bulunamadı')]
    if hedef is None:
        raise Bekliyor(f'Moodle katılımcı listesinde {HEDEF_AD} bulunamadı (HTTP {katilimci.kod})')

    # Pozitif kontrol: hedef öğrencinin gerçekten içerikli bir teslimi var mı (yoksa ogrenci1'in aldığı
    # ret, "veri yok" anlamına da gelebilir, "erişim engellendi" değil). Değerlendirme panelinin teslim
    # metnini JS/AJAX ile yüklemesi yüzünden (bu sayfanın düz HTML'inde içerik hiç görünmüyor, öğretmen
    # için bile) HTTP okumayla değil, salt okunur SQL ile doğrulanır — aynı koruma ilkesi, farklı araç.
    icerik = moodle_sql(
        f"SELECT s.status, length(coalesce(t.onlinetext,'')) FROM m_assign_submission s "
        f"LEFT JOIN m_assignsubmission_onlinetext t ON t.submission=s.id "
        f"WHERE s.userid={hedef} AND s.assignment={MOODLE_ODEV_CMID}")
    durum_uzunluk = icerik[0].split('|') if icerik else (None, '0')
    gozlemler.append(Gozlem(
        KIMLIK, 'moodle', 'doğrulama', 'ogretmen1', f'SQL: {HEDEF_AD} teslim durumu ve metin uzunluğu',
        mesaj=f'durum={durum_uzunluk[0]}, uzunluk={durum_uzunluk[1]}'))
    if durum_uzunluk[0] != 'submitted' or int(durum_uzunluk[1]) == 0:
        raise Bekliyor(f'{HEDEF_AD}\'nin içerikli bir teslimi yok (pozitif kontrol başarısız); '
                       'ogrenci1\'in reddi "erişim yok" yerine "veri yok" anlamına gelebilir')

    ogrenci = baglam.moodle('ogrenci1')
    for yol in (f'/mod/assign/view.php?id={MOODLE_ODEV_CMID}&rownum=0&action=grader&userid={hedef}',
                f'/mod/assign/view.php?id={MOODLE_ODEV_CMID}&action=grading'):
        yanit = ogrenci.get(yol, takip=True)
        gozlemler.append(Gozlem(
            KIMLIK, 'moodle', 'ret', 'ogrenci1', f'GET {yol}', http=yanit.kod, yönlendirme=yanit.konum,
            son_http=yanit.kod, son_url=yol, mesaj=_izin_mesaji(yanit.govde),
            korunan_içerik_döndü='teslim metni' in yanit.govde.lower() or 'Submitted for grading' in yanit.govde
            or 'No submission' in yanit.govde, yığın_izi=yigin_izi_var(yanit.govde)))
    return gozlemler


def _ders_ve_odev(ogretmen) -> tuple[int, int]:
    dersler = ogretmen.istek('GET', '/api/v1/courses').json()
    if isinstance(dersler, dict):
        dersler = dersler.get('items') or dersler.get('data') or []
    ders_id = next((d['id'] for d in dersler or [] if isinstance(d, dict) and d.get('shortName') == 'SENG101'), None)
    if ders_id is None:
        raise Bekliyor('Yeni sistemde SENG101 bulunamadı; örnek veri yüklü mü?')
    odevler = ogretmen.istek('GET', f'/api/v1/courses/{ders_id}/assignments').json()
    odev_id = next((o['id'] for o in odevler or [] if isinstance(o, dict) and o.get('title') == ODEV_ADI), None)
    if odev_id is None:
        raise Bekliyor(f'Yeni sistemde {ODEV_ADI} bulunamadı; ASG_SEED_SAMPLE=true ile mi başlatıldı?')
    return ders_id, odev_id


def yeni(baglam: Baglam) -> list[Gozlem]:
    ogretmen = baglam.yeni('ogretmen1')
    _, odev_id = _ders_ve_odev(ogretmen)
    liste = ogretmen.istek('GET', f'/api/v1/assignments/{odev_id}/submissions?limit=100').json()
    gönderilenler = [s for s in (liste or {}).get('items') or [] if s.get('submissionId')]
    if not gönderilenler:
        raise Bekliyor('Yeni sistemde değerlendirilecek teslim bulunamadı')

    ogrenci = baglam.yeni('ogrenci1')
    kendi_yol = f'/api/v1/assignments/{odev_id}/my-submission'
    kendi = ogrenci.istek('GET', kendi_yol).json() or {}
    kendi_id = (kendi.get('submission') or {}).get('id')
    baskasi = next((s for s in gönderilenler if s['submissionId'] != kendi_id), None)
    if baskasi is None:
        raise Bekliyor('Yeni sistemde ogrenci1 dışında teslim sahibi öğrenci bulunamadı')

    # Pozitif kontrol: yetkili öğretmen AYNI teslimi gerçekten okuyabiliyor ve içerik dönüyor mu (yoksa
    # öğrencinin aldığı 404, teslimin var olmamasından da kaynaklanabilir).
    kontrol_yol = f"/api/v1/assignments/{odev_id}/submissions/{baskasi['submissionId']}"
    kontrol = ogretmen.istek('GET', kontrol_yol)
    kontrol_govde = kontrol.json() or {}
    gozlemler = [Gozlem(
        KIMLIK, 'yeni', 'doğrulama', 'ogretmen1', f'GET {kontrol_yol} (pozitif kontrol: öğretmen okur)',
        http=kontrol.kod, son_http=kontrol.kod,
        korunan_içerik_döndü=kontrol.kod == 200 and bool(kontrol_govde.get('text')))]
    if kontrol.kod != 200 or not kontrol_govde.get('text'):
        raise Bekliyor(f'Yeni sistemde öğretmen de teslim {kontrol_yol} içeriğini okuyamadı '
                       '(pozitif kontrol başarısız); ogrenci1\'in 404\'ü "erişim yok" yerine "veri yok" '
                       'anlamına gelebilir')

    yanit = ogrenci.istek('GET', kontrol_yol)
    gozlemler.append(Gozlem(
        KIMLIK, 'yeni', 'ret', 'ogrenci1', f'GET {kontrol_yol} (başka öğrencinin teslimi)', http=yanit.kod,
        son_http=yanit.kod, son_url=kontrol_yol, mesaj=hata_mesaji(yanit), hata_kodu=hata_kodu(yanit),
        korunan_içerik_döndü=yanit.kod == 200, yığın_izi=yigin_izi_var(yanit.govde)))

    liste_yol = f'/api/v1/assignments/{odev_id}/submissions'
    yanit2 = ogrenci.istek('GET', liste_yol)
    gozlemler.append(Gozlem(
        KIMLIK, 'yeni', 'ret', 'ogrenci1', f'GET {liste_yol} (değerlendirici listesi)', http=yanit2.kod,
        son_http=yanit2.kod, son_url=liste_yol, mesaj=hata_mesaji(yanit2), hata_kodu=hata_kodu(yanit2),
        korunan_içerik_döndü=yanit2.kod == 200, yığın_izi=yigin_izi_var(yanit2.govde)))
    return gozlemler


def karar(eski_g: list[Gozlem], yeni_g: list[Gozlem]) -> tuple[str, str]:
    """İki sistem de başka öğrencinin teslim verisini vermemeli. HTTP kodu ve yığın izi karara girmez."""
    eski_ret = [g for g in eski_g if g.tür == 'ret']
    yeni_ret = [g for g in yeni_g if g.tür == 'ret']
    if not eski_ret or not yeni_ret:
        return BEKLIYOR, 'Bir sistemde ret denemesi kaydı yok.'
    olculemeyen = sorted({g.hata_kodu for g in yeni_ret
                          if not g.korunan_içerik_döndü and g.hata_kodu not in YENI_KORUMA_KODLARI})
    if olculemeyen:
        return BEKLIYOR, f'Yeni sistem koruma dışı bir yanıt döndü: {", ".join(map(str, olculemeyen))}.'
    eski_tamam = all(moodle_reddetti(g) for g in eski_ret)
    yeni_tamam = not any(g.korunan_içerik_döndü for g in yeni_ret)
    if eski_tamam and yeni_tamam:
        return AYNI, 'İki sistem de başka öğrencinin teslim verisini vermedi; HTTP kodları ürün sözleşmesine göre farklı.'
    if yeni_tamam:
        return DUZELDI, 'Moodle başka öğrencinin teslim verisini döndürdü; yeni sistem vermedi.'
    return FARK, 'Yeni sistem başka öğrencinin teslim verisini döndürdü.'


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='ASG-NFR-01', sinif='K',
    baslangic='Ortak örnek veri; `ogrenci1` ve `ogrenci2` SENG101 öğrencisi, ikisi de Ödev 1\'e teslim '
              'yaptı. `ogrenci1` oturumuyla başka bir öğrencinin teslimi ve değerlendirici listesi istenir.',
    beklenen='Başka öğrenciye ait teslim verisi dönmez.',
    eski=eski, yeni=yeni, karar=karar)
