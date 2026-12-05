"""T-AUTH-04 / AUTH-FR-04 (K): askıya alınmış hesapla doğru parolayla giriş reddedilir.

Kullanıcı durumu senaryosu (README): yalnızca `ogrenci10` değişir ve finally'de geri alınır.
Moodle: `yonetici1` (manager) `admin/user.php?suspend=ID&sesskey=` bağlantısıyla askıya alır, sonra
`unsuspend` ile geri alır; durum salt okunur SELECT ile doğrulanır. Yeni sistemde askıya alma arayüzü yoktur;
`AspNetUsers.Suspended` yeni sistemin kendi test veritabanında kurulur ve özgün değere geri yazılır.
"""
from __future__ import annotations

from karsilastirma import (Baglam, Bekliyor, Gozlem, Senaryo, beklenen_karari, hata_kodu, hata_mesaji,
                           moodle_giris_mesaji, moodle_sql, yol)
from senaryolar._auth import (DURUM_KULLANICISI, YONETICI, moodle_kullanici_id, moodle_yonetici, yeni_bayrak_yaz,
                              yeni_bayraklar, yeni_geri_al)

KIMLIK = 'T-AUTH-04'
U = DURUM_KULLANICISI


def _askida(uid: int) -> str:
    return moodle_sql(f'SELECT suspended FROM m_user WHERE id = {uid}')[0]


def eski(baglam: Baglam) -> list[Gozlem]:
    gozlemler: list[Gozlem] = []
    uid = moodle_kullanici_id(U)
    yonetici = moodle_yonetici(baglam, 'moodle', gozlemler, KIMLIK, '/admin/user.php')
    ozgun = _askida(uid)
    if ozgun != '0':
        raise Bekliyor(f'{U} zaten askıda (suspended={ozgun}); koşul temiz değil', gozlemler)
    try:
        yonetici.durum_degistir(f'/admin/user.php?suspend={uid}')
        simdi = _askida(uid)
        gozlemler.append(Gozlem(KIMLIK, 'moodle', 'hazırlık', YONETICI, 'GET /admin/user.php?suspend=ID&sesskey=…',
                                önce={'suspended': ozgun}, sonra={'suspended': simdi}))
        if simdi != '1':
            raise Bekliyor(f'{U} askıya alınamadı', gozlemler)
        istemci = baglam.moodle()
        istemci.kullanici = U
        yanit = istemci.giris_dene(baglam.parola('moodle', U))
        gozlemler.append(Gozlem(KIMLIK, 'moodle', 'ret', U, 'POST /login/index.php (askıda, doğru parola)',
                                http=yanit.kod, son_http=yanit.kod, son_url=yol(yanit.url),
                                mesaj=moodle_giris_mesaji(yanit.govde),
                                korunan_içerik_döndü='/login/' not in yanit.url))
    finally:
        yonetici.durum_degistir(f'/admin/user.php?unsuspend={uid}')
        sonra = _askida(uid)
        gozlemler.append(Gozlem(KIMLIK, 'moodle', 'geri alma', YONETICI,
                                'GET /admin/user.php?unsuspend=ID&sesskey=…', önce={'suspended': ozgun},
                                sonra={'suspended': sonra}, değişmedi=sonra == ozgun))
        if sonra != ozgun:
            raise RuntimeError(f'{U} Moodle askısı geri alınamadı; elle geri alın (README)')
    return gozlemler


def yeni(baglam: Baglam) -> list[Gozlem]:
    gozlemler: list[Gozlem] = []
    ozgun = yeni_bayraklar(U)
    if ozgun['Suspended'] != 'f':
        raise Bekliyor(f'{U} yeni sistemde zaten askıda', gozlemler)
    try:
        simdi = yeni_bayrak_yaz(U, {'Suspended': 't'})
        gozlemler.append(Gozlem(KIMLIK, 'yeni', 'hazırlık', '—', 'AspNetUsers.Suspended = true (test veritabanı)',
                                önce=ozgun, sonra=simdi))
        istemci = baglam.yeni()
        istemci.kullanici = U
        yanit = istemci.giris_dene(baglam.parola('yeni', U))
        gozlemler.append(Gozlem(KIMLIK, 'yeni', 'ret', U, 'POST /api/v1/auth/login (askıda, doğru parola)',
                                http=yanit.kod, son_http=yanit.kod, son_url='/api/v1/auth/login',
                                mesaj=hata_mesaji(yanit), hata_kodu=hata_kodu(yanit),
                                korunan_içerik_döndü=yanit.kod == 200))
    finally:
        yeni_geri_al(KIMLIK, U, ozgun, gozlemler)
    return gozlemler


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='AUTH-FR-04', sinif='K',
    baslangic='Ortak örnek veri; `ogrenci10` askıya alınır (Moodle: `yonetici1` web arayüzünden; yeni sistem: '
              'test veritabanında bayrak), doğru parolayla giriş denenir, sonra askı kaldırılır.',
    beklenen='Giriş reddedilir; mesaj askıyı açığa vurmaz.',
    eski=eski, yeni=yeni, karar=beklenen_karari({'invalid_credentials'}))
