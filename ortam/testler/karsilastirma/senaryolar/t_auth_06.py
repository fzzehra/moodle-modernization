"""T-AUTH-06 / AUTH-FR-06, AUTH-BR-03 (K): hesap kilitleme.

Moodle'da kilitleme `lockoutthreshold` site ayarına bağlıdır. Ayar salt okunur okunur; site ayarı
değiştirilmez. Ayar 0 (kapalı) ise ya da WBS-1'deki eşik (3) değilse Moodle tarafı Bekliyor kalır.
Yeni sistemde eşik sabittir (Identity: 5 deneme, 5 dk). Dört yanlış deneme `invalid_credentials`, beşincisi ve
ardından doğru parola `account_locked` beklenir. Yeni sistemde kilit açma arayüzü yoktur; `LockoutEnd` ve
`AccessFailedCount` okunan özgün değere test veritabanında geri yazılır.
"""
from __future__ import annotations

from karsilastirma import Baglam, Bekliyor, Gozlem, Senaryo, beklenen_karari, hata_kodu, hata_mesaji, moodle_sql
from senaryolar._auth import DURUM_KULLANICISI, yeni_bayraklar, yeni_geri_al

KIMLIK = 'T-AUTH-06'
U = DURUM_KULLANICISI
YANLIS = 'yanlis-parola-T-AUTH-06'
ESIK = 5  # src/Moodle.Infrastructure/DependencyInjection.cs: Lockout.MaxFailedAccessAttempts
BEKLENEN_KODLAR = ['invalid_credentials'] * (ESIK - 1) + ['account_locked', 'account_locked']


def eski(baglam: Baglam) -> list[Gozlem]:
    satir = moodle_sql("SELECT name || '=' || value FROM m_config WHERE name IN "
                       "('lockoutthreshold', 'lockoutwindow', 'lockoutduration') ORDER BY name")
    ayar = dict(s.split('=', 1) for s in satir)
    gozlemler = [Gozlem(KIMLIK, 'moodle', 'okuma', '—', 'm_config lockout* (salt okunur)', sonra=ayar)]
    raise Bekliyor(f"Moodle lockoutthreshold={ayar.get('lockoutthreshold')}: WBS-1 ön koşulu (eşik 3) site ayarı "
                   'değişikliği ister; site ayarı değiştirilmedi', gozlemler)


def yeni(baglam: Baglam) -> list[Gozlem]:
    gozlemler: list[Gozlem] = []
    ozgun = yeni_bayraklar(U)
    gozlemler.append(Gozlem(KIMLIK, 'yeni', 'okuma', '—', 'AspNetUsers kilit alanları (önce)', sonra=ozgun))
    if ozgun['AccessFailedCount'] != '0' or ozgun['LockoutEnd'] or ozgun['Suspended'] != 'f':
        raise Bekliyor(f'{U} başlangıç durumu temiz değil', gozlemler)
    try:
        for i, beklenen in enumerate(BEKLENEN_KODLAR, 1):
            dogru = i == len(BEKLENEN_KODLAR)
            istemci = baglam.yeni()
            istemci.kullanici = U
            yanit = istemci.giris_dene(baglam.parola('yeni', U) if dogru else YANLIS)
            gozlemler.append(Gozlem(
                KIMLIK, 'yeni', 'ret', U,
                f"POST /api/v1/auth/login ({i}. deneme, {'doğru' if dogru else 'yanlış'} parola; beklenen {beklenen})",
                http=yanit.kod, son_http=yanit.kod, son_url='/api/v1/auth/login', mesaj=hata_mesaji(yanit),
                hata_kodu=hata_kodu(yanit), korunan_içerik_döndü=yanit.kod == 200))
    finally:
        yeni_geri_al(KIMLIK, U, ozgun, gozlemler)
    return gozlemler


def yeni_degerlendirme(yeni_g: list[Gozlem]) -> str:
    kodlar = [g.hata_kodu for g in yeni_g if g.tür == 'ret']
    if kodlar == BEKLENEN_KODLAR:
        return (f'{ESIK - 1} yanlış deneme invalid_credentials, {ESIK}. deneme ve ardından doğru parola '
                'account_locked; kabul ölçütü sağlandı.')
    return f'beklenen kod dizisi {BEKLENEN_KODLAR}, gerçekleşen {kodlar}; kabul ölçütü sağlanmadı.'


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='AUTH-FR-06', sinif='K',
    baslangic='`ogrenci10` eşik kadar yanlış parola, ardından doğru parola dener. Moodle eşiği site ayarıdır '
              '(WBS-1: 3); yeni sistemde sabit 5.',
    beklenen='Eşikten sonra hesap kilitlenir; doğru parola da reddedilir.',
    eski=eski, yeni=yeni, karar=beklenen_karari({'invalid_credentials', 'account_locked'}),
    yeni_degerlendirme=yeni_degerlendirme)
