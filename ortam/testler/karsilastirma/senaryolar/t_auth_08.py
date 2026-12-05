"""T-AUTH-08 / AUTH-FR-08 (K): çıkıştan sonra korunan sayfaya yeniden giriş yapmadan erişilemez.

Moodle: `ogrenci1` SENG101'i açar, `/login/logout.php?sesskey=` ile çıkar, aynı adresi yeniden açar.
Yeni sistem: `GET /courses/{id}`, `POST /auth/logout`, aynı istek.
"""
from __future__ import annotations

import re

from karsilastirma import (Baglam, Bekliyor, Gozlem, Senaryo, beklenen_karari, hata_kodu, moodle_mesaji,
                           yigin_izi_var, yol)
from senaryolar._auth import moodle_ders_kisa_adi, yeni_ders_id

KIMLIK = 'T-AUTH-08'
U = 'ogrenci1'
MOODLE_DERS_ID = 2
KISA_AD = 'SENG101'


def eski(baglam: Baglam) -> list[Gozlem]:
    if moodle_ders_kisa_adi(MOODLE_DERS_ID) != KISA_AD:
        raise Bekliyor(f'Moodle ders {MOODLE_DERS_ID} {KISA_AD} değil')
    istemci = baglam.moodle(U)
    y = f'/course/view.php?id={MOODLE_DERS_ID}'
    once = istemci.get(y)
    gozlemler = [Gozlem(KIMLIK, 'moodle', 'kabul', U, f'GET {y} (çıkıştan önce)', http=once.kod,
                        yönlendirme=yol(once.konum), son_http=once.kod, son_url=y,
                        korunan_içerik_döndü=once.kod == 200 and 'course-content' in once.govde)]
    m = re.search(r'"sesskey":"(\w+)"', once.govde)
    if not m:
        raise Bekliyor('Moodle ders sayfasında sesskey yok', gozlemler)
    cikis = istemci.get(f'/login/logout.php?sesskey={m.group(1)}', takip=True)
    gozlemler.append(Gozlem(KIMLIK, 'moodle', 'okuma', U, 'GET /login/logout.php?sesskey=…', http=cikis.kod,
                            son_url=yol(cikis.url)))
    sonra = istemci.get(y)
    gozlemler.append(Gozlem(KIMLIK, 'moodle', 'ret', U, f'GET {y} (çıkıştan sonra)', http=sonra.kod,
                            yönlendirme=yol(sonra.konum), son_http=sonra.kod, son_url=y,
                            mesaj=moodle_mesaji(sonra.govde),
                            korunan_içerik_döndü='course-content' in sonra.govde,
                            yığın_izi=yigin_izi_var(sonra.govde)))
    return gozlemler


def yeni(baglam: Baglam) -> list[Gozlem]:
    istemci = baglam.yeni(U)
    ders_id = yeni_ders_id(istemci, KISA_AD)
    y = f'/api/v1/courses/{ders_id}'
    once = istemci.istek('GET', y)
    gozlemler = [Gozlem(KIMLIK, 'yeni', 'kabul', U, f'GET {y} (çıkıştan önce)', http=once.kod, son_http=once.kod,
                        son_url=y, hata_kodu=hata_kodu(once),
                        korunan_içerik_döndü=(once.json() or {}).get('shortName') == KISA_AD)]
    cikis = istemci.istek('POST', '/api/v1/auth/logout')
    gozlemler.append(Gozlem(KIMLIK, 'yeni', 'okuma', U, 'POST /api/v1/auth/logout', http=cikis.kod,
                            hata_kodu=hata_kodu(cikis)))
    sonra = istemci.istek('GET', y)
    gozlemler.append(Gozlem(KIMLIK, 'yeni', 'ret', U, f'GET {y} (çıkıştan sonra)', http=sonra.kod,
                            son_http=sonra.kod, son_url=y, hata_kodu=hata_kodu(sonra),
                            korunan_içerik_döndü=200 <= sonra.kod < 300, yığın_izi=yigin_izi_var(sonra.govde)))
    return gozlemler


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='AUTH-FR-08', sinif='K',
    baslangic='Ortak örnek veri; `ogrenci1` SENG101\'i açar, çıkış yapar ve aynı adresi yeniden açar.',
    beklenen='Çıkıştan sonra ders açılmaz; yeniden giriş istenir.',
    eski=eski, yeni=yeni, karar=beklenen_karari())
