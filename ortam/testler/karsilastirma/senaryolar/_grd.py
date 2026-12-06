"""GRD yazma senaryolarının (T-GRD-01, T-GRD-02, T-GRD-04) ortak yardımcıları.

Bu senaryolar Moodle'a puan, kilit, elle değiştirme ve gizleme yazar. README kuralı gereği yalnızca izole
bir veritabanı kopyasında çalışır: `izole_kopya_dogrula` paylaşılan kurulumu (8000, moodle-docker-*) reddeder,
`MOODLE_IZOLE_KOPYA=1` beyanını ve web konteynerinin `MOODLE_URL` portunu yayınladığını ister. Moodle
değişiklikleri öğretmen arayüzüyle yapılır, önce/sonra durum salt okunur SELECT ile okunur ve `finally`
içinde geri alınır. Yeni sistemde kilit/gizleme/elle değiştirme için arayüz olmadığından bu bayraklar yeni
sistemin kendi test veritabanında (`yeni_sql`) kurulup geri alınır; puanlar API ile yazılır.
"""
from __future__ import annotations

import os
import re
from decimal import Decimal, InvalidOperation
from typing import Any
from urllib.parse import urlencode
from urllib.request import Request

import karsilastirma as k
from karsilastirma import AYNI, BEKLIYOR, DUZELDI, FARK, Bekliyor, Gozlem, etiketsiz, hata_kodu
from senaryolar.t_grd_05 import moodle_kullanici_id

MOODLE_DERS_ID = 2  # SENG101
PAYLASILAN_MOODLE = ('http://localhost:8000', 'moodle-docker-db-1', 'moodle-docker-webserver-1')


# ---------------------------------------------------------------- ortak

def sayi(deger: Any) -> Decimal | None:
    """'85.00', '85.00000', 85 → Decimal; boş, '-' ve -1 (Moodle 'notlandırılmadı') → None."""
    if deger is None:
        return None
    try:
        d = Decimal(str(deger).strip())
    except InvalidOperation:
        return None
    return None if d == -1 else d


def metin(d: Decimal | None) -> str:
    return '—' if d is None else format(d.normalize(), 'f')


def izole_kopya_dogrula() -> None:
    """Moodle'a yazmadan önce: paylaşılan kurulum değil, izole kopya hedefleniyor mu?"""
    if (os.environ.get('MOODLE_IZOLE_KOPYA') != '1' or k.MOODLE_URL.endswith(':8000')
            or k.MOODLE_DB_CONTAINER in PAYLASILAN_MOODLE or k.MOODLE_WEB_CONTAINER in PAYLASILAN_MOODLE):
        raise Bekliyor('Moodle\'a yazan GRD senaryosu yalnızca izole kopyada çalışır: MOODLE_URL, '
                       'MOODLE_WEB_CONTAINER ve MOODLE_DB_CONTAINER kopyayı göstermeli, MOODLE_IZOLE_KOPYA=1 olmalı')
    port = re.search(r':(\d+)$', k.MOODLE_URL)
    yayin = k._komut('docker', 'port', k.MOODLE_WEB_CONTAINER, '80') or ''
    if not port or not re.search(rf':{port.group(1)}\b', yayin):
        raise Bekliyor(f'{k.MOODLE_WEB_CONTAINER} konteyneri {k.MOODLE_URL} adresini yayınlamıyor')


def geri_alma_dogrula(kimlik: str, sistem: str, once: Any, sonra: Any, islem: str) -> Gozlem:
    """Geri alma kaydı; özgün duruma dönülemediyse koşu kırmızı biter (README)."""
    g = Gozlem(kimlik, sistem, 'geri alma', 'ogretmen1', islem, önce=once, sonra=sonra, değişmedi=once == sonra)
    if once != sonra:
        raise RuntimeError(f'{kimlik} {sistem} geri alma doğrulanamadı: {islem}')
    return g


