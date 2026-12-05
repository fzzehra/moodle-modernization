"""T-GRD-03 / GRD-FR-03 (K): öğretmen not defterinde ders kalemlerini ve yalnızca öğrenci satırlarını görür.

Moodle'da yalnızca GET yapılır: `ogretmen1`, `/grade/report/grader/index.php?id=2` adresini açar.
Yeni sistemde `GET /api/v1/courses/{id}/gradebook` tüm sayfalarıyla okunur ve satırlar aynı öğretmenin gördüğü
`GET /api/v1/courses/{id}/enrolments` rolleriyle eşleştirilir. İki sistemde de veri değiştirilmez.
Kalem adları iki sistemin verisine bağlıdır; karar öğrenci kapsamına göre verilir (WBS-5 GRD, T-GRD-03 bulgusu).
"""
from __future__ import annotations

import datetime
import re

from karsilastirma import AYNI, BEKLIYOR, FARK, Baglam, Bekliyor, Gozlem, Senaryo, etiketsiz, hata_kodu

KIMLIK = 'T-GRD-03'
MOODLE_DERS_ID = 2  # SENG101; T-AUTH-02 ile aynı, sayfa başlığıyla doğrulanır.
KISA_AD = 'SENG101'
OGRENCI_SAYISI = 10  # ortam/ornek-veri.feature: ogrenci1–ogrenci10 SENG101 öğrencisi.
OGRENCI_DISI_ADLAR = ('Ayşe Yılmaz', 'Elif Kaya')  # ogretmen1 (editingteacher), asistan1 (teacher)
_OGRENCI_ADI = re.compile(r'Öğrenci (\d+)\b')


def moodle_tablosu(govde: str) -> str | None:
    """Notlandırıcı raporunun `user-grades` tablosu, etiketsiz metin olarak (gezinme çubuğundaki adlar hariç)."""
    m = re.search(r'<table[^>]*id="user-grades".*?</table>', govde, re.S)
    return etiketsiz(m.group(0)) if m else None


def moodle_satirlari(tablo: str) -> tuple[set[int], list[str]]:
    """Tablodaki öğrenci numaraları ve öğrenci olmayan kayıtlı kullanıcı adları."""
    return {int(n) for n in _OGRENCI_ADI.findall(tablo)}, [a for a in OGRENCI_DISI_ADLAR if a in tablo]


def eski(baglam: Baglam) -> list[Gozlem]:
    ogretmen = baglam.moodle('ogretmen1')
    yol = f'/grade/report/grader/index.php?id={MOODLE_DERS_ID}'
    yanit = ogretmen.get(yol, takip=True)
    if KISA_AD not in yanit.govde:
        raise Bekliyor(f'Moodle ders {MOODLE_DERS_ID} {KISA_AD} olarak doğrulanamadı (HTTP {yanit.kod})')
    tablo = moodle_tablosu(yanit.govde)
    if tablo is None:
        raise Bekliyor(f'Moodle notlandırıcı raporunda user-grades tablosu yok (HTTP {yanit.kod})')
    ogrenciler, ogrenci_disi = moodle_satirlari(tablo)
    return [Gozlem(
        KIMLIK, 'moodle', 'okuma', 'ogretmen1', f'GET {yol}', http=yanit.kod, son_http=yanit.kod, son_url=yol,
        mesaj=f'{len(ogrenciler)} öğrenci satırı; öğrenci dışı satır: {", ".join(ogrenci_disi) or "yok"}; '
              f'SENG101 Ödev 1 {"var" if "SENG101 Ödev 1" in tablo else "yok"}',
        sonra={'öğrenci_numaraları': sorted(ogrenciler), 'öğrenci_dışı': ogrenci_disi,
               'beklenen_öğrenci_sayısı': OGRENCI_SAYISI, 'ödev1': 'SENG101 Ödev 1' in tablo},
        korunan_içerik_döndü=True)]


def _ders_id(ogretmen) -> int:
    yanit = ogretmen.istek('GET', '/api/v1/courses')
    dersler = yanit.json()
    if isinstance(dersler, dict):
        dersler = dersler.get('items') or dersler.get('data') or []
    for ders in dersler or []:
        if isinstance(ders, dict) and ders.get('shortName') == KISA_AD:
            return ders['id']
    raise Bekliyor(f'Yeni sistemde {KISA_AD} bulunamadı (HTTP {yanit.kod}); örnek veri yüklü mü?')


def _tarih(deger: str | None) -> datetime.datetime | None:
    return datetime.datetime.fromisoformat(deger.replace('Z', '+00:00')) if deger else None


def etkin_kayitlar(kayitlar: list[dict], an: datetime.datetime) -> dict[int, str]:
    """Askıda olmayan ve tarih aralığı içindeki kayıtlar: kullanıcı kimliği → rol."""
    sonuc = {}
    for k in kayitlar:
        bas, bit = _tarih(k.get('startsAt')), _tarih(k.get('endsAt'))
        if not k.get('suspended') and (bas is None or bas <= an) and (bit is None or an < bit):
            sonuc[k['userId']] = k.get('role')
    return sonuc


