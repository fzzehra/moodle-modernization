"""T-ASG-02 / ASG-FR-01 (K): öğretmenin eklediği ödev, dersin ilgili bölümünde öğrenciye görünür.

Moodle'da yalnızca GET yapılır: ödevin kendisi ortak örnek veriyle zaten oluşturulmuştur (WBS-1
ornek-veri.feature); bu senaryo oluşturma işlemini tekrarlamaz, yalnızca "öğretmenin oluşturduğu ödev
dersin bölümünde öğrenciye görünür" sonucunu okur (eski sisteme yazma yapılmaz, bkz. ortam/testler/
karsilastirma/README.md "Eski sisteme dokunma kuralları"). Oluşturma işleminin kendisi yeni sistemde
birim/entegrasyon testleriyle kanıtlıdır (`AssignmentServiceTests.T_ASG_02_ASG_FR_01*`,
`AssignmentApiTests.T_ASG_02_ASG_FR_01*`); burada ölçülen, iki sistemde de kullanıcı açısından aynı
sonuçtur: ödev hem öğretmene hem derse kayıtlı öğrenciye, doğru ders ve bölümde görünür.
"""
from __future__ import annotations

import re

from karsilastirma import AYNI, BEKLIYOR, FARK, Baglam, Bekliyor, Gozlem, Senaryo, sayfa_basligi, yigin_izi_var

KIMLIK = 'T-ASG-02'
MOODLE_DERS_ID = 2  # SENG101; T-AUTH-02/T-GRD-03 ile aynı, öğretmen oturumuyla doğrulanır.
MOODLE_ODEV_CMID = 1  # "SENG101 Ödev 1"; m_course_modules sorgusuyla doğrulandı (05.12.2026).
KISA_AD = 'SENG101'
ODEV_ADI = 'SENG101 Ödev 1'
# Ders sayfasındaki bölüm blokları id="section-N" ile sınırlanır (N=0 "General"/giriş bölümüdür, gerçek
# bölüm değildir). Ödev bağlantısı tam cmid eşleşmesiyle aranır (ör. id=1&... veya id=1"); düz alt dize
# araması "id=1" gibi "id=10"/"id=12" ile de eşleşebildiği için kullanılmaz.
_BOLUM_SINIRI = re.compile(r'id="section-(\d+)"')
_ODEV_BAGLANTISI = re.compile(rf'mod/assign/view\.php\?id={MOODLE_ODEV_CMID}(?:&amp;|&|"|\')')


def odev_bolumde_mi(govde: str) -> bool:
    """Ödev bağlantısı, "General" dışındaki bir bölüm bloğunun içinde ve yalnızca bir kez geçiyor mu."""
    sinirlar = [(m.start(), int(m.group(1))) for m in _BOLUM_SINIRI.finditer(govde)]
    if not sinirlar:
        return False
    sinirlar.append((len(govde), -1))
    bulunan_bolumler = []
    for i in range(len(sinirlar) - 1):
        baslangic, bolum_no = sinirlar[i]
        bitis = sinirlar[i + 1][0]
        if bolum_no > 0 and _ODEV_BAGLANTISI.search(govde[baslangic:bitis]):
            bulunan_bolumler.append(bolum_no)
    return len(bulunan_bolumler) == 1


def eski(baglam: Baglam) -> list[Gozlem]:
    gozlemler = []
    ogretmen = baglam.moodle('ogretmen1')
    ders = ogretmen.get(f'/course/view.php?id={MOODLE_DERS_ID}', takip=True)
    if KISA_AD not in ders.govde and 'Programlamaya Giriş' not in ders.govde:
        raise Bekliyor(f'Moodle ders {MOODLE_DERS_ID} {KISA_AD} olarak doğrulanamadı (HTTP {ders.kod})')

    yanit = ogretmen.get(f'/mod/assign/view.php?id={MOODLE_ODEV_CMID}', takip=True)
    gozlemler.append(Gozlem(
        KIMLIK, 'moodle', 'kabul', 'ogretmen1', f'GET /mod/assign/view.php?id={MOODLE_ODEV_CMID}',
        http=yanit.kod, son_http=yanit.kod, mesaj=sayfa_basligi(yanit.govde),
        korunan_içerik_döndü=yanit.kod == 200 and ODEV_ADI in yanit.govde, yığın_izi=yigin_izi_var(yanit.govde)))

    ogrenci = baglam.moodle('ogrenci1')
    kurs = ogrenci.get(f'/course/view.php?id={MOODLE_DERS_ID}', takip=True)
    gozlemler.append(Gozlem(
        KIMLIK, 'moodle', 'kabul', 'ogrenci1', f'GET /course/view.php?id={MOODLE_DERS_ID} (bölümde ödev bağlantısı)',
        http=kurs.kod, son_http=kurs.kod, mesaj=sayfa_basligi(kurs.govde),
        korunan_içerik_döndü=kurs.kod == 200 and odev_bolumde_mi(kurs.govde) and ODEV_ADI in kurs.govde,
        yığın_izi=yigin_izi_var(kurs.govde)))

    yanit2 = ogrenci.get(f'/mod/assign/view.php?id={MOODLE_ODEV_CMID}', takip=True)
    gozlemler.append(Gozlem(
        KIMLIK, 'moodle', 'kabul', 'ogrenci1', f'GET /mod/assign/view.php?id={MOODLE_ODEV_CMID}',
        http=yanit2.kod, son_http=yanit2.kod, mesaj=sayfa_basligi(yanit2.govde),
        korunan_içerik_döndü=yanit2.kod == 200 and ODEV_ADI in yanit2.govde, yığın_izi=yigin_izi_var(yanit2.govde)))
    return gozlemler


