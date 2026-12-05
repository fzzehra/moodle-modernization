"""T-AUTH-01 / AUTH-FR-01 (K): geçerli kullanıcı bilgileriyle oturum açılır.

Moodle: `ogrenci1` giriş formunu gönderir; açılış sayfası `defaulthomepage` ayarına bağlı olduğu için
ölçüt URL değil "Dashboard" sayfa başlığıdır (ayar salt okunur okunur). Yeni sistem: `POST /auth/login`
ve `GET /auth/session`.
"""
from __future__ import annotations

from karsilastirma import (Baglam, Gozlem, Senaryo, beklenen_karari, hata_kodu, moodle_giris_mesaji, moodle_sql,
                           sayfa_basligi, yol)

KIMLIK = 'T-AUTH-01'
KULLANICI = 'ogrenci1'


def eski(baglam: Baglam) -> list[Gozlem]:
    ayar = moodle_sql("SELECT value FROM m_config WHERE name = 'defaulthomepage'")
    gozlemler = [Gozlem(KIMLIK, 'moodle', 'okuma', '—', 'm_config.defaulthomepage (salt okunur)',
                        sonra={'defaulthomepage': ayar[0] if ayar else None})]
    istemci = baglam.moodle()
    istemci.kullanici = KULLANICI
    yanit = istemci.giris_dene(baglam.parola('moodle', KULLANICI))
    baslik = sayfa_basligi(yanit.govde) or ''
    gozlemler.append(Gozlem(KIMLIK, 'moodle', 'kabul', KULLANICI, 'POST /login/index.php (doğru parola)',
                            http=yanit.kod, son_http=yanit.kod, son_url=yol(yanit.url),
                            mesaj=moodle_giris_mesaji(yanit.govde) or f'başlık: {baslik}',
                            korunan_içerik_döndü=baslik.startswith('Dashboard')))
    return gozlemler


def yeni(baglam: Baglam) -> list[Gozlem]:
    istemci = baglam.yeni()
    istemci.kullanici = KULLANICI
    yanit = istemci.giris_dene(baglam.parola('yeni', KULLANICI))
    icerik = yanit.json() or {}
    gozlemler = [Gozlem(KIMLIK, 'yeni', 'kabul', KULLANICI, 'POST /api/v1/auth/login (doğru parola)',
                        http=yanit.kod, son_http=yanit.kod, son_url='/api/v1/auth/login', hata_kodu=hata_kodu(yanit),
                        sonra=icerik, korunan_içerik_döndü=bool(icerik.get('authenticated')))]
    oturum = istemci.istek('GET', '/api/v1/auth/session')
    icerik = oturum.json() or {}
    gozlemler.append(Gozlem(KIMLIK, 'yeni', 'kabul', KULLANICI, 'GET /api/v1/auth/session',
                            http=oturum.kod, son_http=oturum.kod, son_url='/api/v1/auth/session', sonra=icerik,
                            korunan_içerik_döndü=icerik.get('authenticated') is True
                            and icerik.get('username') == KULLANICI))
    return gozlemler


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='AUTH-FR-01', sinif='K',
    baslangic='Ortak örnek veri; `ogrenci1` doğru parolayla giriş yapar.',
    beklenen='Oturum açılır; Moodle\'da Dashboard, yeni sistemde oturum bilgisi döner.',
    eski=eski, yeni=yeni, karar=beklenen_karari())
