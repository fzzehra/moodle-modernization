"""T-ADV-BR04 / ADV-BR-04 (K): kayıt ve yetki kontrolü ders bağlamı ve yetenek üzerinden yapılır.

Moodle: elle kayıt `enrol/manual:enrol` yeteneğini ders bağlamında ister (`lib/accesslib.php:432`; editingteacher ve
manager'a açık, düzenleme yetkisiz teacher'a kapalı). Yeni sistem: `POST /courses/{id}/enrolments` ders bağlamında
`enrolment.create` ve `course.role.assign:Student` ister (`CapabilityRules`: site yöneticisi veya dersin EditingTeacher'ı).
WBS-1 T-ADV-E03 (tarihsel, PHP CLI `has_capability`) danışmanın yetkisizliğini doğrulamıştı; burada istekle ölçülür.

Geçici iki ders: `TADVB4A` (`ogretmen1` editingteacher, `ogretmen2` teacher, `ogrenci7` student) ve `TADVB4B`
(`ogretmen2` editingteacher; `ogretmen1`'in rolü yok). Her kullanıcı aynı elle kayıt isteğini gönderir (yetkisiz
olanlar da; Moodle'da sesskey kendi panosundan alınır). Beklenen: yalnızca o dersteki düzenleme yetkili öğretmen kaydeder.
Tasarım farkı (`fark` gözlemi): düzenleme yetkisiz öğretmen (`ogretmen2`, A dersi) kontenjanı değiştirmeye çalışır.
Moodle `enrol/self:config` ister (teacher'a kapalı); yeni sistemde `adv.capacity.manage` her öğretmene açıktır (K4).
Moodle'a yazar: yalnızca izole kopyada çalışır; dersler sonra silinir.
"""
from __future__ import annotations

import karsilastirma as k
from karsilastirma import Baglam, Gozlem, Senaryo
from senaryolar import _adv as a
from senaryolar import _crs as c

KIMLIK = 'T-ADV-BR04'
A_KISA, A_TAM = 'TADVB4A', 'T-ADV-BR04 Bağlam Dersi A'
B_KISA, B_TAM = 'TADVB4B', 'T-ADV-BR04 Bağlam Dersi B'
# (ders, işlemi yapan, kaydedilen, beklenen kabul mü, açıklama)
DENEMELER = [
    ('A', 'ogretmen1', 'ogrenci6', True, 'A dersinde düzenleme yetkili öğretmen'),
    ('A', 'ogretmen2', 'ogrenci8', False, 'A dersinde düzenleme yetkisiz öğretmen'),
    ('A', 'ogrenci7', 'ogrenci8', False, 'A dersinde öğrenci'),
    ('A', 'danisman1', 'ogrenci8', False, 'A dersinde rolü olmayan danışman'),
    ('B', 'ogretmen1', 'ogrenci6', False, 'B dersinde rolü olmayan, A\'da düzenleme yetkili öğretmen'),
    ('B', 'ogretmen2', 'ogrenci8', True, 'B dersinde düzenleme yetkili, A\'da yetkisiz öğretmen'),
]
FARK_ISLEMI = 'A dersinde düzenleme yetkisiz öğretmenin (ogretmen2) kontenjanı değiştirmesi'


def eski(baglam: Baglam) -> list[Gozlem]:
    istemci, ders_a, g = c.m_hazirla(baglam, KIMLIK, A_KISA, A_TAM)
    ders_b = None
    try:
        _, ders_b, gb = c.m_hazirla(baglam, KIMLIK, B_KISA, B_TAM)
        g += gb
        dersler = {'A': ders_a['id'], 'B': ders_b['id']}
        a.m_kontenjan_ayarla(istemci, dersler['A'], 5)
        for kullanici, rol, ders in (('ogretmen1', 'editingteacher', 'A'), ('ogretmen2', 'teacher', 'A'),
                                     ('ogrenci7', 'student', 'A'), ('ogretmen2', 'editingteacher', 'B')):
            c.m_kaydet(istemci, dersler[ders], kullanici, rol)
        g.append(Gozlem(KIMLIK, 'moodle', 'hazırlık', c.YONETICI, 'roller atandı',
                        sonra={d: {u: a.m_roller(i, u) for u in ('ogretmen1', 'ogretmen2', 'ogrenci7')}
                               for d, i in dersler.items()}))
        for ders, yapan, hedef, kabul, aciklama in DENEMELER:
            cid = dersler[ders]
            once = a.m_kayitlar(cid, hedef)
            ist = baglam.moodle(yapan)
            yanit = a.m_elle_kayit_dene(ist, cid, hedef)
            sonra = a.m_kayitlar(cid, hedef)
            mesaj, hedef_yol = a.m_ret_bilgisi(yanit)
            olustu = len(sonra) > len(once)
            g.append(Gozlem(KIMLIK, 'moodle', 'kabul' if kabul else 'ret', yapan,
                            f'{aciklama}: POST /enrol/manual/manage.php ({hedef})', http=yanit.kod, son_http=yanit.kod,
                            son_url=hedef_yol, mesaj=None if olustu else mesaj, önce=once, sonra=sonra,
                            değişmedi=once == sonra, korunan_içerik_döndü=olustu))
        # Tasarım farkı: kontenjan ayarı
        once = a.m_self_ornegi(dersler['A'])
        ist = baglam.moodle('ogretmen2')
        try:
            yanit, hata = c.m_form_gonder(
                ist, f"/enrol/editinstance.php?type=self&courseid={dersler['A']}&id={once['id']}",
                {'customint3': '9'}, gonder='submitbutton')
            mesaj = hata
        except (k.Bekliyor, ValueError) as neden:
            sayfa = ist.get(f"/enrol/editinstance.php?type=self&courseid={dersler['A']}&id={once['id']}", takip=True)
            yanit, mesaj = sayfa, k.moodle_mesaji(sayfa.govde) or str(neden)
        sonra = a.m_self_ornegi(dersler['A'])
        g.append(a.fark_gozlemi(KIMLIK, 'moodle', 'ogretmen2', FARK_ISLEMI,
                                'kabul (kontenjan değişti)' if sonra != once else 'ret (kontenjan değişmedi)',
                                http=yanit.kod, son_url=k.yol(yanit.url), mesaj=mesaj, önce=once, sonra={'örnek': sonra},
                                değişmedi=once == sonra))
    finally:
        if ders_b is not None:
            g.append(c.m_temizle(istemci, KIMLIK, B_KISA))
        g.append(c.m_temizle(istemci, KIMLIK, A_KISA))
    return g


