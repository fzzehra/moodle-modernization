"""T-ASG-04 / ASG-BR-02 (K): kesim tarihi geçince uzatması olmayan öğrenci teslim yapamaz; veri değişmez.
Ödev yeniden açılınca aynı öğrenci normal şekilde teslim edebilir (pozitif kontrol).

Bu senaryo Moodle'a **yazar** (ödevin kesim tarihini değiştirmek, teslim denemek); çatının kuralına göre
paylaşılan canlı Moodle'da çalıştırılamaz, yalnızca izole `moodle_asg_test` kopyasına karşı çalıştırılır
(bkz. `t_asg_01.py` başlığı ve `_asg_izole.py`). Kesim tarihi SENG101 Ödev 1 üzerinde geçici olarak
geçmişe alınır, denendikten sonra özgün değerine (0, yani sınırsız) geri yazılır; bu değişiklik `finally`
içinde yapılır ve okunarak doğrulanır — tıpkı `gecici_ayar.py`'nin T-AUTH-06/10 için yaptığı gibi.
"""
from __future__ import annotations

from urllib.parse import urlencode
from urllib.request import Request

from karsilastirma import AYNI, BEKLIYOR, FARK, Baglam, Bekliyor, Gozlem, Senaryo, form_verisi, yeni_sql, yigin_izi_var

from senaryolar._asg_izole import izole_sql, izole_sql_yaz

KIMLIK = 'T-ASG-04'
MOODLE_ODEV_CMID = 1  # SENG101 Ödev 1; T-ASG-01/02/03 ile aynı.
KULLANICI = 'ogrenci10'  # Ödev 1'e henüz teslim yapmamış (05.12.2026'da m_assign_submission sorgusuyla doğrulandı).
METIN_KESIM_SONRASI = 'T-ASG-04 kesim sonrası deneme'
METIN_REOPEN = 'T-ASG-04 yeniden açılınca'


def _tarihler() -> tuple[str, str, str]:
    satir = izole_sql(f'SELECT allowsubmissionsfromdate, duedate, cutoffdate FROM m_assign WHERE id={MOODLE_ODEV_CMID}')[0]
    return tuple(satir.split('|'))  # type: ignore[return-value]


def _durum() -> tuple[str | None, str | None]:
    satirlar = izole_sql(
        "SELECT s.status, coalesce(t.onlinetext,'') FROM m_assign_submission s "
        f"JOIN m_user u ON u.id=s.userid LEFT JOIN m_assignsubmission_onlinetext t ON t.submission=s.id "
        f"WHERE u.username='{KULLANICI}' AND s.assignment={MOODLE_ODEV_CMID}")
    if not satirlar:
        return None, None
    durum, metin = satirlar[0].split('|', 1)
    return durum, metin


def _dene(ogrenci, metin: str):
    sayfa = ogrenci.get(f'/mod/assign/view.php?id={MOODLE_ODEV_CMID}&action=editsubmission', takip=True)
    if sayfa.kod != 200:
        return sayfa, None
    hedef, ciftler = form_verisi(sayfa.govde, {'onlinetext_editor[text]': metin})
    return ogrenci._ac(Request(hedef, data=urlencode(ciftler).encode()), takip=True), sayfa


