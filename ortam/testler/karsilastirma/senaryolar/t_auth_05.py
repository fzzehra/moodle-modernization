"""T-AUTH-05 / AUTH-FR-05 (K): yanlış parolayla giriş reddedilir ve başarısız deneme kaydedilir.

Kayıt, Moodle'da `m_logstore_standard_log` (`user_login_failed`), yeni sistemde `auth_security_events`
(`LoginFailed`) satır sayısının önce/sonra salt okunur karşılaştırmasıyla ölçülür. Sonda doğru parolayla giriş
yapılır; iki sistem de başarısız deneme sayacını böylece sıfırlar.
"""
from __future__ import annotations

from karsilastirma import (AYNI, FARK, Baglam, Gozlem, Senaryo, beklenen_karari, hata_kodu, hata_mesaji,
                           moodle_giris_mesaji, moodle_sql, yeni_sql, yol)
from senaryolar._auth import DURUM_KULLANICISI, moodle_kullanici_id, yeni_bayraklar

KIMLIK = 'T-AUTH-05'
U = DURUM_KULLANICISI
YANLIS = 'yanlis-parola-T-AUTH-05'


def _moodle_kayit() -> int:
    # Moodle bu olayı userid=0 ile yazar; denenen kullanıcı adı `other` JSON'undadır.
    return int(moodle_sql("SELECT count(*) FROM m_logstore_standard_log "
                          "WHERE eventname = '\\core\\event\\user_login_failed' "
                          f"AND other LIKE '%\"username\":\"{U}\"%'")[0])


def _yeni_kayit() -> int:
    return int(yeni_sql('SELECT count(*) FROM auth_security_events '
                        f'WHERE "AttemptedUsername" = \'{U}\' AND "EventType" = \'LoginFailed\';')[0])


def eski(baglam: Baglam) -> list[Gozlem]:
    moodle_kullanici_id(U)  # kullanıcı var mı
    once = _moodle_kayit()
    istemci = baglam.moodle()
    istemci.kullanici = U
    yanit = istemci.giris_dene(YANLIS)
    sonra = _moodle_kayit()
    gozlemler = [
        Gozlem(KIMLIK, 'moodle', 'ret', U, 'POST /login/index.php (yanlış parola)', http=yanit.kod,
               son_http=yanit.kod, son_url=yol(yanit.url), mesaj=moodle_giris_mesaji(yanit.govde),
               korunan_içerik_döndü='/login/' not in yanit.url),
        Gozlem(KIMLIK, 'moodle', 'kayıt', '—', 'm_logstore_standard_log user_login_failed sayısı (salt okunur)',
               önce=once, sonra=sonra)]
    duzelt = baglam.moodle()
    duzelt.kullanici = U
    son = duzelt.giris_dene(baglam.parola('moodle', U))
    gozlemler.append(Gozlem(KIMLIK, 'moodle', 'geri alma', U, 'POST /login/index.php (doğru parola, sayaç sıfırlanır)',
                            http=son.kod, son_url=yol(son.url)))
    return gozlemler


def yeni(baglam: Baglam) -> list[Gozlem]:
    once = _yeni_kayit()
    istemci = baglam.yeni()
    istemci.kullanici = U
    yanit = istemci.giris_dene(YANLIS)
    sonra = _yeni_kayit()
    gozlemler = [
        Gozlem(KIMLIK, 'yeni', 'ret', U, 'POST /api/v1/auth/login (yanlış parola)', http=yanit.kod,
               son_http=yanit.kod, son_url='/api/v1/auth/login', mesaj=hata_mesaji(yanit),
               hata_kodu=hata_kodu(yanit), korunan_içerik_döndü=yanit.kod == 200),
        Gozlem(KIMLIK, 'yeni', 'kayıt', '—', 'auth_security_events LoginFailed sayısı (salt okunur)',
               önce=once, sonra=sonra)]
    duzelt = baglam.yeni()
    duzelt.kullanici = U
    son = duzelt.giris_dene(baglam.parola('yeni', U))
    gozlemler.append(Gozlem(KIMLIK, 'yeni', 'geri alma', U, 'POST /api/v1/auth/login (doğru parola, sayaç sıfırlanır)',
                            http=son.kod, sonra={'AccessFailedCount': yeni_bayraklar(U)['AccessFailedCount']}))
    return gozlemler


_ret = beklenen_karari({'invalid_credentials'})


def karar(eski_g: list[Gozlem], yeni_g: list[Gozlem]) -> tuple[str, str]:
    durum, aciklama = _ret(eski_g, yeni_g)
    kayit = {g.sistem: g for g in eski_g + yeni_g if g.tür == 'kayıt'}
    eksik = [s for s, g in kayit.items() if not (isinstance(g.sonra, int) and g.sonra == g.önce + 1)]
    if durum == AYNI and eksik:
        return FARK, f'Giriş iki sistemde reddedildi ama başarısız deneme kaydı tek artmadı: {", ".join(eksik)}.'
    if durum == AYNI:
        return AYNI, 'İki sistem de reddetti ve başarısız denemeyi birer kayıtla günlüğe yazdı.'
    return durum, aciklama


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='AUTH-FR-05', sinif='K',
    baslangic='Ortak örnek veri; `ogrenci10` yanlış parolayla giriş dener; sonra doğru parolayla giriş yapılır.',
    beklenen='Giriş reddedilir; başarısız deneme günlüğe bir kayıt olarak yazılır.',
    eski=eski, yeni=yeni, karar=karar)
