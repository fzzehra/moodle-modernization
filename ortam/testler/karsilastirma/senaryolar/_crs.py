"""CRS karşılaştırma senaryolarının (T-CRS-01–07) ortak yardımcıları.

T-CRS senaryolarının hepsi Moodle'a yazar (ders oluşturma, güncelleme, silme, kayıt ekleme, kayıt durumu
güncelleme, kayıt silme). README kuralı gereği yalnızca izole bir Moodle kopyasında çalışır:
`izole_kopya_dogrula` (GRD ile ortak) paylaşılan kurulumu (8000, moodle-docker-*) reddeder,
`MOODLE_IZOLE_KOPYA=1` beyanını ve web konteynerinin `MOODLE_URL` portunu yayınladığını ister.

Ortak örnek veriye dokunulmaz: her senaryo `TCRS` önekli geçici bir ders oluşturur, işlemini bu derste yapar
ve `finally` içinde dersi siler. Silme, geri alma kaydı olarak eklenir ve salt okunur SELECT ile doğrulanır.
İki sistemde de işlemleri `yonetici1` (örnek verinin manager kullanıcısı) yapar: Moodle'da web arayüzünün
formlarıyla, yeni sistemde `/api/v1` uçlarıyla. Kayıt öğrencisi `ogrenci6`'dır.
"""
from __future__ import annotations

import re
from typing import Any
from urllib.parse import urlencode
from urllib.request import Request

import karsilastirma as k
from karsilastirma import Bekliyor, Gozlem, etiketsiz, form_hatasi, form_verisi, hata_kodu, hata_mesaji, moodle_sql, yeni_sql
from senaryolar._grd import izole_kopya_dogrula

YONETICI = 'yonetici1'
OGRENCI = 'ogrenci6'
KATEGORI_MOODLE = 'SENG'  # m_course_categories.idnumber
KATEGORI_YENI = 'Yazılım Mühendisliği'


def _tek(satirlar: list[str]) -> str | None:
    return satirlar[0] if satirlar else None


# ---------------------------------------------------------------- Moodle (salt okunur durum)

def m_kategori() -> int:
    deger = _tek(moodle_sql(f"SELECT id FROM m_course_categories WHERE idnumber='{KATEGORI_MOODLE}'"))
    if deger is None:
        raise Bekliyor('Moodle\'da SENG kategorisi yok; örnek veri yüklü mü?')
    return int(deger)


def m_ders(kisa_ad: str) -> dict[str, Any] | None:
    satir = _tek(moodle_sql(
        "SELECT c.id, c.category, cc.idnumber, c.fullname, c.shortname FROM m_course c "
        f"JOIN m_course_categories cc ON cc.id=c.category WHERE c.shortname='{kisa_ad}'"))
    if satir is None:
        return None
    id_, kat, kat_kod, tam, kisa = satir.split('|')
    return {'id': int(id_), 'kategori': kat_kod, 'tam_ad': tam, 'kısa_ad': kisa}


def m_ders_sayisi(kisa_ad: str | None = None) -> int:
    kosul = f" WHERE shortname='{kisa_ad}'" if kisa_ad else ''
    return int(moodle_sql(f'SELECT count(*) FROM m_course{kosul}')[0])


def m_kullanici(kullanici: str) -> int:
    return int(moodle_sql(f"SELECT id FROM m_user WHERE username='{kullanici}'")[0])


def m_kayit(ders_id: int, kullanici: str) -> dict[str, Any] | None:
    """Kullanıcının dersteki kaydı: yöntem, durum (0 etkin, 1 askıda) ve ders bağlamındaki roller."""
    satir = _tek(moodle_sql(
        "SELECT ue.id, e.enrol, ue.status FROM m_user_enrolments ue JOIN m_enrol e ON e.id=ue.enrolid "
        f"JOIN m_user u ON u.id=ue.userid WHERE e.courseid={ders_id} AND u.username='{kullanici}'"))
    roller = moodle_sql(
        "SELECT r.shortname FROM m_role_assignments ra JOIN m_role r ON r.id=ra.roleid "
        "JOIN m_context cx ON cx.id=ra.contextid JOIN m_user u ON u.id=ra.userid "
        f"WHERE cx.contextlevel=50 AND cx.instanceid={ders_id} AND u.username='{kullanici}' ORDER BY 1")
    if satir is None:
        return {'kayıt': None, 'roller': roller} if roller else None
    ue, yontem, durum = satir.split('|')
    return {'kayıt': int(ue), 'yöntem': yontem, 'durum': 'askıda' if durum == '1' else 'etkin', 'roller': roller}


