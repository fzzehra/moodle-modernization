"""ADV K sınıfı karşılaştırma senaryolarının (T-ADV-06, T-ADV-06-TF, T-ADV-BR01, T-ADV-BR02, T-ADV-BR04) ortak yardımcıları.

Hepsi Moodle'a yazar (geçici ders, self-enrolment örneği ayarı, kayıt). README kuralı gereği yalnızca izole bir Moodle
kopyasında çalışır: `m_hazirla` → `izole_kopya_dogrula` paylaşılan kurulumu (8000, moodle-docker-*) reddeder.

Ortak örnek veriye dokunulmaz: her senaryo `TADV` önekli geçici dersler oluşturur ve `finally` içinde siler (`_crs`).
Eşdeğer koşullar:
- Moodle "öğrencinin kendi kaydı" = self-enrolment (`enrol/index.php?action=enrol`, Moodle 5.3'te tek düğmeli GET formu);
  yeni sistem karşılığı öğrencinin kayıt talebi (`POST /courses/{id}/enrollment-requests`, danışman onayı kapalı ders:
  otomatik onay ve CRS kaydı).
- Moodle kontenjanı = self örneğinin `customint3` alanı (yönetici `enrol/editinstance.php` formuyla); yeni sistem
  karşılığı `PUT /courses/{id}/advising-settings` (`maxActiveStudents`).
- Moodle elle kayıt = `enrol/manual/manage.php`; yeni sistem karşılığı `POST /courses/{id}/enrolments`.

Gözlem türleri: `kabul`/`ret` karara girer (`korunan_içerik_döndü` = beklenen veri durumu doğrulandı). `fark` türü,
bilinçli tasarım farkını ölçen adımdır: iki sistemde aynı girdi verilir, gözlenen sonuç `sonra['sonuç']`'ta kaydedilir;
karar fonksiyonu eşdeğer koşullu sonucu bozmadan bu adımları ayrıca raporlar.
"""
from __future__ import annotations

import re
import time
from typing import Any
from urllib.parse import urlencode
from urllib.request import Request

import karsilastirma as k
from karsilastirma import Bekliyor, Gozlem, etiketsiz, moodle_sql, yeni_sql
from senaryolar import _crs as c

MOODLE_ROL = {'Student': 'student', 'EditingTeacher': 'editingteacher', 'Teacher': 'teacher'}
FARK = 'fark'


def _tek(satirlar: list[str]) -> str | None:
    return satirlar[0] if satirlar else None


def simdi_epoch() -> float:
    return time.time()


# ---------------------------------------------------------------- Moodle: salt okunur durum

def m_kayitlar(ders_id: int, kullanici: str) -> list[dict[str, Any]]:
    """Kullanıcının dersteki bütün kayıtları (her kayıt yöntemi örneği ayrı satır), kaydı yapan ve zaman."""
    satirlar = moodle_sql(
        "SELECT ue.id, e.enrol, ue.status, coalesce(m.username, ue.modifierid::text), ue.timecreated "
        "FROM m_user_enrolments ue JOIN m_enrol e ON e.id=ue.enrolid JOIN m_user u ON u.id=ue.userid "
        "LEFT JOIN m_user m ON m.id=ue.modifierid "
        f"WHERE e.courseid={ders_id} AND u.username='{kullanici}' ORDER BY ue.id")
    sonuc = []
    for s in satirlar:
        ue, yontem, durum, kaydeden, zaman = s.split('|')
        sonuc.append({'kayıt': int(ue), 'yöntem': yontem, 'durum': 'askıda' if durum == '1' else 'etkin',
                      'kaydeden': kaydeden, 'zaman_epoch': int(zaman)})
    return sonuc


def m_roller(ders_id: int, kullanici: str) -> list[str]:
    return moodle_sql(
        "SELECT r.shortname FROM m_role_assignments ra JOIN m_role r ON r.id=ra.roleid "
        "JOIN m_context cx ON cx.id=ra.contextid JOIN m_user u ON u.id=ra.userid "
        f"WHERE cx.contextlevel=50 AND cx.instanceid={ders_id} AND u.username='{kullanici}' ORDER BY 1")