def yeni(baglam: Baglam) -> list[Gozlem]:
    ogretmen = baglam.yeni('ogretmen1')
    ders_id = _ders_id(ogretmen)
    yol = f'/api/v1/courses/{ders_id}/gradebook'
    satirlar, kalemler, imlec, sayfa, kodlar = [], [], None, 0, []
    while True:
        yanit = ogretmen.istek('GET', f'{yol}?limit=4' + (f'&cursor={imlec}' if imlec else ''))
        kodlar.append(yanit.kod)
        icerik = yanit.json()
        if yanit.kod != 200 or not isinstance(icerik, dict):
            raise Bekliyor(f'Yeni sistem not defteri okunamadı (HTTP {yanit.kod}, {hata_kodu(yanit)})')
        sayfa += 1
        kalemler = kalemler or [k.get('name') for k in icerik.get('items') or []]
        satirlar += [r['learnerId'] for r in icerik.get('learners') or []]
        imlec = icerik.get('nextCursor')
        if not imlec or sayfa >= 50:
            break
    kayit_yaniti = ogretmen.istek('GET', f'/api/v1/courses/{ders_id}/enrolments')
    if kayit_yaniti.kod != 200 or not isinstance(kayit_yaniti.json(), list):
        raise Bekliyor(f'Yeni sistem kayıt listesi okunamadı (HTTP {kayit_yaniti.kod})')
    roller = etkin_kayitlar(kayit_yaniti.json(), datetime.datetime.now(datetime.timezone.utc))
    ogrenciler = sorted(u for u, r in roller.items() if r == 'Student')
    ogrenci_disi = sorted(u for u in satirlar if roller.get(u) != 'Student')
    disi_metin = ', '.join(f'{u} ({roller.get(u) or "kayıtsız"})' for u in ogrenci_disi) or 'yok'
    kalem_metin = ', '.join(kalemler) or 'yok'
    return [Gozlem(
        KIMLIK, 'yeni', 'okuma', 'ogretmen1', f'GET {yol}?limit=4 ({sayfa} sayfa) + GET …/enrolments',
        http=kodlar[0], son_http=kodlar[-1], son_url=yol,
        mesaj=f'{len(satirlar)} satır, {len(ogrenciler)} etkin öğrenci kaydı; öğrenci dışı satır: '
              f'{disi_metin}; kalemler: {kalem_metin}',
        sonra={'satırlar': satirlar, 'etkin_öğrenciler': ogrenciler, 'öğrenci_dışı': ogrenci_disi,
               'kalemler': kalemler, 'yinelenen': len(satirlar) != len(set(satirlar))},
        korunan_içerik_döndü=True)]


def karar(eski_g: list[Gozlem], yeni_g: list[Gozlem]) -> tuple[str, str]:
    """Öğretmen kalemleri ve yalnızca etkin öğrenci satırlarını görür; öğretmen/asistan satır olarak listelenmez.

    Öğrenci kapsamı ile kalem görünürlüğü ayrı değerlendirilir; açıklama hangisinin ayrıştığını söyler.
    """
    if len(eski_g) != 1 or len(yeni_g) != 1:
        return BEKLIYOR, 'Bir sistemde okuma kaydı yok.'
    e, y = eski_g[0].sonra, yeni_g[0].sonra
    eski_kapsam = not e['öğrenci_dışı'] and e['öğrenci_numaraları'] == list(range(1, e['beklenen_öğrenci_sayısı'] + 1))
    if not (eski_kapsam and e['ödev1']):
        return FARK, 'Moodle notlandırıcı raporu beklenen 10 öğrenci satırını ve Ödev 1 kalemini göstermedi.'
    yeni_kapsam = not y['öğrenci_dışı'] and not y['yinelenen'] and sorted(y['satırlar']) == y['etkin_öğrenciler']
    if not yeni_kapsam:
        return FARK, 'Öğrenci kapsamı farkı: yeni sistemin satırları etkin öğrenci kayıtlarıyla eşleşmedi.'
    if not y['kalemler']:
        return FARK, ('Kalem farkı: öğrenci kapsamı uyumlu (yalnızca etkin öğrenciler, öğretmen ve asistan yok), '
                      'ancak yeni sistem not defterinde ders kalemi yok; Moodle Ödev 1 kalemini gösterdi.')
    return AYNI, ('İki sistemde de kalemler ve yalnızca etkin öğrenci satırları göründü; '
                  'öğretmen ve asistan listelenmedi.')


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='GRD-FR-03', sinif='K',
    baslangic='Ortak örnek veri; SENG101\'de `ogretmen1` düzenleyici öğretmen, `asistan1` öğretmen, '
              '`ogrenci1`–`ogrenci10` öğrenci. `ogretmen1` not defterini açar.',
    beklenen='Dersin not kalemleri ve izinli öğrenci satırları görünür; öğretmen ve asistan öğrenci satırı '
             'olarak listelenmez.',
    eski=eski, yeni=yeni, karar=karar)