def m_ders_izleri(ders_id: int) -> dict[str, int]:
    """Silinen dersten kalan satırlar: ders, kayıt yöntemi, kullanıcı kaydı ve ders bağlamı."""
    return {
        'm_course': int(moodle_sql(f'SELECT count(*) FROM m_course WHERE id={ders_id}')[0]),
        'm_enrol': int(moodle_sql(f'SELECT count(*) FROM m_enrol WHERE courseid={ders_id}')[0]),
        'm_user_enrolments': int(moodle_sql(
            f'SELECT count(*) FROM m_user_enrolments ue JOIN m_enrol e ON e.id=ue.enrolid WHERE e.courseid={ders_id}')[0]),
        'm_context': int(moodle_sql(
            f'SELECT count(*) FROM m_context WHERE contextlevel=50 AND instanceid={ders_id}')[0]),
    }


# ---------------------------------------------------------------- Moodle (arayüzle yazma)

def m_form_gonder(istemci, yol_: str, degisiklikler: dict[str, Any], gonder: str,
                  secimler: dict[str, str] | None = None):
    """Formu açar, tarayıcı gibi doldurup `gonder` düğmesiyle gönderir. `secimler` select alanlarının
    değerini değiştirir (form_verisi select değişikliğini desteklemez). Yanıt ve form hatası döner."""
    sayfa = istemci.get(yol_, takip=True)
    if sayfa.kod != 200:
        raise Bekliyor(f'Moodle formu açılamadı: {yol_} (HTTP {sayfa.kod})')
    hedef, ciftler = form_verisi(sayfa.govde, degisiklikler, gonder=gonder)
    if secimler:
        ciftler = [(ad, secimler.get(ad, deger)) for ad, deger in ciftler]
    yanit = istemci._ac(Request(hedef or (istemci.temel + yol_), data=urlencode(ciftler).encode()), takip=True)
    return yanit, alan_hatasi(yanit.govde) or form_hatasi(yanit.govde)


def alan_hatasi(govde: str) -> str | None:
    """mform her alan için boş bir `invalid-feedback` kutusu basar; `form_hatasi` ilkini (çoğu zaman boş)
    okur. Burada içi dolu ilk alan hatası alınır (ör. "Short name is already used for another course")."""
    for m in re.finditer(r'<div[^>]*class="[^"]*invalid-feedback[^"]*"[^>]*>(.*?)</div>', govde, re.S):
        metin = etiketsiz(m.group(1))
        if metin:
            return metin[:300]
    return None


def m_ders_olustur(istemci, tam_ad: str, kisa_ad: str):
    return m_form_gonder(istemci, f'/course/edit.php?category={m_kategori()}&returnto=catmanage',
                         {'fullname': tam_ad, 'shortname': kisa_ad}, gonder='saveandreturn')


def m_ders_guncelle(istemci, ders_id: int, tam_ad: str):
    return m_form_gonder(istemci, f'/course/edit.php?id={ders_id}', {'fullname': tam_ad}, gonder='saveanddisplay')


def m_ders_sil(istemci, ders_id: int):
    """course/delete.php onay sayfasındaki karma ve sesskey ile silme (Moodle'ın kendi onay akışı)."""
    onay = istemci.get(f'/course/delete.php?id={ders_id}', takip=True)
    karma = re.search(r'name="delete" value="([0-9a-f]{32})"', onay.govde)
    if not karma:
        raise RuntimeError(f'Moodle ders silme onayı bulunamadı (id={ders_id}, HTTP {onay.kod})')
    return istemci.get(f'/course/delete.php?id={ders_id}&delete={karma.group(1)}&sesskey={istemci.sesskey()}',
                       takip=True)


def m_kaydet(istemci, ders_id: int, kullanici: str, rol: str = 'student'):
    """enrol/manual/manage.php: ders yöneticisinin elle kayıt sayfası (JavaScript'siz form)."""
    enrol_id = _tek(moodle_sql(f"SELECT id FROM m_enrol WHERE courseid={ders_id} AND enrol='manual'"))
    rol_id = _tek(moodle_sql(f"SELECT id FROM m_role WHERE shortname='{rol}'"))
    if enrol_id is None or rol_id is None:
        raise Bekliyor(f'Moodle dersinde elle kayıt yöntemi veya {rol} rolü yok')
    veri = urlencode({'sesskey': istemci.sesskey(f'/enrol/manual/manage.php?enrolid={enrol_id}'),
                      'addselect[]': m_kullanici(kullanici), 'add': 'Add', 'roleid': rol_id,
                      'extendperiod': 0, 'extendbase': 3}).encode()
    return istemci._ac(Request(f'{istemci.temel}/enrol/manual/manage.php?enrolid={enrol_id}', data=veri), takip=True)