def eski(baglam: Baglam) -> list[Gozlem]:
    özgün = _tarihler()
    if özgün != ('0', '0', '0'):
        raise Bekliyor(f'SENG101 Ödev 1 tarihleri beklenmedik: {özgün} (izole kopya temiz değil)')
    önce = _durum()
    if önce[0] not in (None, 'new'):
        raise Bekliyor(f'{KULLANICI} SENG101 Ödev 1\'e zaten teslim yapmış; izole kopya temiz değil')

    gozlemler = []
    try:
        gecmis_kesim = 'extract(epoch from now())::bigint-60'
        gecmis_son = 'extract(epoch from now())::bigint-120'
        izole_sql_yaz(f'UPDATE m_assign SET allowsubmissionsfromdate=0, duedate={gecmis_son}, '
                     f'cutoffdate={gecmis_kesim} WHERE id={MOODLE_ODEV_CMID}')
        kesim_tarihleri = _tarihler()

        ogrenci = baglam.moodle(KULLANICI)
        yanit, form_sayfasi = _dene(ogrenci, METIN_KESIM_SONRASI)
        sonra_kesim = _durum()
        gozlemler.append(Gozlem(
            KIMLIK, 'moodle', 'ret', KULLANICI,
            f'GET/POST /mod/assign/view.php?id={MOODLE_ODEV_CMID}&action=editsubmission (kesim sonrası)',
            http=yanit.kod, son_http=yanit.kod, önce={'durum': önce[0], 'metin': önce[1]},
            sonra={'durum': sonra_kesim[0], 'metin': sonra_kesim[1]}, değişmedi=sonra_kesim == önce,
            korunan_içerik_döndü=form_sayfasi is not None and form_sayfasi.kod == 200,
            yığın_izi=yigin_izi_var((form_sayfasi or yanit).govde), mesaj='kesim/son tarih: ' + str(kesim_tarihleri)))
    finally:
        izole_sql_yaz(f'UPDATE m_assign SET allowsubmissionsfromdate=0, duedate=0, cutoffdate=0 '
                     f'WHERE id={MOODLE_ODEV_CMID}')
        geri = _tarihler()
        if geri != ('0', '0', '0'):
            raise RuntimeError(f'SENG101 Ödev 1 tarihleri özgün değerine geri alınamadı: {geri}')

    # Pozitif kontrol: yeniden açılınca aynı öğrenci normal şekilde teslim edebilir.
    ogrenci = baglam.moodle(KULLANICI)
    yanit2, _ = _dene(ogrenci, METIN_REOPEN)
    sonra_reopen = _durum()
    gozlemler.append(Gozlem(
        KIMLIK, 'moodle', 'kabul', KULLANICI,
        f'POST /mod/assign/view.php?id={MOODLE_ODEV_CMID}&action=editsubmission (yeniden açılınca)',
        http=yanit2.kod, son_http=yanit2.kod, sonra={'durum': sonra_reopen[0], 'metin': sonra_reopen[1]},
        korunan_içerik_döndü=sonra_reopen == ('submitted', METIN_REOPEN)))
    return gozlemler


def _ders_ve_odev(ogretmen) -> int:
    dersler = ogretmen.istek('GET', '/api/v1/courses').json()
    if isinstance(dersler, dict):
        dersler = dersler.get('items') or dersler.get('data') or []
    ders_id = next((d['id'] for d in dersler or [] if isinstance(d, dict) and d.get('shortName') == 'SENG101'), None)
    if ders_id is None:
        raise Bekliyor('Yeni sistemde SENG101 bulunamadı; örnek veri yüklü mü?')
    odevler = ogretmen.istek('GET', f'/api/v1/courses/{ders_id}/assignments').json()
    odev_id = next((o['id'] for o in odevler or [] if isinstance(o, dict) and o.get('title') == 'SENG101 Ödev 1'), None)
    if odev_id is None:
        raise Bekliyor('Yeni sistemde SENG101 Ödev 1 bulunamadı; ASG_SEED_SAMPLE=true ile mi başlatıldı?')
    return odev_id


def _odev_tarihleri(odev_id: int) -> tuple[str, str]:
    satir = yeni_sql(f'SELECT "DueAt", "CutoffAt" FROM "Assignments" WHERE "Id"={odev_id}')[0]
    return tuple(satir.split('|'))  # type: ignore[return-value]