def deger_gozlemi(kimlik: str, sistem: str, kullanici: str, islem: str, *, http: int | None, mesaj: str | None,
                  kod: str | None, once: Decimal | None, sonra: Decimal | None, kabul_beklenir: bool,
                  beklenen: Decimal | None, kabul_edildi: bool) -> Gozlem:
    """Puan yazma denemesi. Kabul beklenen denemede değer `beklenen` olmalı; ret beklenende yazma reddedilmeli
    ve önceki değer korunmalı. Sonuç `sonra['uydu']` alanındadır."""
    uydu = (kabul_edildi and sonra == beklenen) if kabul_beklenir else (not kabul_edildi and sonra == once)
    return Gozlem(kimlik, sistem, 'değer', kullanici, islem, http=http, son_http=http, hata_kodu=kod,
                  mesaj=f'{"kabul" if kabul_edildi else "ret"}; {metin(once)} → {metin(sonra)}'
                        + (f'; {mesaj}' if mesaj else ''),
                  önce=metin(once), değişmedi=once == sonra,
                  sonra={'değer': metin(sonra), 'kabul_beklenir': kabul_beklenir, 'kabul_edildi': kabul_edildi,
                         'beklenen': metin(beklenen), 'uydu': uydu})


def kontrol_gozlemi(kimlik: str, sistem: str, kullanici: str, islem: str, uydu: bool, mesaj: str,
                    http: int | None = None, ek: dict[str, Any] | None = None) -> Gozlem:
    """Okuma veya eşleştirme kontrolü (ör. öğrenci raporu, deneme eşleşmesi); sonuç `sonra['uydu']`."""
    return Gozlem(kimlik, sistem, 'değer', kullanici, islem, http=http, son_http=http, mesaj=mesaj,
                  sonra={**(ek or {}), 'uydu': uydu})


def uyum_karari(eski_g: list[Gozlem], yeni_g: list[Gozlem]) -> tuple[str, str]:
    """`değer` gözlemlerinin hepsi beklenene uyduysa sistem uydu sayılır. HTTP kodları karara girmez."""
    eski_d = [g for g in eski_g if g.tür == 'değer']
    yeni_d = [g for g in yeni_g if g.tür == 'değer']
    if not eski_d or not yeni_d:
        return BEKLIYOR, 'Bir sistemde değer kontrolü kaydı yok.'
    eski_tamam = all(g.sonra['uydu'] for g in eski_d)
    yeni_tamam = all(g.sonra['uydu'] for g in yeni_d)
    uymayan = '; '.join(f'{g.sistem} {g.işlem}' for g in eski_d + yeni_d if not g.sonra['uydu'])
    if eski_tamam and yeni_tamam:
        return AYNI, 'İki sistemde de tüm kontroller beklenene uydu; ret biçimi ürün sözleşmesine göre farklı.'
    if yeni_tamam:
        return DUZELDI, f'Moodle beklenene uymadı ({uymayan}); yeni sistem uydu.'
    return FARK, f'Yeni sistem beklenene uymadı: {uymayan}.'


# ---------------------------------------------------------------- Moodle (izole kopya)

def moodle_odev(ad: str) -> dict[str, int]:
    """Ödev adıyla ders modülü, ödev ve not kalemi kimlikleri (salt okunur)."""
    satir = k.moodle_sql(
        "SELECT cm.id||'|'||a.id||'|'||gi.id FROM m_assign a "
        "JOIN m_modules m ON m.name='assign' JOIN m_course_modules cm ON cm.module=m.id AND cm.instance=a.id "
        "JOIN m_grade_items gi ON gi.itemtype='mod' AND gi.itemmodule='assign' AND gi.iteminstance=a.id "
        f"WHERE a.course={MOODLE_DERS_ID} AND a.name='{ad.replace(chr(39), chr(39) * 2)}'")
    if len(satir) != 1:
        raise Bekliyor(f'Moodle\'da "{ad}" ödevi tek olarak bulunamadı')
    cm, odev, kalem = map(int, satir[0].split('|'))
    return {'cm': cm, 'ödev': odev, 'kalem': kalem}


