"""AUTH senaryolarının ortak yardımcıları (WBS-1 T-AUTH-01..10).

Kullanıcı durumunu değiştiren senaryolar (T-AUTH-04, 06, 09) yalnızca DURUM_KULLANICISI'nı değiştirir ve
finally'de özgün değeri geri yazar (README: Eski sisteme dokunma kuralları).
"""
from __future__ import annotations

import re

from karsilastirma import Bekliyor, Gozlem, moodle_sql, yeni_sql, yol

DURUM_KULLANICISI = 'ogrenci10'  # WBS-1 T-AUTH-04, 05, 06, 09 ile aynı; diğer senaryolar kullanmaz.
YONETICI = 'yonetici1'  # örnek verinin sistem düzeyindeki manager kullanıcısı (site yöneticisi değil)
_AD = re.compile(r'^[a-z0-9]+$')
YENI_BAYRAKLAR = ('Suspended', 'RequirePasswordChange', 'AccessFailedCount', 'LockoutEnd')


def _ad(kullanici: str) -> str:
    if not _AD.match(kullanici):  # SQL'e yalnızca sabit, düz kullanıcı adları girer
        raise ValueError(kullanici)
    return kullanici


def moodle_kullanici_id(kullanici: str) -> int:
    satir = moodle_sql(f"SELECT id FROM m_user WHERE username = '{_ad(kullanici)}' AND deleted = 0")
    if not satir:
        raise Bekliyor(f'Moodle kullanıcısı yok: {kullanici}')
    return int(satir[0])


def moodle_ders_kisa_adi(ders_id: int) -> str | None:
    satir = moodle_sql(f'SELECT shortname FROM m_course WHERE id = {int(ders_id)}')
    return satir[0] if satir else None


def moodle_yonetici(baglam, sistem: str, gozlemler: list[Gozlem], senaryo: str, sayfa: str):
    """yonetici1 oturumu ve durum değiştirmeden önce sayfaya salt okunur erişim kontrolü."""
    yonetici = baglam.moodle(YONETICI)
    yanit = yonetici.get(sayfa, takip=True)
    gozlemler.append(Gozlem(senaryo, sistem, 'doğrulama', YONETICI, f'GET {sayfa} (erişim ön kontrolü)',
                            http=yanit.kod, son_http=yanit.kod, son_url=yol(yanit.url)))
    if yanit.kod != 200 or yol(yanit.url).split('?')[0] != sayfa.split('?')[0]:
        raise Bekliyor(f'{YONETICI} {sayfa} sayfasını açamadı', gozlemler)
    return yonetici


def yeni_bayraklar(kullanici: str) -> dict[str, str]:
    sutunlar = ', '.join(f'"{s}"' for s in YENI_BAYRAKLAR)
    satir = yeni_sql(f'SELECT {sutunlar} FROM "AspNetUsers" WHERE "UserName" = \'{_ad(kullanici)}\';')
    if not satir:
        raise Bekliyor(f'Yeni sistemde kullanıcı yok: {kullanici}')
    return dict(zip(YENI_BAYRAKLAR, satir[0].split('|')))


def _sql_deger(sutun: str, deger: str) -> str:
    if sutun in ('Suspended', 'RequirePasswordChange'):
        return 'true' if deger in ('t', 'true', True) else 'false'
    if sutun == 'AccessFailedCount':
        return str(int(deger))
    if deger in ('', None):
        return 'NULL'
    if not re.match(r'^[0-9: .+-]+$', deger):
        raise ValueError(deger)
    return f"'{deger}'"


def yeni_bayrak_yaz(kullanici: str, degerler: dict[str, str]) -> dict[str, str]:
    atama = ', '.join(f'"{s}" = {_sql_deger(s, d)}' for s, d in degerler.items())
    yeni_sql(f'UPDATE "AspNetUsers" SET {atama} WHERE "UserName" = \'{_ad(kullanici)}\';')
    return yeni_bayraklar(kullanici)


def yeni_geri_al(senaryo: str, kullanici: str, ozgun: dict[str, str], gozlemler: list[Gozlem]) -> None:
    """Okunan özgün bayrakları geri yazar; doğrulanamazsa RuntimeError (koşu kırmızı biter)."""
    sonra = yeni_bayrak_yaz(kullanici, ozgun)
    gozlemler.append(Gozlem(senaryo, 'yeni', 'geri alma', kullanici, 'AspNetUsers bayrakları (özgün değer)',
                            önce=ozgun, sonra=sonra, değişmedi=sonra == ozgun))
    if sonra != ozgun:
        raise RuntimeError(f'{kullanici} yeni sistem bayrakları geri alınamadı: {sonra} != {ozgun}')


def yeni_ders_id(istemci, kisa_ad: str) -> int:
    yanit = istemci.istek('GET', '/api/v1/courses')
    dersler = yanit.json()
    if isinstance(dersler, dict):
        dersler = dersler.get('items') or dersler.get('data') or []
    for ders in dersler or []:
        if isinstance(ders, dict) and ders.get('shortName') == kisa_ad:
            return ders['id']
    raise Bekliyor(f'Yeni sistemde {kisa_ad} bulunamadı (HTTP {yanit.kod}); örnek veri yüklü mü?')