def yeni(baglam: Baglam) -> list[Gozlem]:
    """AssignmentEndpoints'te ödev tarihlerini değiştiren bir uç yok (yalnızca CreateAsync'te tarih
    verilir); T-AUTH-06/10'daki `yeni_sql` deseniyle aynı şekilde, yeni sistemin kendi Docker test
    veritabanında doğrudan kurulur ve özgün değerine (NULL, yani sınırsız) geri yazılır."""
    ogretmen = baglam.yeni('ogretmen1')
    odev_id = _ders_ve_odev(ogretmen)
    sub_yol = f'/api/v1/assignments/{odev_id}/my-submission'
    ogrenci = baglam.yeni(KULLANICI)
    once = ogrenci.istek('GET', sub_yol).json() or {}

    özgün = _odev_tarihleri(odev_id)
    if özgün != ('', ''):
        raise Bekliyor(f'SENG101 Ödev 1 (yeni sistem) tarihleri beklenmedik: {özgün} (test veritabanı temiz değil)')

    gozlemler = []
    try:
        yeni_sql(f'UPDATE "Assignments" SET "DueAt"=now()-interval \'2 minutes\', '
                f'"CutoffAt"=now()-interval \'1 minute\' WHERE "Id"={odev_id}')
        yanit = ogrenci.istek('PUT', sub_yol, {'text': METIN_KESIM_SONRASI, 'version': 0})
        sonra = ogrenci.istek('GET', sub_yol).json() or {}
        gozlemler.append(Gozlem(
            KIMLIK, 'yeni', 'ret', KULLANICI, f'PUT {sub_yol} (kesim sonrası)', http=yanit.kod, son_http=yanit.kod,
            önce={'durum': once.get('status')}, sonra={'durum': sonra.get('status')},
            hata_kodu=((yanit.json() or {}).get('error') or {}).get('code'),
            değişmedi=once.get('status') == sonra.get('status'), korunan_içerik_döndü=yanit.kod in (200, 201)))
    finally:
        yeni_sql(f'UPDATE "Assignments" SET "DueAt"=NULL, "CutoffAt"=NULL WHERE "Id"={odev_id}')
        geri = _odev_tarihleri(odev_id)
        if geri != ('', ''):
            raise RuntimeError(f'SENG101 Ödev 1 (yeni sistem) tarihleri özgün değerine geri alınamadı: {geri}')

    try:
        yanit2 = ogrenci.istek('PUT', sub_yol, {'text': METIN_REOPEN, 'version': 0})
        sonra2 = ogrenci.istek('GET', sub_yol).json() or {}
        sonra2_sub = sonra2.get('submission') or {}
        gozlemler.append(Gozlem(
            KIMLIK, 'yeni', 'kabul', KULLANICI, f'PUT {sub_yol} (yeniden açılınca)', http=yanit2.kod,
            son_http=yanit2.kod, sonra={'durum': sonra2.get('status'), 'metin': sonra2_sub.get('text')},
            korunan_içerik_döndü=yanit2.kod in (200, 201) and sonra2.get('status') == 'submitted'
            and sonra2_sub.get('text') == METIN_REOPEN))
    finally:
        # Pozitif kontrol gerçek bir teslim yaratır; T-ASG-03'ün güvendiği 6/4 örnek veri dağılımını
        # kirletmemek için temizlenir (bkz. t_asg_01.py'deki aynı gerekçe).
        yeni_sql(f'DELETE FROM "Submissions" WHERE "LearnerId" = '
                f"(SELECT \"Id\" FROM \"AspNetUsers\" WHERE \"UserName\" = '{KULLANICI}') "
                f'AND "AssignmentId" = {odev_id}')
    return gozlemler


def karar(eski_g: list[Gozlem], yeni_g: list[Gozlem]) -> tuple[str, str]:
    eski_ret = [g for g in eski_g if g.tür == 'ret']
    yeni_ret = [g for g in yeni_g if g.tür == 'ret']
    if not eski_ret:
        return BEKLIYOR, 'Moodle tarafında kesim denemesi kaydı yok.'
    if not all(g.değişmedi for g in eski_ret):
        return BEKLIYOR, 'Moodle tarafında kesim denemesi sonrası veri durumu doğrulanamadı.'
    eski_pozitif = [g for g in eski_g if g.tür == 'kabul']
    if not eski_pozitif or not eski_pozitif[0].korunan_içerik_döndü:
        return BEKLIYOR, 'Moodle tarafında yeniden açılınca pozitif kontrol geçmedi.'
    if not yeni_ret:
        return BEKLIYOR, 'Yeni sistemde kesim denemesi kaydı yok.'
    if not all(g.değişmedi for g in yeni_ret):
        return FARK, 'Yeni sistemde kesim sonrası teslim denemesi veri durumunu değiştirdi.'
    yeni_pozitif = [g for g in yeni_g if g.tür == 'kabul']
    if not yeni_pozitif or not yeni_pozitif[0].korunan_içerik_döndü:
        return FARK, 'Yeni sistemde yeniden açılınca pozitif kontrol geçmedi.'
    return AYNI, 'İki sistem de kesim sonrası teslimi reddetti; veri değişmedi. İkisinde de yeniden açılınca teslim başarılı oldu.'


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='ASG-BR-02', sinif='K',
    baslangic=f'İzole Moodle kopyası; SENG101 Ödev 1 (`{KULLANICI}` henüz teslim etmemiş). Kesim tarihi '
              'geçmişe alınır, teslim denenir, sonra özgün değerine geri alınır.',
    beklenen='Kesimden sonra teslim reddedilir, veri değişmez. Ödev yeniden açılınca aynı öğrenci '
             'normal şekilde teslim edebilir.',
    eski=eski, yeni=yeni, karar=karar)