def moodle_kullanicilar(ogretmen: k.MoodleIstemci, adlar: list[str]) -> dict[str, int]:
    """Öğretmenin katılımcı listesinden ad → Moodle kullanıcı kimliği."""
    govde = ogretmen.get(f'/user/index.php?id={MOODLE_DERS_ID}&perpage=5000', takip=True).govde
    sonuc = {ad: moodle_kullanici_id(govde, ad) for ad in adlar}
    eksik = [ad for ad, i in sonuc.items() if i is None]
    if eksik:
        raise Bekliyor(f'Moodle katılımcı listesinde bulunamadı: {", ".join(eksik)}')
    return sonuc


def moodle_durum(odev: dict[str, int], kullanicilar: list[int]) -> dict[int, dict[str, Any]]:
    """Kullanıcı başına ödev puanı (son deneme) ve not defteri durumu, salt okunur."""
    idler = ','.join(map(str, kullanicilar))
    sonuc: dict[int, dict[str, Any]] = {u: {'ödev': None, 'deneme': None, 'nihai': None, 'ham': None,
                                            'kilitli': False, 'elle': False, 'gizli': False} for u in kullanicilar}
    for s in k.moodle_sql(
            "SELECT DISTINCT ON (userid) userid||'|'||attemptnumber||'|'||COALESCE(grade::text,'') "
            f"FROM m_assign_grades WHERE assignment={odev['ödev']} AND userid IN ({idler}) "
            "ORDER BY userid, attemptnumber DESC"):
        u, deneme, puan = s.split('|')
        sonuc[int(u)].update({'ödev': metin(sayi(puan or None)), 'deneme': int(deneme)})
    for s in k.moodle_sql(
            "SELECT userid||'|'||COALESCE(finalgrade::text,'')||'|'||COALESCE(rawgrade::text,'')||'|'"
            "||(locked>0)::text||'|'||(overridden>0)::text||'|'||(hidden<>0)::text "
            f"FROM m_grade_grades WHERE itemid={odev['kalem']} AND userid IN ({idler})"):
        u, nihai, ham, kilit, elle, gizli = s.split('|')
        sonuc[int(u)].update({'nihai': metin(sayi(nihai or None)), 'ham': metin(sayi(ham or None)),
                              'kilitli': kilit == 'true', 'elle': elle == 'true', 'gizli': gizli == 'true'})
    for u in sonuc:
        sonuc[u]['ödev'] = sonuc[u]['ödev'] or '—'
    return sonuc


def moodle_kalem_durumu(odev: dict[str, int]) -> dict[str, Any]:
    """Not kaleminin gizli/kilit durumu ve form gönderiminin değiştirmemesi gereken alanları, salt okunur."""
    alanlar = ('hidden', 'locked', 'grademin', 'grademax', 'gradepass', 'multfactor', 'plusfactor',
               'aggregationcoef', 'aggregationcoef2', 'weightoverride', 'display', 'decimals')
    # Boş (NULL) bir alan birleştirilmiş satırı NULL yapmasın diye her alan ayrı ayrı metne çevrilir.
    secim = "||'|'||".join(f"COALESCE({a}::text,'')" for a in alanlar)
    s = k.moodle_sql(f"SELECT {secim} FROM m_grade_items WHERE id={odev['kalem']}")[0].split('|')
    return {'gizli': s[0] != '0', 'kilitli': s[1] != '0', 'diğer': s[2:]}


def moodle_form_puani(ogretmen: k.MoodleIstemci, odev: dict[str, int], kullanici: int) -> str:
    """Değerlendirme formu yeniden açıldığında görünen puan; korunan notta 'kilitli' metni."""
    govde = ogretmen.get(f'/mod/assign/view.php?id={odev["cm"]}&action=grade&rownum=0&userid={kullanici}',
                         takip=True).govde
    m = re.search(r'<input[^>]*name="grade"[^>]*>', govde)
    if m:
        deger = re.search(r'value="([^"]*)"', m.group(0))
        return metin(sayi(deger.group(1) if deger else None))
    if 'name="gradedisabled"' in govde or re.search(r'id="[^"]*gradedisabled', govde):
        return 'kilitli (puan alanı yok)'
    return 'puan alanı bulunamadı'