def _ders(istemci) -> dict:
    yanit = istemci.istek('GET', '/api/v1/courses')
    dersler = yanit.json()
    if isinstance(dersler, dict):
        dersler = dersler.get('items') or dersler.get('data') or []
    for ders in dersler or []:
        if isinstance(ders, dict) and ders.get('shortName') == KISA_AD:
            return ders
    raise Bekliyor(f'Yeni sistemde {KISA_AD} bulunamadı (HTTP {yanit.kod}); örnek veri yüklü mü?')


def _odevler(istemci, ders_id: int) -> list[dict]:
    yanit = istemci.istek('GET', f'/api/v1/courses/{ders_id}/assignments')
    gövde = yanit.json()
    if yanit.kod != 200 or not isinstance(gövde, list):
        raise Bekliyor(f'Yeni sistemde {ders_id} nolu ders için ödev listesi okunamadı (HTTP {yanit.kod})')
    return gövde


def _bolum_idleri(istemci, ders_id: int) -> set[int]:
    yanit = istemci.istek('GET', f'/api/v1/courses/{ders_id}/sections')
    gövde = yanit.json()
    if yanit.kod != 200 or not isinstance(gövde, list):
        raise Bekliyor(f'Yeni sistemde {ders_id} nolu ders için bölüm listesi okunamadı (HTTP {yanit.kod})')
    return {b['id'] for b in gövde if isinstance(b, dict) and 'id' in b}


def _dogru_bolumde(odevler: list[dict], ders_id: int, bolumler: set[int]) -> bool:
    """Ödev derste var ve `sectionId` dersin gerçek bölümlerinden birine ait mi (yalnızca `courseId`
    eşleşmesi ASG-FR-01'in "doğru bölümde" kısmını kanıtlamaz)."""
    odev = next((o for o in odevler if o.get('title') == ODEV_ADI and o.get('courseId') == ders_id), None)
    return odev is not None and odev.get('sectionId') in bolumler


def yeni(baglam: Baglam) -> list[Gozlem]:
    ogretmen = baglam.yeni('ogretmen1')
    ders_id = _ders(ogretmen)['id']
    yol = f'/api/v1/courses/{ders_id}/assignments'
    bolumler = _bolum_idleri(ogretmen, ders_id)

    odevler = _odevler(ogretmen, ders_id)
    var = _dogru_bolumde(odevler, ders_id, bolumler)
    gozlemler = [Gozlem(
        KIMLIK, 'yeni', 'kabul', 'ogretmen1', f'GET {yol}', http=200, son_http=200, son_url=yol,
        korunan_içerik_döndü=var, yığın_izi=False)]

    ogrenci = baglam.yeni('ogrenci1')
    odevler_ogrenci = _odevler(ogrenci, ders_id)
    hedef = next((o for o in odevler_ogrenci if o.get('title') == ODEV_ADI and o.get('courseId') == ders_id), None)
    hedef_dogru_bolumde = hedef is not None and hedef.get('sectionId') in bolumler
    gozlemler.append(Gozlem(
        KIMLIK, 'yeni', 'kabul', 'ogrenci1', f'GET {yol}', http=200, son_http=200, son_url=yol,
        korunan_içerik_döndü=hedef_dogru_bolumde, yığın_izi=False))

    if hedef is not None:
        detay_yol = f"/api/v1/assignments/{hedef['id']}"
        detay = ogrenci.istek('GET', detay_yol)
        gozlemler.append(Gozlem(
            KIMLIK, 'yeni', 'kabul', 'ogrenci1', f'GET {detay_yol}', http=detay.kod, son_http=detay.kod,
            son_url=detay_yol, korunan_içerik_döndü=detay.kod == 200, yığın_izi=yigin_izi_var(detay.govde)))
    return gozlemler


def karar(eski_g: list[Gozlem], yeni_g: list[Gozlem]) -> tuple[str, str]:
    """Yalnızca görünürlük okunur, hiçbir yazma denenmez; ortak `beklenen_karari`'nin "veri değişmedi"
    ifadesi (hiç ölçülmeyen bir şeyi doğrulanmış gibi göstermemek için) burada kullanılmaz."""
    if len(eski_g) != 3 or len(yeni_g) < 2:
        return BEKLIYOR, 'Bir sistemde beklenen görünürlük okumalarının tamamı yok.'
    if not all(g.korunan_içerik_döndü for g in eski_g):
        return BEKLIYOR, 'Moodle tarafında ödev beklenen bölümde görünmedi.'
    if not all(g.korunan_içerik_döndü for g in yeni_g):
        return FARK, 'Yeni sistemde ödev beklenen derste/bölümde görünmedi.'
    return AYNI, ('İki sistemde de ödev doğru derste ve bölümde hem öğretmene hem öğrenciye göründü. '
                 'Okuma senaryosu, yazma yapılmadı.')


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='ASG-FR-01', sinif='K',
    baslangic='Ortak örnek veri; SENG101\'de `ogretmen1` düzenleyici öğretmen, `ogrenci1` öğrenci. '
              f'Ders zaten "{ODEV_ADI}" ödevini içerir. `ogretmen1` ve `ogrenci1` dersi ve ödevi açar.',
    beklenen='Ödev, belirtilen derste ve bölümde hem öğretmene hem derse kayıtlı öğrenciye görünür.',
    eski=eski, yeni=yeni, karar=karar)
