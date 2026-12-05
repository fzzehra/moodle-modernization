"""T-AUTH-09 / AUTH-FR-09 (K): zorunlu parola değişikliği uygulanır.

Kullanıcı durumu senaryosu (README): yalnızca `ogrenci10` değişir, parola değiştirilmez.
Moodle: `yonetici1` `user/editadvanced.php` formunda "Force password change" kutusunu işaretler; `ogrenci10`
girişte parola sayfasına gönderilir ve ders sayfası da oraya yönlendirir. finally'de kutu kaldırılır. Tercih
ve kullanıcı kaydının anlık görüntüsü salt okunur SELECT ile önce/sonra karşılaştırılır.
Yeni sistem: `RequirePasswordChange` test veritabanında kurulur; giriş `requiresPasswordChange=true` döner,
korunan istek `403 password_change_required` alır; bayrak özgün değere geri yazılır.
"""
from __future__ import annotations

from karsilastirma import (AYNI, FARK, Baglam, Bekliyor, Gozlem, Senaryo, beklenen_karari, hata_kodu,
                           hata_mesaji, moodle_giris_mesaji, moodle_sql, yol)
from senaryolar._auth import (DURUM_KULLANICISI, YONETICI, moodle_kullanici_id, moodle_yonetici, yeni_bayrak_yaz,
                              yeni_bayraklar, yeni_ders_id, yeni_geri_al)

KIMLIK = 'T-AUTH-09'
U = DURUM_KULLANICISI
TERCIH = 'preference_auth_forcepasswordchange'
MOODLE_DERS_ID = 2
ANLIK_SUTUNLAR = ('username', 'auth', 'suspended', 'firstname', 'lastname', 'email', 'idnumber', 'institution',
                  'department', 'city', 'country', 'lang', 'timezone', 'maildisplay', 'description', 'password')


def _tercih(uid: int) -> str:
    satir = moodle_sql("SELECT value FROM m_user_preferences "
                       f"WHERE userid = {uid} AND name = 'auth_forcepasswordchange'")
    return satir[0] if satir else ''


def _anlik(uid: int) -> str:
    # Parola özeti çıktıya yazılmaz: yalnızca md5'i karşılaştırılır.
    ifade = " || '|' || ".join(f"md5(coalesce({s}::text, ''))" if s in ('password', 'description')
                               else f"coalesce({s}::text, '')" for s in ANLIK_SUTUNLAR)
    return moodle_sql(f'SELECT {ifade} FROM m_user WHERE id = {uid}')[0]


def eski(baglam: Baglam) -> list[Gozlem]:
    gozlemler: list[Gozlem] = []
    uid = moodle_kullanici_id(U)
    form = f'/user/editadvanced.php?id={uid}&course=1'
    yonetici = moodle_yonetici(baglam, 'moodle', gozlemler, KIMLIK, form)
    ozgun_tercih, ozgun_kayit = _tercih(uid), _anlik(uid)
    if ozgun_tercih not in ('', '0'):
        raise Bekliyor(f'{U} için zorunlu parola değişikliği zaten açık', gozlemler)
    try:
        yonetici.form_gonder(form, {TERCIH: True})
        tercih = _tercih(uid)
        gozlemler.append(Gozlem(KIMLIK, 'moodle', 'hazırlık', YONETICI, f'POST {form.split("?")[0]} ({TERCIH}=1)',
                                önce={'tercih': ozgun_tercih}, sonra={'tercih': tercih},
                                değişmedi=_anlik(uid) == ozgun_kayit))
        if tercih != '1':
            raise Bekliyor('Moodle tercihi kurulamadı', gozlemler)
        istemci = baglam.moodle()
        istemci.kullanici = U
        yanit = istemci.giris_dene(baglam.parola('moodle', U))
        gozlemler.append(Gozlem(KIMLIK, 'moodle', 'yönlendirme', U, 'POST /login/index.php (doğru parola)',
                                http=yanit.kod, son_http=yanit.kod, son_url=yol(yanit.url),
                                mesaj=moodle_giris_mesaji(yanit.govde),
                                sonra={'parola_değişikliği_istendi': '/login/change_password.php' in yanit.url}))
        y = f'/course/view.php?id={MOODLE_DERS_ID}'
        ders = istemci.get(y)
        gozlemler.append(Gozlem(KIMLIK, 'moodle', 'ret', U, f'GET {y} (parola değiştirilmeden)', http=ders.kod,
                                yönlendirme=yol(ders.konum), son_http=ders.kod, son_url=y,
                                korunan_içerik_döndü='course-content' in ders.govde))
    finally:
        hata = None
        try:
            yonetici.form_gonder(form, {TERCIH: False})
        except ValueError as e:
            hata = str(e)
        tercih, kayit = _tercih(uid), _anlik(uid)
        geri = tercih in ('', '0') and kayit == ozgun_kayit
        gozlemler.append(Gozlem(KIMLIK, 'moodle', 'geri alma', YONETICI, f'POST {form.split("?")[0]} ({TERCIH}=0)',
                                önce={'tercih': ozgun_tercih}, sonra={'tercih': tercih}, mesaj=hata,
                                değişmedi=geri))
        if not geri:
            raise RuntimeError(f'{U} Moodle zorunlu parola tercihi veya kullanıcı kaydı özgün hâline dönmedi; '
                               'elle geri alın (README)')
    return gozlemler


