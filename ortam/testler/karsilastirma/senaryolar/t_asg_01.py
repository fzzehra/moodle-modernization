"""T-ASG-01 / ASG-FR-02 + ASG-BR-01 (K): onay ayarları farklı iki ödevde geçerli metin kaydı; yeniden
açıldığında metin kalır; onay ayarına göre taslak veya gönderildi olur. Taslak ayrıca gönderilebilir.

Bu senaryo Moodle'a **yazar** (teslim kaydetmek, göndermek); çatının kuralına göre (README.md "Eski
sisteme dokunma kuralları") paylaşılan canlı Moodle'da çalıştırılamaz, yalnızca `bin/moodle-docker-compose`
ile `moodle_asg_test` izole kopyasına yönlendirilmiş bir webserver'a karşı çalıştırılmalıdır (bkz.
`_asg_izole.py`). `ASG_IZOLE_DB` ortam değişkeni izole kopyanın adıyla ayarlanmadan `eski()` hiçbir yazma
denemez, doğrudan `Bekliyor` fırlatır.

SENG101 Ödev 1 (`submissiondrafts=0`, onay istemez) ve Ödev 2 (`submissiondrafts=1`, onay ister) ortak
örnek veride zaten bu iki ayarı taşıyor (05.12.2026'da m_assign sorgusuyla doğrulandı); ayrı bir test
dersi/ödevi oluşturulmasına gerek kalmadı. `ogrenci9`, her iki ödeve de önceden teslim yapmamış bir
öğrencidir (05.12.2026'da m_assign_submission sorgusuyla doğrulandı); kaydı bu testte kirletilen tek
kullanıcıdır ve izole kopya testten sonra silinir.
"""
from __future__ import annotations

from urllib.parse import urlencode
from urllib.request import Request

from karsilastirma import AYNI, BEKLIYOR, FARK, Baglam, Bekliyor, Gozlem, Senaryo, form_verisi, yeni_sql

from senaryolar._asg_izole import izole_sql

KIMLIK = 'T-ASG-01'
MOODLE_ODEV_DOGRUDAN = 1  # SENG101 Ödev 1, submissiondrafts=0
MOODLE_ODEV_ONAYLI = 2  # SENG101 Ödev 2, submissiondrafts=1
KULLANICI = 'ogrenci9'
METIN_DOGRUDAN = 'T-ASG-01 doğrudan gönderim metni'
METIN_ONAYLI = 'T-ASG-01 onaylı gönderim metni'


def _durum(cmid: int) -> tuple[str | None, str | None]:
    satirlar = izole_sql(
        "SELECT s.status, coalesce(t.onlinetext,'') FROM m_assign_submission s "
        f"JOIN m_user u ON u.id=s.userid LEFT JOIN m_assignsubmission_onlinetext t ON t.submission=s.id "
        f"WHERE u.username='{KULLANICI}' AND s.assignment={cmid}")
    if not satirlar:
        return None, None
    durum, metin = satirlar[0].split('|', 1)
    return durum, metin


def _kaydet(ogrenci, cmid: int, metin: str):
    sayfa = ogrenci.get(f'/mod/assign/view.php?id={cmid}&action=editsubmission', takip=True)
    if sayfa.kod != 200:
        raise Bekliyor(f'Moodle ödev {cmid} teslim formu açılamadı (HTTP {sayfa.kod})')
    hedef, ciftler = form_verisi(sayfa.govde, {'onlinetext_editor[text]': metin})
    return ogrenci._ac(Request(hedef, data=urlencode(ciftler).encode()), takip=True)


def _gonder(ogrenci, cmid: int):
    """Onay gerektiren ödevde taslaktan "gönderildi"ye geçiş: Submit assignment → onay formu → Continue."""
    oner = ogrenci.get(f'/mod/assign/view.php?id={cmid}&action=submit', takip=True)
    hedef, ciftler = form_verisi(oner.govde, {})
    return ogrenci._ac(Request(hedef, data=urlencode(ciftler).encode()), takip=True)


