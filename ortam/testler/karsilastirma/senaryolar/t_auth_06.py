"""T-AUTH-06 / AUTH-FR-06, AUTH-BR-03 (K): hesap kilitleme.

Moodle'da kilitleme `lockoutthreshold` site ayarına bağlıdır. WBS-1 eşiği (3) yerel kurulumda geçici olarak
`gecici_ayar.py site-ayari lockoutthreshold 3 --senaryo T-AUTH-06` ile kurulur (README); ayar 3 değilse Moodle tarafı
Bekliyor kalır. Moodle'da eşik kadar yanlış ve ardından doğru parola denenir; `finally` içinde `yonetici1` kilidi
web arayüzünden açar (`admin/user.php?unlock=`) ve `login_lockout`, `login_failed_count`, `login_failed_last`
tercihlerinin özgün hâline döndüğü salt okunur doğrulanır. Moodle'ın kendi yan etkileri geri alınamaz (DB yazmadan):
`login_failed_count_since_success` artar, `login_lockout_secret` oluşur, kilit e-postası gönderilir; kayda yazılır.

Yeni sistemde eşik sabittir (Identity: 5 deneme, 5 dk). Dört yanlış deneme `invalid_credentials`, beşincisi ve
ardından doğru parola `account_locked` beklenir. Yeni sistemde kilit açma arayüzü yoktur; `LockoutEnd` ve
`AccessFailedCount` okunan özgün değere test veritabanında geri yazılır.
"""
from __future__ import annotations

from karsilastirma import (Baglam, Bekliyor, Gozlem, MoodleIstemci, Senaryo, beklenen_karari, hata_kodu, hata_mesaji,
                           moodle_giris_mesaji, moodle_sql, yol)
from senaryolar._auth import (DURUM_KULLANICISI, YONETICI, moodle_kullanici_id, moodle_yonetici, yeni_bayraklar,
                              yeni_geri_al)

KIMLIK = 'T-AUTH-06'
U = DURUM_KULLANICISI
YANLIS = 'yanlis-parola-T-AUTH-06'
ESIK = 5  # src/Moodle.Infrastructure/DependencyInjection.cs: Lockout.MaxFailedAccessAttempts
BEKLENEN_KODLAR = ['invalid_credentials'] * (ESIK - 1) + ['account_locked', 'account_locked']
MOODLE_ESIK = 3  # WBS-1 T-AUTH-06 ön koşulu
KILIT_TERCIHLERI = ('login_lockout', 'login_failed_count', 'login_failed_last')
YAN_ETKI = ('Moodle yan etkisi (DB yazmadan geri alınamaz): login_failed_count_since_success arttı, '
            'login_lockout_secret oluştu, ogrenci10\'a kilit e-postası gönderildi')


def moodle_tercihleri(uid: int) -> dict[str, str]:
    """ogrenci10'un login* tercihleri; login_lockout_secret değeri yazılmaz, yalnızca varlığı."""
    satir = moodle_sql(f"SELECT name || '=' || value FROM m_user_preferences WHERE userid = {int(uid)} "
                       "AND name LIKE 'login%' ORDER BY name")
    tercih = dict(s.split('=', 1) for s in satir)
    if 'login_lockout_secret' in tercih:
        tercih['login_lockout_secret'] = '(var; değer yazılmadı)'
    return tercih


def kilit_durumu(tercih: dict[str, str]) -> dict[str, str | None]:
    return {ad: tercih.get(ad) for ad in KILIT_TERCIHLERI}


def eski(baglam: Baglam) -> list[Gozlem]:
    satir = moodle_sql("SELECT name || '=' || value FROM m_config WHERE name IN "
                       "('lockoutthreshold', 'lockoutwindow', 'lockoutduration') ORDER BY name")
    ayar = dict(s.split('=', 1) for s in satir)
    gozlemler = [Gozlem(KIMLIK, 'moodle', 'okuma', '—', 'm_config lockout* (salt okunur)', sonra=ayar)]
    esik = int(ayar.get('lockoutthreshold') or 0)
    if esik != MOODLE_ESIK:
        raise Bekliyor(f'Moodle lockoutthreshold={esik}: WBS-1 ön koşulu eşik {MOODLE_ESIK}; '
                       'README: gecici_ayar.py site-ayari', gozlemler)
    uid = moodle_kullanici_id(U)
    once = moodle_tercihleri(uid)
    gozlemler.append(Gozlem(KIMLIK, 'moodle', 'okuma', U, 'm_user_preferences login* (önce)', önce=once))
    if any(kilit_durumu(once).values()):
        raise Bekliyor(f'{U} Moodle başlangıç durumu temiz değil (kilit tercihleri var)', gozlemler)
    parola = baglam.parola('moodle', U)
    yonetici = moodle_yonetici(baglam, 'moodle', gozlemler, KIMLIK, '/admin/user.php')  # kilidi açabilecek mi
    try:
        for i in range(1, esik + 2):
            dogru = i == esik + 1
            yanit = MoodleIstemci(U).giris_dene(parola if dogru else YANLIS)
            gozlemler.append(Gozlem(
                KIMLIK, 'moodle', 'ret', U,
                f"POST /login/index.php ({i}. deneme, {'doğru' if dogru else 'yanlış'} parola)",
                http=yanit.kod, son_http=yanit.kod, son_url=yol(yanit.url), mesaj=moodle_giris_mesaji(yanit.govde),
                korunan_içerik_döndü='/login/' not in (yanit.url or '')))
        kilit = moodle_tercihleri(uid)
        gozlemler.append(Gozlem(KIMLIK, 'moodle', 'doğrulama', U, 'login_lockout tercihi (denemelerden sonra)',
                                sonra={'kilitli': bool(kilit.get('login_lockout')),
                                       'login_failed_count': kilit.get('login_failed_count')}))
    finally:
        yonetici.durum_degistir(f'/admin/user.php?unlock={uid}')
        sonra = moodle_tercihleri(uid)
        gozlemler.append(Gozlem(KIMLIK, 'moodle', 'geri alma', YONETICI,
                                'GET /admin/user.php?unlock= (kilit açma); login_lockout/count/last özgün mü',
                                önce=once, sonra=sonra, değişmedi=kilit_durumu(sonra) == kilit_durumu(once),
                                mesaj=YAN_ETKI))
        if kilit_durumu(sonra) != kilit_durumu(once):
            raise RuntimeError(f'{U} Moodle kilidi açılamadı: {kilit_durumu(sonra)}')
    return gozlemler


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


_TEMEL_KARAR = beklenen_karari({'invalid_credentials', 'account_locked'})


def karar(eski_g: list[Gozlem], yeni_g: list[Gozlem]) -> tuple[str, str]:
    durum, aciklama = _TEMEL_KARAR(eski_g, yeni_g)
    moodle_esik = sum(1 for g in eski_g if g.tür == 'ret') - 1
    return durum, (f'{aciklama} Eşik farkı (yapılandırma): Moodle {moodle_esik} (site ayarı), yeni sistem {ESIK} '
                   '(sabit). Kilit açma: Moodle\'da yönetici arayüzü, yeni sistemde süre dolunca.')


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='AUTH-FR-06', sinif='K',
    baslangic='`ogrenci10` eşik kadar yanlış parola, ardından doğru parola dener. Moodle eşiği site ayarıdır '
              '(WBS-1: 3); yeni sistemde sabit 5.',
    beklenen='Eşikten sonra hesap kilitlenir; doğru parola da reddedilir.',
    eski=eski, yeni=yeni, karar=karar,
    yeni_degerlendirme=yeni_degerlendirme)