def m_kayit_durumu(istemci, ue_id: int, askida: bool):
    return m_form_gonder(istemci, f'/enrol/editenrolment.php?ue={ue_id}', {}, gonder='submitbutton',
                         secimler={'status': '1' if askida else '0'})


def m_kaydi_sil(istemci, ue_id: int, ders_id: int):
    return istemci.get(f'/enrol/unenroluser.php?ue={ue_id}&confirm=1&sesskey={istemci.sesskey(f"/user/index.php?id={ders_id}")}',
                       takip=True)


def m_hazirla(baglam, kimlik: str, kisa_ad: str, tam_ad: str) -> tuple[Any, dict[str, Any], list[Gozlem]]:
    """İzole kopyayı doğrular, geçici dersi oluşturur. (istemci, ders, hazırlık gözlemleri)"""
    izole_kopya_dogrula()
    if m_ders(kisa_ad) is not None:
        raise Bekliyor(f'Moodle kopyasında {kisa_ad} zaten var (önceki koşudan kalmış olabilir)')
    istemci = baglam.moodle(YONETICI)
    yanit, hata = m_ders_olustur(istemci, tam_ad, kisa_ad)
    ders = m_ders(kisa_ad)
    if ders is None:
        raise Bekliyor(f'Moodle geçici ders oluşturulamadı: {hata or yanit.kod}')
    return istemci, ders, [Gozlem(kimlik, 'moodle', 'hazırlık', YONETICI, f'geçici ders {kisa_ad} oluşturuldu',
                                  http=yanit.kod, sonra=ders)]


def m_temizle(istemci, kimlik: str, kisa_ad: str) -> Gozlem:
    """Geçici dersi siler ve hiçbir izinin kalmadığını doğrular."""
    ders = m_ders(kisa_ad)
    if ders is None:
        return Gozlem(kimlik, 'moodle', 'geri alma', YONETICI, f'{kisa_ad} zaten yok', değişmedi=True)
    m_ders_sil(istemci, ders['id'])
    izler = m_ders_izleri(ders['id'])
    if any(izler.values()):
        raise RuntimeError(f'{kimlik} Moodle geçici ders silinemedi: {izler}')
    return Gozlem(kimlik, 'moodle', 'geri alma', YONETICI, f'geçici ders {kisa_ad} silindi', sonra=izler,
                  değişmedi=True)


# ---------------------------------------------------------------- yeni sistem

def y_kategori(istemci) -> int:
    for kat in istemci.istek('GET', '/api/v1/categories').json() or []:
        if kat.get('name') == KATEGORI_YENI:
            return kat['id']
    raise Bekliyor('Yeni sistemde Yazılım Mühendisliği kategorisi yok; SEED_SAMPLE_DATA=true mi?')


def y_ders(istemci, kisa_ad: str) -> dict[str, Any] | None:
    for d in istemci.istek('GET', '/api/v1/courses').json() or []:
        if isinstance(d, dict) and d.get('shortName') == kisa_ad:
            return d
    return None


def y_ders_sayisi(kisa_ad: str | None = None) -> int:
    kosul = f""" WHERE "ShortName"='{kisa_ad}'""" if kisa_ad else ''
    return int(yeni_sql(f'SELECT count(*) FROM crs_courses{kosul}')[0])


def y_kullanici(kullanici: str) -> int:
    return int(yeni_sql(f"""SELECT "Id" FROM "AspNetUsers" WHERE "UserName"='{kullanici}'""")[0])


def y_kayit(ders_id: int, kullanici: str) -> dict[str, Any] | None:
    satir = _tek(yeni_sql(
        f"""SELECT e."Id", e."Role", e."Suspended" FROM crs_enrolments e JOIN "AspNetUsers" u ON u."Id"=e."UserId" """
        f"""WHERE e."CourseId"={ders_id} AND u."UserName"='{kullanici}'"""))
    if satir is None:
        return None
    id_, rol, askida = satir.split('|')
    return {'kayıt': int(id_), 'yöntem': 'manual (tek örtük yöntem)', 'durum': 'askıda' if askida == 't' else 'etkin',
            'roller': [rol.lower()]}