def eski(baglam: Baglam) -> list[Gozlem]:
    ogrenci = baglam.moodle(KULLANICI)
    gozlemler = []

    once_dogrudan = _durum(MOODLE_ODEV_DOGRUDAN)
    if once_dogrudan[0] not in (None, 'new'):
        raise Bekliyor(f'{KULLANICI} SENG101 Ödev 1\'e zaten teslim yapmış; izole kopya temiz değil')
    yanit1 = _kaydet(ogrenci, MOODLE_ODEV_DOGRUDAN, METIN_DOGRUDAN)
    sonra_dogrudan = _durum(MOODLE_ODEV_DOGRUDAN)
    gozlemler.append(Gozlem(
        KIMLIK, 'moodle', 'kabul', KULLANICI, f'POST /mod/assign/view.php?id={MOODLE_ODEV_DOGRUDAN} (onaysız kayıt)',
        http=yanit1.kod, son_http=yanit1.kod, önce={'durum': once_dogrudan[0], 'metin': once_dogrudan[1]},
        sonra={'durum': sonra_dogrudan[0], 'metin': sonra_dogrudan[1]},
        korunan_içerik_döndü=sonra_dogrudan == ('submitted', METIN_DOGRUDAN)))

    once_onayli = _durum(MOODLE_ODEV_ONAYLI)
    if once_onayli[0] not in (None, 'new'):
        raise Bekliyor(f'{KULLANICI} SENG101 Ödev 2\'ye zaten teslim yapmış; izole kopya temiz değil')
    _kaydet(ogrenci, MOODLE_ODEV_ONAYLI, METIN_ONAYLI)
    taslak_durum = _durum(MOODLE_ODEV_ONAYLI)
    gozlemler.append(Gozlem(
        KIMLIK, 'moodle', 'kabul', KULLANICI, f'POST /mod/assign/view.php?id={MOODLE_ODEV_ONAYLI} (onaylı taslak)',
        http=200, önce={'durum': once_onayli[0], 'metin': once_onayli[1]},
        sonra={'durum': taslak_durum[0], 'metin': taslak_durum[1]},
        korunan_içerik_döndü=taslak_durum == ('draft', METIN_ONAYLI)))

    yanit3 = _gonder(ogrenci, MOODLE_ODEV_ONAYLI)
    son_durum = _durum(MOODLE_ODEV_ONAYLI)
    gozlemler.append(Gozlem(
        KIMLIK, 'moodle', 'kabul', KULLANICI, f'POST /mod/assign/view.php?id={MOODLE_ODEV_ONAYLI}&action=submit (gönder)',
        http=yanit3.kod, son_http=yanit3.kod, önce={'durum': taslak_durum[0], 'metin': taslak_durum[1]},
        sonra={'durum': son_durum[0], 'metin': son_durum[1]},
        korunan_içerik_döndü=son_durum == ('submitted', METIN_ONAYLI)))
    return gozlemler


def _ders_ve_odevler(ogretmen) -> tuple[int, dict[str, int]]:
    dersler = ogretmen.istek('GET', '/api/v1/courses').json()
    if isinstance(dersler, dict):
        dersler = dersler.get('items') or dersler.get('data') or []
    ders_id = next((d['id'] for d in dersler or [] if isinstance(d, dict) and d.get('shortName') == 'SENG101'), None)
    if ders_id is None:
        raise Bekliyor('Yeni sistemde SENG101 bulunamadı; örnek veri yüklü mü?')
    odevler = ogretmen.istek('GET', f'/api/v1/courses/{ders_id}/assignments').json()
    eşleme = {o['title']: o['id'] for o in odevler or [] if isinstance(o, dict)}
    for ad in ('SENG101 Ödev 1', 'SENG101 Ödev 2'):
        if ad not in eşleme:
            raise Bekliyor(f'Yeni sistemde {ad} bulunamadı; ASG_SEED_SAMPLE=true ile mi başlatıldı?')
    return ders_id, eşleme


def yeni(baglam: Baglam) -> list[Gozlem]:
    ogretmen = baglam.yeni('ogretmen1')
    _, odevler = _ders_ve_odevler(ogretmen)
    ogrenci = baglam.yeni(KULLANICI)
    gozlemler = []
    try:
        gozlemler = _yeni_dene(ogrenci, odevler)
    finally:
        # Moodle tarafı izole kopyayla temizlenir (bkz. _asg_izole.py); yeni sistemin kendi test
        # veritabanı kalıcıdır — bu senaryo başka senaryoların (ör. T-ASG-03) güvendiği 6/4 örnek veri
        # dağılımını kirletmesin diye burada yarattığı teslimleri siler (T-AUTH-06/10'daki `yeni_sql`
        # geri alma deseniyle aynı ilke).
        yeni_sql(f'DELETE FROM "Submissions" WHERE "LearnerId" = '
                f"(SELECT \"Id\" FROM \"AspNetUsers\" WHERE \"UserName\" = '{KULLANICI}') "
                f"AND \"AssignmentId\" IN ({odevler['SENG101 Ödev 1']}, {odevler['SENG101 Ödev 2']})")
    return gozlemler