def moodle_puan_gonder(ogretmen: k.MoodleIstemci, odev: dict[str, int], kullanici: int,
                       puan: str, zorla: bool = False) -> tuple[int, str | None]:
    """Değerlendirme formunu gönderir (JavaScript'siz akış, `action=submitgrade`). Öğrenci bildirimi kapalı.

    Form puan alanı içermiyorsa (korunan not) `zorla=True` ile alan istek gövdesine eklenir: bu, arayüzün
    engelini aşan doğrudan isteğin sunucuda da reddedildiğini sınar. Dönüş: (HTTP, form hatası).
    """
    sayfa = ogretmen.get(f'/mod/assign/view.php?id={odev["cm"]}&action=grade&rownum=0&userid={kullanici}',
                         takip=True)
    hedef, ciftler = k.form_verisi(sayfa.govde, {'grade': puan}, gonder='savegrade')
    ciftler = [(a, '0' if a == 'sendstudentnotifications' else d) for a, d in ciftler]
    if zorla and not any(a == 'grade' for a, _ in ciftler):
        ciftler.insert(-1, ('grade', puan))
    yanit = ogretmen._ac(Request(hedef, data=urlencode(ciftler).encode()), takip=True)
    return yanit.kod, k.form_hatasi(yanit.govde)


def moodle_not_duzenle(ogretmen: k.MoodleIstemci, odev: dict[str, int], kullanici: int,
                       degisiklikler: dict[str, Any]) -> None:
    """Not defterinde tek notun kilit/elle değiştirme/gizli alanları (grade/edit/tree/grade.php)."""
    ogretmen.form_gonder(f'/grade/edit/tree/grade.php?courseid={MOODLE_DERS_ID}&itemid={odev["kalem"]}'
                         f'&userid={kullanici}', degisiklikler)


def moodle_kalem_duzenle(ogretmen: k.MoodleIstemci, odev: dict[str, int], degisiklikler: dict[str, Any]) -> None:
    """Not kalemi ayarı (grade/edit/tree/item.php); yalnızca verilen alan değişir, diğerleri formdaki gibi gider."""
    ogretmen.form_gonder(f'/grade/edit/tree/item.php?courseid={MOODLE_DERS_ID}&id={odev["kalem"]}', degisiklikler)


def moodle_rapor_satiri(govde: str, kalem: str) -> str | None:
    """Öğrenci kullanıcı raporunda kalem satırının puan hücresi; satır yoksa None."""
    for tr in re.findall(r'<tr[^>]*>.*?</tr>', govde, re.S):
        baslik = re.search(r'<th[^>]*column-itemname[^>]*>(.*?)</th>', tr, re.S)
        if baslik and re.search(rf'(^|\s){re.escape(kalem)}($|\s)', etiketsiz(baslik.group(1))):
            hucre = re.search(r'<td[^>]*column-grade[^>]*>(.*?)</td>', tr, re.S)
            if not hucre:
                return ''
            ilk = re.search(r'<div>(.*?)</div>', hucre.group(1), re.S)
            return etiketsiz(ilk.group(1) if ilk else hucre.group(1))
    return None


# ---------------------------------------------------------------- yeni sistem

def yeni_ogrenci_id(kullanici: str) -> int:
    """Yeni sistem API'si kullanıcı adı döndürmez; kimlik yeni sistemin kendi test veritabanından okunur."""
    satir = k.yeni_sql(f'SELECT "Id" FROM "AspNetUsers" WHERE "UserName"=\'{kullanici}\';')
    if len(satir) != 1:
        raise Bekliyor(f'Yeni sistemde {kullanici} bulunamadı')
    return int(satir[0])