def m_self_ornegi(ders_id: int) -> dict[str, Any]:
    satir = _tek(moodle_sql(
        f"SELECT id, status, coalesce(customint3,0) FROM m_enrol WHERE courseid={ders_id} AND enrol='self' ORDER BY id"))
    if satir is None:
        raise Bekliyor('Moodle dersinde self-enrolment örneği yok (enrol_self defaultenrol kapalı mı?)')
    id_, durum, sinir = satir.split('|')
    return {'id': int(id_), 'etkin': durum == '0', 'kontenjan': int(sinir)}


def m_uyarilar(govde: str) -> list[str]:
    """Sayfadaki uyarı ve bildirim kutularının metni (boş olanlar atlanır)."""
    metinler = []
    for m in re.finditer(r'<div[^>]*class="[^"]*\b(?:alert|errormessage|notifyproblem|box)\b[^"]*"[^>]*>(.*?)</div>',
                         govde, re.S):
        metin = etiketsiz(m.group(1))
        if metin and metin not in metinler:
            metinler.append(metin[:200])
    return metinler


# ---------------------------------------------------------------- Moodle: arayüzle yazma

def m_kontenjan_ayarla(istemci, ders_id: int, sinir: int) -> dict[str, Any]:
    """Yönetici self örneğini etkinleştirir ve kontenjanı (`customint3`) ayarlar; karşılama e-postası kapalı."""
    ornek = m_self_ornegi(ders_id)
    yanit, hata = c.m_form_gonder(istemci, f"/enrol/editinstance.php?type=self&courseid={ders_id}&id={ornek['id']}",
                                  {'customint3': str(sinir)}, gonder='submitbutton',
                                  secimler={'status': '0', 'customint4': '0'})
    sonra = m_self_ornegi(ders_id)
    if hata or not sonra['etkin'] or sonra['kontenjan'] != sinir:
        raise Bekliyor(f'Moodle self-enrolment örneği ayarlanamadı: {hata or sonra}')
    return sonra


def _sesskey_maskele(adres: str | None) -> str | None:
    """Kanıta oturum anahtarı yazılmaz: yönlendirme olmayan yanıtın adresi istekteki sesskey'i taşır."""
    return re.sub(r'sesskey=\w+', 'sesskey=***', adres) if adres else adres


def m_kendi_kaydi(baglam, kullanici: str, ders_id: int) -> dict[str, Any]:
    """Öğrenci kayıt seçenekleri sayfasını açar ve "Enrol me" ile aynı isteği gönderir (düğme görünmese de;
    düğmenin sayfada olup olmadığı ayrıca kaydedilir). Kayıt/oturum Moodle'ın kendi yan etkisidir."""
    ogr = baglam.moodle(kullanici)
    sayfa = ogr.get(f'/enrol/index.php?id={ders_id}', takip=True)
    dugme = bool(re.search(r'name="action" value="enrol"', sayfa.govde))
    uyari_once = m_uyarilar(sayfa.govde)
    sesskey = re.search(r'"sesskey":"(\w+)"', sayfa.govde)
    if not sesskey:
        raise Bekliyor(f'Moodle kayıt sayfasında sesskey yok ({kullanici})')
    yanit = ogr.get(f'/enrol/index.php?id={ders_id}&action=enrol&sesskey={sesskey.group(1)}', takip=True)
    return {'istemci': ogr, 'sayfa_http': sayfa.kod, 'sayfa_url': _sesskey_maskele(k.yol(sayfa.url)), 'düğme_vardı': dugme,
            'sayfa_uyarıları': uyari_once, 'http': yanit.kod, 'son_url': _sesskey_maskele(k.yol(yanit.url)),
            'uyarılar': m_uyarilar(yanit.govde)}