def _yeni_dene(ogrenci, odevler: dict[str, int]) -> list[Gozlem]:
    gozlemler = []
    yol1 = f"/api/v1/assignments/{odevler['SENG101 Ödev 1']}/my-submission"
    once1 = ogrenci.istek('GET', yol1).json() or {}
    yanit1 = ogrenci.istek('PUT', yol1, {'text': METIN_DOGRUDAN, 'version': 0})
    sonra1 = ogrenci.istek('GET', yol1).json() or {}
    sonra1_sub = sonra1.get('submission') or {}
    gozlemler.append(Gozlem(
        KIMLIK, 'yeni', 'kabul', KULLANICI, f'PUT {yol1} (onaysız kayıt)', http=yanit1.kod, son_http=yanit1.kod,
        önce={'durum': once1.get('status')}, sonra={'durum': sonra1.get('status'), 'metin': sonra1_sub.get('text')},
        korunan_içerik_döndü=yanit1.kod in (200, 201) and sonra1.get('status') == 'submitted'
        and sonra1_sub.get('text') == METIN_DOGRUDAN))

    yol2 = f"/api/v1/assignments/{odevler['SENG101 Ödev 2']}/my-submission"
    once2 = ogrenci.istek('GET', yol2).json() or {}
    yanit2 = ogrenci.istek('PUT', yol2, {'text': METIN_ONAYLI, 'version': 0})
    taslak2 = ogrenci.istek('GET', yol2).json() or {}
    taslak2_sub = taslak2.get('submission') or {}
    gozlemler.append(Gozlem(
        KIMLIK, 'yeni', 'kabul', KULLANICI, f'PUT {yol2} (onaylı taslak)', http=yanit2.kod, son_http=yanit2.kod,
        önce={'durum': once2.get('status')}, sonra={'durum': taslak2.get('status'), 'metin': taslak2_sub.get('text')},
        korunan_içerik_döndü=yanit2.kod in (200, 201) and taslak2.get('status') == 'draft'
        and taslak2_sub.get('text') == METIN_ONAYLI))

    sürüm = taslak2_sub.get('version', 0)
    gönder_yol = f"/api/v1/assignments/{odevler['SENG101 Ödev 2']}/my-submission/submit"
    yanit3 = ogrenci.istek('POST', gönder_yol, {'version': sürüm})
    son2 = ogrenci.istek('GET', yol2).json() or {}
    son2_sub = son2.get('submission') or {}
    gozlemler.append(Gozlem(
        KIMLIK, 'yeni', 'kabul', KULLANICI, f'POST {gönder_yol} (gönder)', http=yanit3.kod, son_http=yanit3.kod,
        önce={'durum': taslak2.get('status')}, sonra={'durum': son2.get('status'), 'metin': son2_sub.get('text')},
        korunan_içerik_döndü=yanit3.kod == 200 and son2.get('status') == 'submitted'
        and son2_sub.get('text') == METIN_ONAYLI))
    return gozlemler


def karar(eski_g: list[Gozlem], yeni_g: list[Gozlem]) -> tuple[str, str]:
    eski_k = [g for g in eski_g if g.tür == 'kabul']
    yeni_k = [g for g in yeni_g if g.tür == 'kabul']
    if len(eski_k) != 3 or len(yeni_k) != 3:
        return BEKLIYOR, 'Bir sistemde üç adımın tamamı kaydedilmedi.'
    if not all(g.korunan_içerik_döndü for g in eski_k):
        return BEKLIYOR, 'Moodle tarafında beklenen durum/metin geçişlerinden biri gerçekleşmedi.'
    if not all(g.korunan_içerik_döndü for g in yeni_k):
        return FARK, 'Yeni sistemde beklenen durum/metin geçişlerinden biri gerçekleşmedi.'
    return AYNI, ('İki sistemde de metin yeniden açıldığında kaldı; onaysız ödevde doğrudan gönderildi, '
                  'onaylı ödevde önce taslak oldu, ayrıca gönderilince gönderildi oldu.')


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='ASG-FR-02', sinif='K',
    baslangic=f'İzole Moodle kopyası; SENG101 Ödev 1 (onay istemez) ve Ödev 2 (onay ister) ortak örnek '
              f'veride mevcut. `{KULLANICI}` ikisine de henüz teslim yapmamıştı; aynı geçerli metni kaydeder.',
    beklenen='Metin yeniden açıldığında kalır. Onaysız ödevde durum doğrudan gönderildi olur. Onaylı '
             'ödevde önce taslak olur, ayrıca gönderilince gönderildi olur.',
    eski=eski, yeni=yeni, karar=karar)