def yeni_odev_id(ogretmen: k.YeniIstemci, ders_id: int, ad: str) -> int:
    yanit = ogretmen.istek('GET', f'/api/v1/courses/{ders_id}/assignments')
    odevler = yanit.json()
    if isinstance(odevler, dict):
        odevler = odevler.get('items') or []
    for o in odevler or []:
        if isinstance(o, dict) and (o.get('title') or o.get('name')) == ad:
            return o['id']
    raise Bekliyor(f'Yeni sistemde "{ad}" ödevi yok (HTTP {yanit.kod}); ASG_SEED_SAMPLE=true ile yüklendi mi?')


def yeni_puan_yolu(odev: int, ogrenci: int, deneme: int = 0) -> str:
    return f'/api/v1/assignments/{odev}/learners/{ogrenci}/attempts/{deneme}/grade'


def yeni_puan(ogretmen: k.YeniIstemci, odev: int, ogrenci: int, deneme: int = 0) -> tuple[Decimal | None, int]:
    yanit = ogretmen.istek('GET', yeni_puan_yolu(odev, ogrenci, deneme))
    icerik = yanit.json()
    if yanit.kod != 200 or not isinstance(icerik, dict):
        raise Bekliyor(f'Yeni sistem puanı okunamadı (HTTP {yanit.kod}, {hata_kodu(yanit)})')
    return sayi((icerik.get('assessment') or {}).get('score')), icerik.get('version') or 0


def yeni_puan_gonder(ogretmen: k.YeniIstemci, odev: int, ogrenci: int, puan: Decimal | int | None,
                     deneme: int = 0):
    """Güncel sürümü okuyup puanı yazar (None: notlandırılmadı)."""
    _, surum = yeni_puan(ogretmen, odev, ogrenci, deneme)
    govde = {'score': None if puan is None else float(puan), 'feedback': None, 'version': surum}
    return ogretmen.istek('PUT', yeni_puan_yolu(odev, ogrenci, deneme), govde)


def yeni_defter(odev: int, ogrenci: int) -> dict[str, Any]:
    """Yeni sistem not defteri hücresi ve kalem bayrakları (test veritabanı, salt okuma)."""
    s = k.yeni_sql(
        'SELECT COALESCE(g."FinalScore"::text,\'\')||\'|\'||COALESCE(g."Locked"::text,\'false\')||\'|\'||'
        'COALESCE(g."Overridden"::text,\'false\')||\'|\'||COALESCE(g."Hidden"::text,\'false\')||\'|\'||'
        'i."Hidden"::text||\'|\'||i."Locked"::text FROM grd_items i '
        f'LEFT JOIN grd_grades g ON g."ItemId"=i."Id" AND g."LearnerId"={ogrenci} WHERE i."AssignmentId"={odev};')
    if not s:
        return {'nihai': '—', 'kilitli': False, 'elle': False, 'gizli': False, 'kalem_gizli': False,
                'kalem_kilitli': False}
    nihai, kilit, elle, gizli, kgizli, kkilit = s[0].split('|')
    return {'nihai': metin(sayi(nihai or None)), 'kilitli': kilit == 'true', 'elle': elle == 'true',
            'gizli': gizli == 'true', 'kalem_gizli': kgizli == 'true', 'kalem_kilitli': kkilit == 'true'}


def yeni_bayrak(odev: int, ogrenci: int | None, alan: str, deger: bool) -> None:
    """Test bayrağı: `ogrenci` verilirse grd_grades, verilmezse grd_items satırında `alan` ayarlanır."""
    if alan not in ('Locked', 'Overridden', 'Hidden'):
        raise ValueError(alan)
    d = 'true' if deger else 'false'
    if ogrenci is None:
        k.yeni_sql(f'UPDATE grd_items SET "{alan}"={d} WHERE "AssignmentId"={odev};')
    else:
        k.yeni_sql(f'UPDATE grd_grades g SET "{alan}"={d} FROM grd_items i '
                   f'WHERE g."ItemId"=i."Id" AND i."AssignmentId"={odev} AND g."LearnerId"={ogrenci};')