def m_elle_kayit_dene(istemci, ders_id: int, kullanici: str, rol: str = 'student'):
    """Elle kayıt isteği (enrol/manual/manage.php). Yetkisi olmayan kullanıcı da aynı isteği gönderir: sesskey
    kendi panosundan alınır, yönetim sayfası açılmadan POST edilir. Yanıt döner; sonuç DB'den okunur."""
    enrol_id = _tek(moodle_sql(f"SELECT id FROM m_enrol WHERE courseid={ders_id} AND enrol='manual'"))
    rol_id = _tek(moodle_sql(f"SELECT id FROM m_role WHERE shortname='{rol}'"))
    if enrol_id is None or rol_id is None:
        raise Bekliyor(f'Moodle dersinde elle kayıt yöntemi veya {rol} rolü yok')
    veri = urlencode({'sesskey': istemci.sesskey(), 'addselect[]': c.m_kullanici(kullanici), 'add': 'Add',
                      'roleid': rol_id, 'extendperiod': 0, 'extendbase': 3}).encode()
    return istemci._ac(Request(f'{istemci.temel}/enrol/manual/manage.php?enrolid={enrol_id}', data=veri), takip=True)


def m_ret_bilgisi(yanit) -> tuple[str | None, str | None]:
    """Moodle ret gerekçesi: hata sayfası mesajı ya da yönlendirildiği yol."""
    hedef = k.yol(yanit.url)
    mesaj = k.moodle_mesaji(yanit.govde)
    return mesaj, hedef


# ---------------------------------------------------------------- yeni sistem

def y_kayitlar(ders_id: int, kullanici: str) -> list[dict[str, Any]]:
    satirlar = yeni_sql(
        """SELECT e."Id", e."Role", e."Suspended", coalesce(m."UserName", e."EnrolledBy"::text, '-'), """
        """coalesce(extract(epoch FROM e."EnrolledAt")::bigint::text, '-') FROM crs_enrolments e """
        """JOIN "AspNetUsers" u ON u."Id"=e."UserId" LEFT JOIN "AspNetUsers" m ON m."Id"=e."EnrolledBy" """
        f"""WHERE e."CourseId"={ders_id} AND u."UserName"='{kullanici}' ORDER BY e."Id" """)
    sonuc = []
    for s in satirlar:
        id_, rol, askida, kaydeden, zaman = s.split('|')
        sonuc.append({'kayıt': int(id_), 'rol': rol, 'durum': 'askıda' if askida == 't' else 'etkin',
                      'kaydeden': kaydeden, 'zaman_epoch': int(zaman) if zaman != '-' else None})
    return sonuc


def y_talepler(ders_id: int, kullanici: str) -> list[dict[str, Any]]:
    satirlar = yeni_sql(
        """SELECT r."Id", r."Status" FROM adv_enrolment_requests r JOIN "AspNetUsers" u ON u."Id"=r."StudentUserId" """
        f"""WHERE r."CourseId"={ders_id} AND u."UserName"='{kullanici}' ORDER BY r."Id" """)
    return [{'talep': int(s.split('|')[0]), 'durum': int(s.split('|')[1])} for s in satirlar]


def y_kontenjan_ayarla(istemci, ders_id: int, sinir: int | None) -> dict[str, Any]:
    mevcut = istemci.istek('GET', f'/api/v1/courses/{ders_id}/advising-settings').json() or {}
    yanit = istemci.istek('PUT', f'/api/v1/courses/{ders_id}/advising-settings',
                          {'maxActiveStudents': sinir, 'requiresAdvisorApproval': False,
                           'version': mevcut.get('version', 0)})
    sonra = yanit.json() or {}
    if yanit.kod != 200 or sonra.get('maxActiveStudents') != sinir:
        raise Bekliyor(f'Yeni sistemde kontenjan ayarlanamadı: HTTP {yanit.kod} {k.hata_kodu(yanit)}')
    return sonra


def y_talep(baglam, kullanici: str, ders_id: int) -> dict[str, Any]:
    """Öğrencinin uygunluk görünümü ve kayıt talebi (gövdesiz POST)."""
    ogr = baglam.yeni(kullanici)
    uygunluk = ogr.istek('GET', f'/api/v1/courses/{ders_id}/enrollment-eligibility')
    u = uygunluk.json() or {}
    yanit = ogr.istek('POST', f'/api/v1/courses/{ders_id}/enrollment-requests')
    govde = yanit.json() or {}
    return {'istemci': ogr, 'uygunluk_http': uygunluk.kod, 'canSubmit': u.get('canSubmit'),
            'kontenjan': u.get('capacity'), 'http': yanit.kod, 'hata_kodu': k.hata_kodu(yanit),
            'mesaj': k.hata_mesaji(yanit), 'talep_durumu': (govde.get('request') or {}).get('status')}