def yeni(baglam: Baglam) -> list[Gozlem]:
    gozlemler: list[Gozlem] = []
    ogretmen = baglam.yeni('ogretmen1')
    ders_id = yeni_ders_id(ogretmen, 'SENG101')
    ozgun = yeni_bayraklar(U)
    if ozgun['RequirePasswordChange'] != 'f':
        raise Bekliyor(f'{U} için zorunlu parola değişikliği zaten açık', gozlemler)
    try:
        simdi = yeni_bayrak_yaz(U, {'RequirePasswordChange': 't'})
        gozlemler.append(Gozlem(KIMLIK, 'yeni', 'hazırlık', '—', 'AspNetUsers.RequirePasswordChange = true',
                                önce=ozgun, sonra=simdi))
        istemci = baglam.yeni()
        istemci.kullanici = U
        yanit = istemci.giris_dene(baglam.parola('yeni', U))
        icerik = yanit.json() or {}
        gozlemler.append(Gozlem(KIMLIK, 'yeni', 'yönlendirme', U, 'POST /api/v1/auth/login (doğru parola)',
                                http=yanit.kod, son_http=yanit.kod, son_url='/api/v1/auth/login',
                                hata_kodu=hata_kodu(yanit),
                                sonra={'parola_değişikliği_istendi': icerik.get('requiresPasswordChange') is True}))
        y = f'/api/v1/courses/{ders_id}'
        ders = istemci.istek('GET', y)
        gozlemler.append(Gozlem(KIMLIK, 'yeni', 'ret', U, f'GET {y} (parola değiştirilmeden)', http=ders.kod,
                                son_http=ders.kod, son_url=y, mesaj=hata_mesaji(ders), hata_kodu=hata_kodu(ders),
                                korunan_içerik_döndü=200 <= ders.kod < 300))
    finally:
        yeni_geri_al(KIMLIK, U, ozgun, gozlemler)
    return gozlemler


_ret = beklenen_karari({'password_change_required'})


def karar(eski_g: list[Gozlem], yeni_g: list[Gozlem]) -> tuple[str, str]:
    durum, aciklama = _ret(eski_g, yeni_g)
    istendi = {g.sistem: bool((g.sonra or {}).get('parola_değişikliği_istendi'))
               for g in eski_g + yeni_g if g.tür == 'yönlendirme'}
    if durum == AYNI and not all(istendi.get(s) for s in ('moodle', 'yeni')):
        return FARK, f'Korunan istek reddedildi ama girişte parola değişikliği istenmedi: {istendi}.'
    if durum == AYNI:
        return AYNI, ('İki sistem de girişte parola değişikliği istedi ve değişiklik yapılmadan korunan '
                      'isteği reddetti; bayraklar geri alındı.')
    return durum, aciklama


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='AUTH-FR-09', sinif='K',
    baslangic='Ortak örnek veri; `ogrenci10` için zorunlu parola değişikliği açılır (Moodle: `yonetici1` web '
              'arayüzünden; yeni sistem: test veritabanında bayrak), giriş yapılır, ders açılmaya çalışılır, '
              'parola değiştirilmeden bayrak geri alınır.',
    beklenen='Girişte parola değiştirme istenir; değişiklik yapılmadan korunan sayfa açılmaz.',
    eski=eski, yeni=yeni, karar=karar)