def y_ders_izleri(ders_id: int) -> dict[str, int]:
    return {
        'crs_courses': int(yeni_sql(f'SELECT count(*) FROM crs_courses WHERE "Id"={ders_id}')[0]),
        'crs_enrolments': int(yeni_sql(f'SELECT count(*) FROM crs_enrolments WHERE "CourseId"={ders_id}')[0]),
        'crs_sections': int(yeni_sql(f'SELECT count(*) FROM crs_sections WHERE "CourseId"={ders_id}')[0]),
    }


def y_ders_olustur(istemci, tam_ad: str, kisa_ad: str):
    return istemci.istek('POST', '/api/v1/courses',
                         {'categoryId': y_kategori(istemci), 'fullName': tam_ad, 'shortName': kisa_ad})


def y_ders_sil(istemci, ders_id: int):
    """DELETE /courses/{id}: arka plan silme kapalıysa 204; açıksa 202 ve iş tamamlanana kadar beklenir."""
    import time
    yanit = istemci.istek('DELETE', f'/api/v1/courses/{ders_id}')
    if yanit.kod == 202:
        is_ = yanit.json() or {}
        for _ in range(30):
            durum = istemci.istek('GET', f"/api/v1/courses/deletion-jobs/{is_.get('id')}").json() or {}
            if str(durum.get('status', '')).lower() in ('completed', 'succeeded', 'done'):
                break
            time.sleep(1)
    return yanit


def y_hazirla(baglam, kimlik: str, kisa_ad: str, tam_ad: str) -> tuple[Any, dict[str, Any], list[Gozlem]]:
    istemci = baglam.yeni(YONETICI)
    if y_ders(istemci, kisa_ad) is not None:
        raise Bekliyor(f'Yeni sistemde {kisa_ad} zaten var (önceki koşudan kalmış olabilir)')
    yanit = y_ders_olustur(istemci, tam_ad, kisa_ad)
    ders = y_ders(istemci, kisa_ad)
    if yanit.kod != 201 or ders is None:
        raise Bekliyor(f'Yeni sistemde geçici ders oluşturulamadı: HTTP {yanit.kod} {hata_kodu(yanit)}')
    return istemci, ders, [Gozlem(kimlik, 'yeni', 'hazırlık', YONETICI, f'geçici ders {kisa_ad} oluşturuldu',
                                  http=yanit.kod, sonra=ders)]


def y_temizle(istemci, kimlik: str, kisa_ad: str) -> Gozlem:
    ders = y_ders(istemci, kisa_ad)
    if ders is None:
        return Gozlem(kimlik, 'yeni', 'geri alma', YONETICI, f'{kisa_ad} zaten yok', değişmedi=True)
    y_ders_sil(istemci, ders['id'])
    izler = y_ders_izleri(ders['id'])
    if any(izler.values()):
        raise RuntimeError(f'{kimlik} yeni sistem geçici ders silinemedi: {izler}')
    return Gozlem(kimlik, 'yeni', 'geri alma', YONETICI, f'geçici ders {kisa_ad} silindi', sonra=izler,
                  değişmedi=True)


def y_hata(yanit) -> tuple[str | None, str | None]:
    return hata_kodu(yanit), hata_mesaji(yanit)


def kabul_karari(aciklama_ayni: str):
    """Kabul senaryoları: iki sistemde de `kabul` gözlemleri beklenen sonuca uymalı (korunan_içerik_döndü
    burada "beklenen veri durumu doğrulandı" anlamında kullanılır)."""
    def karar(eski: list[Gozlem], yeni: list[Gozlem]) -> tuple[str, str]:
        e = [g for g in eski if g.tür in ('kabul', 'ret')]
        y = [g for g in yeni if g.tür in ('kabul', 'ret')]
        if not e or not y:
            return k.BEKLIYOR, 'Gözlem eksik.'
        e_ok = all(g.korunan_içerik_döndü if g.tür == 'kabul' else (g.değişmedi and not g.korunan_içerik_döndü)
                   for g in e)
        y_ok = all(g.korunan_içerik_döndü if g.tür == 'kabul' else (g.değişmedi and not g.korunan_içerik_döndü)
                   for g in y)
        if e_ok and y_ok:
            return k.AYNI, aciklama_ayni
        if not e_ok and y_ok:
            return k.DUZELDI, 'Moodle beklenen sonucu vermedi, yeni sistem verdi.'
        if e_ok and not y_ok:
            return k.FARK, 'Yeni sistem beklenen sonucu vermedi (ayrıntı kayıtta).'
        return k.FARK, 'İki sistem de beklenen sonucu vermedi (ayrıntı kayıtta).'
    return karar