def yeni(baglam: Baglam) -> list[Gozlem]:
    istemci, ders_a, g = c.y_hazirla(baglam, KIMLIK, A_KISA, A_TAM)
    ders_b = None
    try:
        _, ders_b, gb = c.y_hazirla(baglam, KIMLIK, B_KISA, B_TAM)
        g += gb
        dersler = {'A': ders_a['id'], 'B': ders_b['id']}
        a.y_kontenjan_ayarla(istemci, dersler['A'], 5)
        for kullanici, rol, ders in (('ogretmen1', 'EditingTeacher', 'A'), ('ogretmen2', 'Teacher', 'A'),
                                     ('ogrenci7', 'Student', 'A'), ('ogretmen2', 'EditingTeacher', 'B')):
            yanit = a.y_elle_kayit_dene(istemci, dersler[ders], kullanici, rol)
            if yanit.kod != 201:
                raise k.Bekliyor(f'Yeni sistemde rol atanamadı: {kullanici} {rol} HTTP {yanit.kod}')
        g.append(Gozlem(KIMLIK, 'yeni', 'hazırlık', c.YONETICI, 'roller atandı',
                        sonra={d: {u: [r['rol'] for r in a.y_kayitlar(i, u)] for u in ('ogretmen1', 'ogretmen2', 'ogrenci7')}
                               for d, i in dersler.items()}))
        for ders, yapan, hedef, kabul, aciklama in DENEMELER:
            cid = dersler[ders]
            once = a.y_kayitlar(cid, hedef)
            ist = baglam.yeni(yapan)
            yanit = a.y_elle_kayit_dene(ist, cid, hedef)
            sonra = a.y_kayitlar(cid, hedef)
            kod, mesaj = c.y_hata(yanit)
            g.append(Gozlem(KIMLIK, 'yeni', 'kabul' if kabul else 'ret', yapan,
                            f'{aciklama}: POST /api/v1/courses/{cid}/enrolments ({hedef})', http=yanit.kod,
                            hata_kodu=kod, mesaj=mesaj, önce=once, sonra=sonra, değişmedi=once == sonra,
                            korunan_içerik_döndü=yanit.kod == 201 and len(sonra) > len(once)))
        # Tasarım farkı: kontenjan ayarı
        ist = baglam.yeni('ogretmen2')
        once = ist.istek('GET', f"/api/v1/courses/{dersler['A']}/advising-settings").json() or {}
        yanit = ist.istek('PUT', f"/api/v1/courses/{dersler['A']}/advising-settings",
                          {'maxActiveStudents': 9, 'requiresAdvisorApproval': False, 'version': once.get('version', 0)})
        sonra = istemci.istek('GET', f"/api/v1/courses/{dersler['A']}/advising-settings").json() or {}
        degisti = sonra.get('maxActiveStudents') != once.get('maxActiveStudents')
        g.append(a.fark_gozlemi(KIMLIK, 'yeni', 'ogretmen2', FARK_ISLEMI,
                                'kabul (kontenjan değişti)' if degisti else 'ret (kontenjan değişmedi)',
                                http=yanit.kod, hata_kodu=c.y_hata(yanit)[0], önce=once, sonra={'ayar': sonra},
                                değişmedi=not degisti))
    finally:
        if ders_b is not None:
            g.extend(a.y_temizle(istemci, KIMLIK, B_KISA))
        g.extend(a.y_temizle(istemci, KIMLIK, A_KISA))
    return g


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='ADV-BR-04', sinif='K',
    baslangic=f'İzole Moodle kopyası ve yeni sistem; `{A_KISA}` (`ogretmen1` düzenleme yetkili öğretmen, `ogretmen2` '
              f'düzenleme yetkisiz öğretmen, `ogrenci7` öğrenci) ve `{B_KISA}` (`ogretmen2` düzenleme yetkili öğretmen) '
              'geçici dersleri. Altı kullanıcı–ders çifti aynı elle kayıt isteğini gönderir; ayrıca `ogretmen2` A '
              'dersinde kontenjanı değiştirmeye çalışır (tasarım farkı); dersler sonra silinir.',
    beklenen='Elle kaydı yalnızca o derste düzenleme yetkili öğretmen yapabilir: A\'da `ogretmen1`, B\'de `ogretmen2` '
             'kabul; A\'da `ogretmen2`, `ogrenci7`, `danisman1` ve B\'de `ogretmen1` ret, veri değişmez.',
    eski=eski, yeni=yeni,
    karar=a.karar_fonksiyonu('İki sistemde de elle kayıt kararı ders bağlamındaki role göre aynı verildi: aynı '
                             'öğretmen bir derste kabul, diğerinde ret aldı; reddedilen isteklerde veri değişmedi.',
                             'kontenjan ayarı yetkisi: Moodle `enrol/self:config` (düzenleme yetkili öğretmen ve '
                             'yönetici), yeni sistem `adv.capacity.manage` (dersin her öğretmeni ve yönetici, K4)'))
