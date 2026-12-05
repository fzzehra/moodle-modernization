"""T-AUTH-03 / AUTH-FR-03 (K): öğretmen kendi dersinin ayarlarına erişir.

Moodle: `ogretmen1` `/course/edit.php?id=2` formunu açar (kaydetmez). Yeni sistem: aynı amaç
`GET /auth/permissions` ile `course.update` yetkisi ve `GET /courses/{id}` ders verisiyle ölçülür; değişiklik
yapılmaz.
"""
from __future__ import annotations

from karsilastirma import (Baglam, Bekliyor, Gozlem, Senaryo, beklenen_karari, hata_kodu, moodle_mesaji, yol)
from senaryolar._auth import moodle_ders_kisa_adi, yeni_ders_id

KIMLIK = 'T-AUTH-03'
MOODLE_DERS_ID = 2
KISA_AD = 'SENG101'


def eski(baglam: Baglam) -> list[Gozlem]:
    if moodle_ders_kisa_adi(MOODLE_DERS_ID) != KISA_AD:
        raise Bekliyor(f'Moodle ders {MOODLE_DERS_ID} {KISA_AD} değil')
    istemci = baglam.moodle('ogretmen1')
    yanit = istemci.get(f'/course/edit.php?id={MOODLE_DERS_ID}')
    return [Gozlem(KIMLIK, 'moodle', 'kabul', 'ogretmen1', f'GET /course/edit.php?id={MOODLE_DERS_ID}',
                   http=yanit.kod, yönlendirme=yanit.konum, son_http=yanit.kod, son_url=yol(yanit.url),
                   mesaj=moodle_mesaji(yanit.govde),
                   korunan_içerik_döndü='name="fullname"' in yanit.govde)]  # yığın izi yalnızca ret yanıtlarında ölçülür (K3)


def yeni(baglam: Baglam) -> list[Gozlem]:
    istemci = baglam.yeni('ogretmen1')
    ders_id = yeni_ders_id(istemci, KISA_AD)
    yol_ = f'/api/v1/auth/permissions?courseId={ders_id}&capabilities=course.update'
    yanit = istemci.istek('GET', yol_)
    izinler = (yanit.json() or {}).get('permissions') or []
    gozlemler = [Gozlem(KIMLIK, 'yeni', 'kabul', 'ogretmen1', f'GET {yol_}', http=yanit.kod, son_http=yanit.kod,
                        son_url=yol_, hata_kodu=hata_kodu(yanit), sonra={'permissions': izinler},
                        korunan_içerik_döndü='course.update' in izinler)]
    yol_ = f'/api/v1/courses/{ders_id}'
    yanit = istemci.istek('GET', yol_)
    gozlemler.append(Gozlem(KIMLIK, 'yeni', 'kabul', 'ogretmen1', f'GET {yol_}', http=yanit.kod,
                            son_http=yanit.kod, son_url=yol_, hata_kodu=hata_kodu(yanit),
                            korunan_içerik_döndü=(yanit.json() or {}).get('shortName') == KISA_AD))
    return gozlemler


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='AUTH-FR-03', sinif='K',
    baslangic='Ortak örnek veri; `ogretmen1` SENG101 düzenleyici öğretmeni, ders ayarlarını açar (kaydetmez).',
    beklenen='Düzenleme formu açılır / `course.update` yetkisi ve ders verisi döner.',
    eski=eski, yeni=yeni, karar=beklenen_karari())
