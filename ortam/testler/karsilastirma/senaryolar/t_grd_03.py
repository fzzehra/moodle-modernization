"""T-GRD-03 / GRD-FR-03 (K): öğretmen not defterinde yalnızca öğrenciler satır olarak listelenir.

WBS-5 GRD karşılaştırmasında (docs/wbs5-grd-karsilastirma.md) Moodle tarafında öğretmen ve asistan
satırlarının yokluğu yeniden koşulmamıştı. Moodle: `ogretmen1` SENG101 not defterini (grader raporu) açar;
satırlardaki kullanıcı bağlantılarının kimlikleri salt okunur SELECT ile kullanıcı adına çevrilir.
Yeni sistem: `GET /courses/{id}/gradebook` öğrenci kimlikleri yeni sistemin veritabanından kullanıcı adına,
`GET /courses/{id}/enrolments` ile role çevrilir. Kayıtlar kimlikle değil kullanıcı adıyla karşılaştırılır.

Karar öğrenci satırı kapsamına göre verilir. Ödev kalemi ayrıca kaydedilir ama karara girmez: yeni sistemde not
kalemi ilk not girildiğinde oluşur (`GrdService`), ortak örnek veri yeni sistemde not içermez.
"""
from __future__ import annotations

import re

from karsilastirma import (AYNI, BEKLIYOR, FARK, Baglam, Bekliyor, Gozlem, Senaryo, hata_kodu, moodle_sql,
                           yeni_sql, yol)
from senaryolar._auth import moodle_ders_kisa_adi, yeni_ders_id

KIMLIK = 'T-GRD-03'
MOODLE_DERS_ID = 2
KISA_AD = 'SENG101'
OGRENCILER = {f'ogrenci{i}' for i in range(1, 11)}
PERSONEL = {'ogretmen1', 'asistan1'}


def grader_kullanici_kimlikleri(govde: str, ders_id: int) -> list[int]:
    """Grader raporu satırlarındaki kullanıcı profil bağlantılarının kimlikleri (belge sırası, tekrarsız)."""
    kimlikler = re.findall(rf'/user/view\.php\?id=(\d+)&(?:amp;)?course={ders_id}\b', govde)
    return list(dict.fromkeys(int(k) for k in kimlikler))


def eski(baglam: Baglam) -> list[Gozlem]:
    if moodle_ders_kisa_adi(MOODLE_DERS_ID) != KISA_AD:
        raise Bekliyor(f'Moodle ders {MOODLE_DERS_ID} {KISA_AD} değil')
    y = f'/grade/report/grader/index.php?id={MOODLE_DERS_ID}'
    yanit = baglam.moodle('ogretmen1').get(y, takip=True)
    kimlikler = grader_kullanici_kimlikleri(yanit.govde, MOODLE_DERS_ID)
    adlar = sorted(moodle_sql('SELECT username FROM m_user WHERE id IN (%s)' % ','.join(map(str, kimlikler))))\
        if kimlikler else []
    return [Gozlem(KIMLIK, 'moodle', 'kabul', 'ogretmen1', f'GET {y}', http=yanit.kod, son_http=yanit.kod,
                   son_url=yol(yanit.url), mesaj=f'{len(adlar)} satır', korunan_içerik_döndü=bool(adlar),
                   sonra={'satırlar': adlar, 'ödev_1_kalemi': 'Ödev 1' in yanit.govde})]


def yeni(baglam: Baglam) -> list[Gozlem]:
    ogretmen = baglam.yeni('ogretmen1')
    ders_id = yeni_ders_id(ogretmen, KISA_AD)
    y = f'/api/v1/courses/{ders_id}/gradebook'
    yanit = ogretmen.istek('GET', y)
    icerik = yanit.json() or {}
    kimlikler = [int(s['learnerId']) for s in icerik.get('learners') or []]
    adlar = sorted(yeni_sql('SELECT "UserName" FROM "AspNetUsers" WHERE "Id" IN (%s);'
                            % ','.join(map(str, kimlikler)))) if kimlikler else []
    kayitlar = ogretmen.istek('GET', f'/api/v1/courses/{ders_id}/enrolments').json() or []
    roller = sorted({k['role'] for k in kayitlar if isinstance(k, dict) and k.get('userId') in kimlikler})
    return [Gozlem(KIMLIK, 'yeni', 'kabul', 'ogretmen1', f'GET {y}', http=yanit.kod, son_http=yanit.kod, son_url=y,
                   hata_kodu=hata_kodu(yanit), mesaj=f'{len(adlar)} satır; roller: {", ".join(roller)}',
                   korunan_içerik_döndü=bool(adlar),
                   sonra={'satırlar': adlar, 'roller': roller,
                          'ödev_1_kalemi': any('Ödev 1' in (k.get('name') or '') for k in icerik.get('items') or [])})]


def karar(eski_g: list[Gozlem], yeni_g: list[Gozlem]) -> tuple[str, str]:
    def uydu(g: Gozlem) -> bool:
        adlar = set((g.sonra or {}).get('satırlar') or [])
        return g.son_http == 200 and bool(g.korunan_içerik_döndü) and adlar == OGRENCILER and not adlar & PERSONEL

    if not eski_g or not yeni_g:
        return BEKLIYOR, 'Bir sistemde not defteri kaydı yok.'
    e, y = all(map(uydu, eski_g)), all(map(uydu, yeni_g))
    kalem = {g.sistem: (g.sonra or {}).get('ödev_1_kalemi') for g in eski_g + yeni_g}
    not_ = (f"Ödev 1 kalemi: Moodle {'var' if kalem.get('moodle') else 'yok'}, yeni "
            f"{'var' if kalem.get('yeni') else 'yok (not girilmediği için kalem oluşmadı; karara girmez)'}.")
    if e and y:
        return AYNI, ('İki sistemde de yalnızca ogrenci1–10 satırı listelendi; ogretmen1 ve asistan1 satır '
                      'olarak yok. ' + not_)
    return FARK, f'Satır kümesi beklenene uymadı (Moodle: {"uydu" if e else "uymadı"}, yeni: {"uydu" if y else "uymadı"}).'


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='GRD-FR-03', sinif='K',
    baslangic='Ortak örnek veri; SENG101\'de `ogretmen1` (öğretmen), `asistan1` (düzenleme yetkisiz öğretmen) ve '
              '10 öğrenci kayıtlı. `ogretmen1` not defterini açar.',
    beklenen='Ödev 1 kalemi ve izinli öğrenciler görünür; öğretmen ve asistan öğrenci satırı olarak listelenmez.',
    eski=eski, yeni=yeni, karar=karar)