def y_elle_kayit_dene(istemci, ders_id: int, kullanici: str, rol: str = 'Student'):
    return istemci.istek('POST', f'/api/v1/courses/{ders_id}/enrolments',
                         {'userId': c.y_kullanici(kullanici), 'role': rol})


def y_adv_izleri(ders_id: int) -> dict[str, int]:
    """Silinen dersten kalan ADV satırları (bilgi amaçlı; talepler U-8 gereği geçmiş olarak kalabilir)."""
    return {
        'adv_course_capacities': int(yeni_sql(f'SELECT count(*) FROM adv_course_capacities WHERE "CourseId"={ders_id}')[0]),
        'adv_enrolment_requests': int(yeni_sql(f'SELECT count(*) FROM adv_enrolment_requests WHERE "CourseId"={ders_id}')[0]),
    }


def y_temizle(istemci, kimlik: str, kisa_ad: str) -> list[Gozlem]:
    ders = c.y_ders(istemci, kisa_ad)
    g = [c.y_temizle(istemci, kimlik, kisa_ad)]
    if ders is not None:
        g.append(Gozlem(kimlik, 'yeni', 'geri alma', c.YONETICI, f'{kisa_ad} sonrası ADV satırları (bilgi)',
                        sonra=y_adv_izleri(ders['id'])))
    return g


# ---------------------------------------------------------------- zaman ve karar

def zaman_uydu(zaman_epoch: int | None, once: float, sonra: float, pay: int = 5) -> bool:
    return zaman_epoch is not None and once - pay <= zaman_epoch <= sonra + pay


def fark_gozlemi(kimlik: str, sistem: str, kullanici: str, islem: str, sonuc: str, **alanlar) -> Gozlem:
    return Gozlem(kimlik, sistem, FARK, kullanici, islem, sonra={'sonuç': sonuc, **alanlar.pop('sonra', {})},
                  **alanlar)


def karar_fonksiyonu(aciklama_ayni: str, fark_aciklamasi: str | None = None):
    """Eşdeğer koşullu kabul/ret gözlemleri `_crs.kabul_karari` ile karar verir. `fark` gözlemleri varsa iki
    sistemin aynı girdide verdiği sonuçlar karşılaştırılır: ayrışma varsa sonuç "Kısmen" olur ve açıklamada
    bilinçli tasarım farkı olarak belirtilir (çekirdek karar Aynı değilse çekirdek karar korunur)."""
    cekirdek = c.kabul_karari(aciklama_ayni)

    def karar(eski: list[Gozlem], yeni: list[Gozlem]) -> tuple[str, str]:
        durum, aciklama = cekirdek(eski, yeni)
        e_f = [g for g in eski if g.tür == FARK]
        y_f = [g for g in yeni if g.tür == FARK]
        if not e_f and not y_f:
            return durum, aciklama
        ayrisan = [(a.işlem, (a.sonra or {}).get('sonuç'), (b.sonra or {}).get('sonuç'))
                   for a, b in zip(e_f, y_f) if (a.sonra or {}).get('sonuç') != (b.sonra or {}).get('sonuç')]
        if len(e_f) != len(y_f):
            return k.BEKLIYOR, 'Tasarım farkı adımları iki sistemde eşleşmedi.'
        if not ayrisan:
            return durum, aciklama + ' Tasarım farkı adımlarında da sonuç aynı.'
        ozet = '; '.join(f'{islem}: Moodle {m}, yeni {y}' for islem, m, y in ayrisan)
        if durum != k.AYNI:
            return durum, f'{aciklama} Ayrıca tasarım farkı: {ozet}.'
        return 'Kısmen', f'{aciklama} Bilinçli tasarım farkı ({fark_aciklamasi or "ayrıntı kayıtta"}): {ozet}.'
    return karar
