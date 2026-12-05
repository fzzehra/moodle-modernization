# WBS-5 Eski ve Yeni Sistemin Karşılaştırmalı Testi

Bu iş paketi eski Moodle'a (5.3.1, `cfe123f26fc7071981fe949cb16cd5a08a8234f1`) ve yeni sisteme aynı girdileri verir: normal kullanım, sınır değer, hatalı girdi ve yetkisiz işlem. Çıktı, veri değişikliği ve erişim kararı karşılaştırılır. Yeni işlevler (ADV, PLAN) kabul kriterleriyle test edilir. Kapsam ve sahipler WBS-4–7 iş bölümüne (01.12.2026) göredir. Bağımsız doğrulama için herkes başkasının yazdığı modülü test eder.

Herkes yalnızca kendi bölümünü düzenler. Test kimlikleri (T-AUTH-01 gibi) [WBS-1](WBS-1-analiz.md) test senaryolarından gelir ve değiştirilmez. Sonuçlar [izlenebilirlik.md](izlenebilirlik.md) içinde ilgili satırın "Yeni sonuç" sütununa da işlenir; K1–K3 oranları bu belgedeki sonuçlardan hesaplanır ([WBS-1 §6](WBS-1-analiz.md)).

## 1. Yöntem

Yöntem, [WBS-5 GRD karşılaştırmasında](wbs5-grd-karsilastirma.md) kullanılan yapıyı izler.

- **Revizyon ve ortam:** Her bölüm Moodle revizyonunu, yeni sistemin 40 karakterlik commit'ini, ortamı (izole veritabanı, Docker imajı vb.) ve ortak başlangıç verisini yazar. Eski Moodle veritabanına yalnızca okumak için bağlanılır; yazma gerektiren senaryolar izole kopyada çalıştırılır.
- **Senaryo türleri:** normal kullanım, sınır değer, hatalı girdi, yetkisiz işlem.
- **Karşılaştırılanlar:** çıktı (sayfa/yanıt içeriği), veri değişikliği (tablo durumu), erişim kararı (izin veya ret). HTTP kodlarının ve tablo yapılarının birebir aynı olması beklenmez; kullanıcı açısından sonuç karşılaştırılır.
- **Kanıt türleri:**
  - **Tarihsel:** daha önce kaydedilmiş koşu; yeni koşu sayılmaz.
  - **Yeni koşu:** bu karşılaştırma için çalıştırılan koşu; tarih ve revizyonla yazılır.
  - **Kaynak testi:** testin depoda bulunması; başarılı koşu kanıtı sayılmaz.
- **Durum:** Aynı (K sınıfında beklenen), Düzeldi (D sınıfında beklenen: eskide kalır, yenide geçer), Fark (bilinçli sadeleştirme ya da hata; açıklanır), Bekliyor.
- **Ortak çatı:** [Karşılaştırmalı test çatısı](../ortam/testler/karsilastirma/README.md) aynı senaryoyu iki sistemde çalıştırır, her denemeyi aynı alanlarla kaydeder ve aşağıdaki tablo satırını üretir. Örnek: [T-AUTH-02 kanıtı](../ortam/testler/karsilastirma/evidence/t-auth-02/tablo.md).

Her modül bölümündeki sonuç tablosu:

| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |

## 2. AUTH karşılaştırmalı testleri (Fatma Zehra)

T-AUTH-\*.

### 2.1 Revizyon ve ortam

- **Koşu:** Yeni koşu, 05.12.2026 (17:20–17:40 UTC), [karşılaştırmalı test çatısıyla](../ortam/testler/karsilastirma/README.md). Her senaryo ayrı koşuldu; kayıtlar `evidence/t-auth-XX/` altında.
- **Moodle:** 5.3.1, `cfe123f26fc7071981fe949cb16cd5a08a8234f1`, yerel moodle-docker (`http://localhost:8000`), ortak örnek veri ([ortam](../ortam/README.md) §6). Geçerli debug ayarı `config.php`'deki DEBUG_DEVELOPER, `debugdisplay=1` (`m_config`'te `debug=0`). `lockoutthreshold=0` (kilitleme kapalı). T-AUTH-01–05 ve 07–09 bu ayarlarla koşuldu.
- **Geçici ön koşullar (T-AUTH-06 ve T-AUTH-10, 05.12.2026 18:07–18:13 UTC):** WBS-1 ön koşulu için iki ayar [`gecici_ayar.py`](../ortam/testler/karsilastirma/README.md#geçici-ön-koşullu-senaryolar-gecici_ayarpy) ile geçici değiştirildi. Araç senaryoyu koştu, ayarı aynı komutta geri aldı ve dönüşü okuyarak doğruladı. Moodle veritabanına doğrudan yazılmadı.
  - `lockoutthreshold`: önce `0`, koşuda `3` (admin web arayüzü, *Site security settings*), sonra `0`. Tüm `m_config` önce ve sonra aynı ([ayar kaydı](../ortam/testler/karsilastirma/evidence/t-auth-06/gecici_ayar.json)).
  - `config.php`: önce `$CFG->debug = (E_ALL); // DEBUG_DEVELOPER`, `$CFG->debugdisplay = 1;`. Koşuda `$CFG->debug = 0;`, `$CFG->debugdisplay = 0;`. Sonra özgün satırlar; dosya bayt bayt özgünle aynı ([ayar kaydı](../ortam/testler/karsilastirma/evidence/t-auth-10/gecici_ayar.json)). Tam yedek depo dışında tutuldu.
  - Yeni sistem bu iki koşuda da T-AUTH-01–09 ile aynı imajdır (`sha256:85b6c69df8e8…`, `f54e2fe`'den derlendi; depo HEAD `10d1b1994bf9e39a8ff3ce59ac5036d062e3afee` iken koşuldu, imaj yeniden derlenmedi).
  - 18:13 UTC'de salt okunur kontrol: `lockoutthreshold=0`, `config.php` 58–59. satırlar özgün, `ogrenci10` kilitli değil.
- **Yeni sistem:** depo HEAD `f54e2fedbe35c92fff08a7f7669a288651e6d785` (çalışma ağacında yalnızca test çatısı ve belge değişiklikleri; .NET kodu değişmedi). İmaj bu oturumda `docker compose ... up --build` ile derlendi (`sha256:85b6c69df8e8…`, 05.12.2026 17:11 UTC). `SEED_SAMPLE_DATA=true` ve `ASG_SEED_SAMPLE=true` (depo dışı ek compose dosyası; AUTH senaryoları ödev verisine bağlı değildir). Veritabanı Docker içindeki kendi PostgreSQL 17'si.
- **Durum değiştiren senaryolar** (T-AUTH-04, 05, 06, 09): yalnızca `ogrenci10`. Moodle'da değişikliği örnek verinin manager kullanıcısı `yonetici1` web arayüzünden yaptı ve geri aldı; yeni sistemde bayraklar test veritabanında kuruldu ve özgün değerlerine geri yazıldı. Koşudan sonra iki sistemde `ogrenci10` askıda değil, kilitli değil, zorunlu parola değişikliği yok (salt okunur doğrulandı). Yeni sistemde T-AUTH-06 sonrası `AccessFailedCount` ve `LockoutEnd` test veritabanında özgün değere geri yazıldı (temizlik). Moodle'da kalan izler, DB'ye yazmadan geri alınamayan uygulama yan etkileridir: `auth_forcepasswordchange=0` tercih satırı (önce yoktu; işlevsel olarak aynı), `login_failed_count_since_success` 0'dan 3'e çıktı, `login_lockout_secret` oluştu ve `ogrenci10`'a yerel mailpit'e kilit e-postası gitti.

### 2.2 Sonuçlar

| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |
| **T-AUTH-01** (AUTH-FR-01, K). Ortak örnek veri; `ogrenci1` doğru parolayla giriş yapar. | Oturum açılır; Moodle'da Dashboard, yeni sistemde oturum bilgisi döner. | **Yeni koşu (2026-12-05):** ogrenci1 (kabul, POST /login/index.php (doğru parola)): HTTP 200, “başlık: Dashboard | moodlelab”, korunan içerik döndü [kayıt](../ortam/testler/karsilastirma/evidence/t-auth-01/kayit.json) | **Yeni koşu (2026-12-05):** ogrenci1 (kabul, POST /api/v1/auth/login (doğru parola)): HTTP 200, korunan içerik döndü<br>ogrenci1 (kabul, GET /api/v1/auth/session): HTTP 200, korunan içerik döndü [kayıt](../ortam/testler/karsilastirma/evidence/t-auth-01/kayit.json) | **Aynı.** İki sistemde de izin ve ret kararları beklenene uydu; veri değişmedi. |
| **T-AUTH-02** (AUTH-FR-02, K). Ortak örnek veri; `ogrenci1` SENG101 öğrencisi, `ogretmen1` düzenleyici öğretmen. Öğrenci ve oturumsuz kullanıcı SENG101 ders ayarlarını değiştirmeye çalışır. | Ders ayarlarına erişim reddedilir; düzenleme formu veya ders verisi dönmez, ders değişmez. | **Yeni koşu (2026-12-05):** ogrenci1 (ret, GET /course/edit.php?id=2): HTTP 500, “Sorry, but you do not currently have permissions to do that (Update course settings).”, korunan içerik dönmedi, yığın izi var<br>anonim (ret, GET /course/edit.php?id=2): HTTP 303, → /login/index.php, “başlık: Redirect”, korunan içerik dönmedi [kayıt](../ortam/testler/karsilastirma/evidence/t-auth-02/kayit.json) | **Yeni koşu (2026-12-05):** ogrenci1 (ret, PATCH /api/v1/courses/1 fullName): HTTP 403, `forbidden`, “Bu işlem için yetkiniz yok.”, korunan içerik dönmedi, veri değişmedi<br>anonim (ret, PATCH /api/v1/courses/1 fullName): HTTP 401, `not_authenticated`, “Oturum açmanız gerekiyor.”, korunan içerik dönmedi, veri değişmedi [kayıt](../ortam/testler/karsilastirma/evidence/t-auth-02/kayit.json) | **Aynı.** İki sistem de reddetti; korunan içerik dönmedi, veri değişmedi. |
| **T-AUTH-03** (AUTH-FR-03, K). Ortak örnek veri; `ogretmen1` SENG101 düzenleyici öğretmeni, ders ayarlarını açar (kaydetmez). | Düzenleme formu açılır / `course.update` yetkisi ve ders verisi döner. | **Yeni koşu (2026-12-05):** ogretmen1 (kabul, GET /course/edit.php?id=2): HTTP 200, “başlık: Edit course settings | moodlelab”, korunan içerik döndü [kayıt](../ortam/testler/karsilastirma/evidence/t-auth-03/kayit.json) | **Yeni koşu (2026-12-05):** ogretmen1 (kabul, GET /api/v1/auth/permissions?courseId=1&capabilities=course.update): HTTP 200, korunan içerik döndü<br>ogretmen1 (kabul, GET /api/v1/courses/1): HTTP 200, korunan içerik döndü [kayıt](../ortam/testler/karsilastirma/evidence/t-auth-03/kayit.json) | **Aynı.** İki sistemde de izin ve ret kararları beklenene uydu; veri değişmedi. |
| **T-AUTH-04** (AUTH-FR-04, K). Ortak örnek veri; `ogrenci10` askıya alınır (Moodle: `yonetici1` web arayüzünden; yeni sistem: test veritabanında bayrak), doğru parolayla giriş denenir, sonra askı kaldırılır. | Giriş reddedilir; mesaj askıyı açığa vurmaz. | **Yeni koşu (2026-12-05):** ogrenci10 (ret, POST /login/index.php (askıda, doğru parola)): HTTP 200, “Unable to log in Your login info may be incorrect. Please try again.”, korunan içerik dönmedi [kayıt](../ortam/testler/karsilastirma/evidence/t-auth-04/kayit.json) | **Yeni koşu (2026-12-05):** ogrenci10 (ret, POST /api/v1/auth/login (askıda, doğru parola)): HTTP 401, `invalid_credentials`, “Kullanıcı adı veya parola hatalı.”, korunan içerik dönmedi [kayıt](../ortam/testler/karsilastirma/evidence/t-auth-04/kayit.json) | **Aynı.** İki sistemde de izin ve ret kararları beklenene uydu; veri değişmedi. |
| **T-AUTH-05** (AUTH-FR-05, K). Ortak örnek veri; `ogrenci10` yanlış parolayla giriş dener; sonra doğru parolayla giriş yapılır. | Giriş reddedilir; başarısız deneme günlüğe bir kayıt olarak yazılır. | **Yeni koşu (2026-12-05):** ogrenci10 (ret, POST /login/index.php (yanlış parola)): HTTP 200, “Unable to log in Your login info may be incorrect. Please try again.”, korunan içerik dönmedi [kayıt](../ortam/testler/karsilastirma/evidence/t-auth-05/kayit.json) | **Yeni koşu (2026-12-05):** ogrenci10 (ret, POST /api/v1/auth/login (yanlış parola)): HTTP 401, `invalid_credentials`, “Kullanıcı adı veya parola hatalı.”, korunan içerik dönmedi [kayıt](../ortam/testler/karsilastirma/evidence/t-auth-05/kayit.json) | **Aynı.** İki sistem de reddetti ve başarısız denemeyi birer kayıtla günlüğe yazdı. |
| **T-AUTH-06** (AUTH-FR-06, K). `ogrenci10` eşik kadar yanlış parola, ardından doğru parola dener. Moodle eşiği site ayarıdır; koşu için WBS-1'deki 3 değerine geçici olarak getirildi (§2.1). Yeni sistemde eşik sabit 5. | Eşikten sonra hesap kilitlenir; doğru parola da reddedilir. | **Yeni koşu (2026-12-05, `lockoutthreshold=3`):** ogrenci10 (ret, POST /login/index.php, 1.–3. deneme, yanlış parola): HTTP 200, “Unable to log in Your login info may be incorrect. Please try again.”, korunan içerik dönmedi<br>ogrenci10 (ret, POST /login/index.php, 4. deneme, doğru parola): HTTP 200, “Your account is locked. An unlock link has been sent via email.”, korunan içerik dönmedi. Denemelerden sonra `login_lockout` tercihi oluştu, `login_failed_count=3`. Kilidi `yonetici1` web arayüzünden açtı. [kayıt](../ortam/testler/karsilastirma/evidence/t-auth-06/kayit.json) · [ayar kaydı](../ortam/testler/karsilastirma/evidence/t-auth-06/gecici_ayar.json) | **Yeni koşu (2026-12-05):** ogrenci10 (ret, POST /api/v1/auth/login, 1.–4. deneme, yanlış parola): HTTP 401, `invalid_credentials`, “Kullanıcı adı veya parola hatalı.”<br>ogrenci10 (ret, 5. deneme yanlış parola ve 6. deneme doğru parola): HTTP 401, `account_locked`, “Hesabınız çok sayıda başarısız denemeden sonra kilitlendi. Lütfen daha sonra tekrar deneyin.”, korunan içerik dönmedi [kayıt](../ortam/testler/karsilastirma/evidence/t-auth-06/kayit.json) | **Aynı.** İki sistem de eşikten sonra doğru parolayı reddetti. Eşik farkı yapılandırmadır: Moodle 3 (site ayarı), yeni sistem 5 (sabit). Kilit açma: Moodle'da yönetici arayüzü, yeni sistemde süre dolunca. |
| **T-AUTH-07** (AUTH-FR-07, K). Ortak örnek veri; `ogretmen1` SENG101 ve SENG201 düzenleyici öğretmeni, CENG301'de kaydı yok. | SENG101/SENG201 ayarlarına erişilir; CENG301 ders içeriği ve ayarlarına erişim reddedilir. | **Yeni koşu (2026-12-05):** ogretmen1 (kabul, GET /course/edit.php?id=2 (SENG101)): HTTP 200, “başlık: Edit course settings | moodlelab”, korunan içerik döndü<br>ogretmen1 (kabul, GET /course/edit.php?id=3 (SENG201)): HTTP 200, “başlık: Edit course settings | moodlelab”, korunan içerik döndü<br>ogretmen1 (ret, GET /course/edit.php?id=4 (CENG301)): HTTP 303, → /enrol/index.php?id=4, “başlık: CENG301 | moodlelab”, korunan içerik dönmedi<br>ogretmen1 (ret, GET /course/view.php?id=4 (CENG301)): HTTP 303, → /enrol/index.php?id=4, “başlık: CENG301 | moodlelab”, korunan içerik dönmedi [kayıt](../ortam/testler/karsilastirma/evidence/t-auth-07/kayit.json) | **Yeni koşu (2026-12-05):** ogretmen1 (kabul, GET /api/v1/auth/permissions?courseId=1&capabilities=course.update (SENG101)): HTTP 200, korunan içerik döndü<br>ogretmen1 (kabul, GET /api/v1/auth/permissions?courseId=2&capabilities=course.update (SENG201)): HTTP 200, korunan içerik döndü<br>ogretmen1 (ret, GET /api/v1/courses/3/gradebook (CENG301)): HTTP 403, `forbidden`, korunan içerik dönmedi<br>ogretmen1 (ret, GET /api/v1/courses/3/enrolments (CENG301)): HTTP 403, `forbidden`, korunan içerik dönmedi [kayıt](../ortam/testler/karsilastirma/evidence/t-auth-07/kayit.json) | **Aynı.** İki sistemde de izin ve ret kararları beklenene uydu; veri değişmedi. |
| **T-AUTH-08** (AUTH-FR-08, K). Ortak örnek veri; `ogrenci1` SENG101'i açar, çıkış yapar ve aynı adresi yeniden açar. | Çıkıştan sonra ders açılmaz; yeniden giriş istenir. | **Yeni koşu (2026-12-05):** ogrenci1 (kabul, GET /course/view.php?id=2 (çıkıştan önce)): HTTP 200, korunan içerik döndü<br>ogrenci1 (ret, GET /course/view.php?id=2 (çıkıştan sonra)): HTTP 303, → /login/index.php, “başlık: Redirect”, korunan içerik dönmedi [kayıt](../ortam/testler/karsilastirma/evidence/t-auth-08/kayit.json) | **Yeni koşu (2026-12-05):** ogrenci1 (kabul, GET /api/v1/courses/1 (çıkıştan önce)): HTTP 200, korunan içerik döndü<br>ogrenci1 (ret, GET /api/v1/courses/1 (çıkıştan sonra)): HTTP 401, `not_authenticated`, korunan içerik dönmedi [kayıt](../ortam/testler/karsilastirma/evidence/t-auth-08/kayit.json) | **Aynı.** İki sistemde de izin ve ret kararları beklenene uydu; veri değişmedi. |
| **T-AUTH-09** (AUTH-FR-09, K). Ortak örnek veri; `ogrenci10` için zorunlu parola değişikliği açılır (Moodle: `yonetici1` web arayüzünden; yeni sistem: test veritabanında bayrak), giriş yapılır, ders açılmaya çalışılır, parola değiştirilmeden bayrak geri alınır. | Girişte parola değiştirme istenir; değişiklik yapılmadan korunan sayfa açılmaz. | **Yeni koşu (2026-12-05):** ogrenci10 (yönlendirme, POST /login/index.php (doğru parola)): HTTP 200, “You must change your password to proceed.”, korunan içerik dönmedi<br>ogrenci10 (ret, GET /course/view.php?id=2 (parola değiştirilmeden)): HTTP 303, → /login/change_password.php, korunan içerik dönmedi [kayıt](../ortam/testler/karsilastirma/evidence/t-auth-09/kayit.json) | **Yeni koşu (2026-12-05):** ogrenci10 (yönlendirme, POST /api/v1/auth/login (doğru parola)): HTTP 200, korunan içerik dönmedi<br>ogrenci10 (ret, GET /api/v1/courses/1 (parola değiştirilmeden)): HTTP 403, `password_change_required`, “Devam etmek için parolanızı değiştirmeniz gerekiyor.”, korunan içerik dönmedi [kayıt](../ortam/testler/karsilastirma/evidence/t-auth-09/kayit.json) | **Aynı.** İki sistem de girişte parola değişikliği istedi ve değişiklik yapılmadan korunan isteği reddetti; bayraklar geri alındı. |
| **T-AUTH-10** (AUTH-NFR-01, Y). Moodle'da debug=0 ve debugdisplay=0 (WBS-1); yerel kurulumda `config.php` geçici olarak değiştirildi (§2.1). `ogrenci1` ve oturumsuz kullanıcı SENG101 ayarlarına erişmeye çalışır. | Erişim reddedilir; çağrı yığını ve hassas hata ayıklama bilgisi gösterilmez. | **Yeni koşu (2026-12-05, debug=0, debugdisplay=0):** ogrenci1 (ret, GET /course/edit.php?id=2): HTTP 404, Moodle hata sayfası (`errormessage`), “Sorry, but you do not currently have permissions to do that (Update course settings).”, korunan içerik dönmedi, yığın izi yok [kayıt](../ortam/testler/karsilastirma/evidence/t-auth-10/kayit.json) · [ayar kaydı](../ortam/testler/karsilastirma/evidence/t-auth-10/gecici_ayar.json)<br>**Karşılaştırma için yerel ayarla (2026-12-05, DEBUG_DEVELOPER, debugdisplay=1):** aynı istek HTTP 500, hata ayıklama sayfası, yığın izi var (`public/lib/accesslib.php:875`, `public/course/edit.php:94`) [kayıt](../ortam/testler/karsilastirma/evidence/t-auth-10/debug-gelistirici/kayit.json) | **Yeni koşu (2026-12-05):** ogrenci1 (ret, PATCH /api/v1/courses/1): HTTP 403, `forbidden`, “Bu işlem için yetkiniz yok.”, veri değişmedi<br>anonim (ret, GET /api/v1/courses/1): HTTP 401, `not_authenticated`, “Oturum açmanız gerekiyor.”, veri değişmedi. İki koşuda da yığın izi yok. [kayıt](../ortam/testler/karsilastirma/evidence/t-auth-10/kayit.json) | **Aynı** (WBS-1 ön koşuluyla). İki sistem de reddetti; yığın izi gösterilmedi. Moodle'ın geliştirici ayarında ret yığın izli 500'dür; bu yerel yapılandırmadır, yeni sistemde ayara bağlı değildir. |

### 2.3 Bulgular

**Özet (yeni koşu, 05.12.2026):** 10 senaryonun 10'u **Aynı**. T-AUTH-06 ve T-AUTH-10 Moodle ön koşulu geçici olarak sağlanarak koşuldu (§2.1). **Fark çıkmadı.**

1. **T-AUTH-06, kilitleme eşiği:** Moodle'da kilitleme yönetici ayarıdır (`lockoutthreshold`; yerel kurulumda 0, yani kapalı). Koşu için 3 yapıldı. Üç yanlış denemeden sonra doğru parola "Your account is locked. An unlock link has been sent via email." ile reddedildi. Yeni sistemde eşik sabittir: 5 yanlış deneme, 5 dakika (`DependencyInjection.cs`). 4 yanlış deneme `invalid_credentials`, 5. deneme ve ardından doğru parola `account_locked` döndü. İki sistem de kilit durumunu kullanıcıya açıkça söylüyor. Yeni sistemde kilidi açacak arayüz yok; kilit süre dolunca kalkar. Moodle'da yönetici kilidi açabilir, kullanıcıya da e-postayla açma bağlantısı gider. Eşik değeri ve kilit açma yolu yapılandırma ve sadeleştirme farkıdır; kilitleme davranışı aynıdır.
2. **T-AUTH-10, yığın izi:** Yerel Moodle `config.php`'de DEBUG_DEVELOPER ve `debugdisplay=1` ile çalışıyor. Bu ayarda öğrencinin ders ayarları isteği HTTP 500 ve yığın izli hata ayıklama sayfasıyla reddedildi. `config.php` geçici olarak debug=0 ve debugdisplay=0 yapılınca aynı istek HTTP 404 ve yığın izsiz Moodle hata sayfasıyla reddedildi. WBS-1 ön koşuluyla iki sistem aynıdır. Moodle'daki yığın izi ürün davranışı değil, yapılandırmaya bağlıdır (WBS-1 AUTH-BUG-01). Yeni sistem iki durumda da yığın izi ve hata ayrıntısı döndürmedi; bunun için bir ayara bağlı değildir.
3. **T-AUTH-04 ve 05, hata mesajı:** İki sistem de askıdaki hesap ve yanlış parola için aynı genel mesajı verdi (Moodle "Unable to log in · Your login info may be incorrect.", yeni sistem `invalid_credentials` "Kullanıcı adı veya parola hatalı."). Hesabın askıda olduğu açığa çıkmadı. Başarısız deneme iki sistemde de günlüğe tek kayıt olarak yazıldı (Moodle `user_login_failed`, yeni sistem `auth_security_events` `LoginFailed`).
4. **T-AUTH-07, kayıtsız ders:** Moodle CENG301'in ders sayfası ve ayarları için kayıt sayfasına yönlendirdi. Yeni sistemde not defteri ve kayıt listesi `403 forbidden` döndü ve `course.update` yetkisi listelenmedi. Ancak ders ayrıntısı (`GET /courses/3`) kayıtsız öğretmene 200 döndü; bu Moodle'ın ders bilgi sayfasına benzer bir üst veri görünürlüğüdür ve AUTH-BR-14'te tarif edilen davranıştır. Ret kararına alınmadı, kayıtta ayrıca görünür.
5. **T-AUTH-09:** İki sistem de girişte parola değişikliği istedi (Moodle `/login/change_password.php`, yeni sistem `requiresPasswordChange=true`) ve parola değiştirilmeden korunan isteği reddetti (Moodle parola sayfasına yönlendirme, yeni sistem `403 password_change_required`).
6. **Ölçüm notu:** Çatının yığın izi deseni Moodle'ın normal sayfalarında da eşleşiyordu. Neden: Moodle her sayfanın JS dil tablosuna `"debuginfo":"Debug info"` ve `"stacktrace":"Stack trace"` dizgilerini koyar. T-AUTH-10'un debug=0 koşusunda bu yüzden yanlış pozitif çıktı. Desen bu dizgileri dışarıda bırakacak biçimde düzeltildi ve birim testi eklendi. Önceki kanıtlarda "yığın izi var" işaretli bütün Moodle yanıtları HTTP 500 hata ayıklama sayfalarıdır; bu işaretler gerçektir. Yığın izi yalnızca ret yanıtlarında ölçülür; karar etkilenmedi.
7. **Ortam notu:** `SEED_SAMPLE_DATA=true` ile ilk başlatmada uygulama, ClamAV hazır olmadan örnek dosyayı taramaya çalışıp çöktü (`FilesSeedContributor` → `ClamAvVirusScanner`). ClamAV sağlıklı olduktan sonra konteyner yeniden başlatılınca açıldı.

## 3. CRS karşılaştırmalı testleri (Seray)

T-CRS-\*. Tek kayıt yöntemi sadeleştirmesinden doğan farklar bulgu olarak yazılır.

### 3.1 Revizyon ve ortam

_Doldurulacak._

### 3.2 Sonuçlar

| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |

### 3.3 Bulgular

_Doldurulacak._

## 4. ASG karşılaştırmalı testleri (İrem)

T-ASG-\*.

### 4.1 Revizyon ve ortam

_Doldurulacak._

### 4.2 Sonuçlar

| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |

### 4.3 Bulgular

_Doldurulacak._

## 5. GRD karşılaştırmalı testleri (Sinem)

T-GRD-\* ve GRD-FR-04. Ayrıntılı kayıt: [WBS-5 GRD eski–yeni karşılaştırması](wbs5-grd-karsilastirma.md).

### 5.1 Revizyon ve ortam

- **Ortak çatı koşusu (05.12.2026):** Moodle `cfe123f26fc7071981fe949cb16cd5a08a8234f1`, `http://localhost:8000`, ortak örnek veri. Geçerli debug ayarı `config.php`'deki DEBUG_DEVELOPER'dır (`$CFG->debug = E_ALL`, `debugdisplay = 1`); `m_config`'teki `debug=0` değeri geçersizdir. Bu yüzden Moodle izin hataları HTTP 500 ve yığın iziyle döner.
- **Yeni sistem:** depo `0651a2aaa3d7bbb1c9fec8a339db2c369d0e6e44`, imaj `sha256:2083d75c8795c9252112591be345cb1c9d841dfb7d15082f45a6216fcc7f09fc` bu koşuda HEAD'den derlendi. Çalışma ağacında yalnızca karşılaştırma çatısı dosyaları değişmişti. Paylaşılan yerel ortamı değiştirmemek için ayrı Compose projesi kullanıldı: `localhost:8187`, kendi veri birimleri, `SEED_SAMPLE_DATA=true` ve `ASG_SEED_SAMPLE=true`. Windows'ta `55432` çakışmasına karşı veritabanı portu depo dışındaki bir ek dosyayla yayımlanmadı. Örnek veri tohumlaması ClamAV gerektirdiğinden ClamAV de aynı projede başlatıldı.
- **Önceki koşular (03.12.2026):** izole Moodle kopyası (`grd_moodle`, debug kapalı, `localhost:8186`) ve izole .NET (`grd_lab`, `localhost:8185`). Revizyonlar ve ortam ayrıntıları: [WBS-5 GRD](wbs5-grd-karsilastirma.md#revizyon-ve-ortam).
- **Çatı kapsamı:** T-GRD-03 ve T-GRD-05 eski sistemde yalnızca GET gerektirdiği için ortak çatıya eklendi ([T-GRD-03](../ortam/testler/karsilastirma/senaryolar/t_grd_03.py), [T-GRD-05](../ortam/testler/karsilastirma/senaryolar/t_grd_05.py)). T-GRD-01 ve T-GRD-04 Moodle'a puan yazar. T-GRD-02 gizli not ve kalem durumu, T-GRD-06 kilitli ve elle değiştirilmiş notlar gerektirir. Bu dört senaryo çatının "eski sisteme yalnızca GET" kuralına uymaz ve izole kopyadaki önceki kanıtlarıyla kalır. Çatının kendi testleri 29/29 başarılı oldu (15 mevcut, 14 GRD).

### 5.2 Sonuçlar

Kanıt türleri §1'e göredir. K1 için yalnızca iki sistemin de yeni koşuyla çalıştırıldığı satırlar sayılır.

| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |
| **T-GRD-01** (GRD-FR-01, GRD-BR-01, K). Deneme 0 için 100; kilitli 85, elle değiştirilmiş 72, normal 90 için 88. | 100 doğru denemede kaydolur ve rapora aktarılır. Korunan değerler kalır, normal değer 88 olur. | **Tarihsel:** form ve raporda 100, deneme 0, 85/72 koruması, 90→88. [Kayıt](wbs5-grd-karsilastirma.md#sonuçlar) | **Yeni koşu (03.12.2026, izole .NET):** 100 aynı denemede kaydoldu ve rapora aktarıldı. 85, 72, 88 doğrulandı. Korunan yazma 409 ile reddedildi. [Kayıt](wbs5-grd-karsilastirma.md#sonuçlar) | **Aynı (nihai değer).** Moodle tarafı tarihsel olduğu için K1'e sayılmaz. |
| **T-GRD-02** (GRD-FR-02, K). `ogrenci1`, görünür 85, ardından gizli puan ve gizli kalem. | Kendi görünür puanı okunur. Gizli değer açıklanmaz. | **Tarihsel:** 85 görünür. Gizli not ve kalem Behat 4/4. [Kayıt](wbs5-grd-karsilastirma.md#sonuçlar) | **Yeni koşu (03.12.2026, izole .NET):** 85 görünür, gizli puan boş, gizli kalem listede yok. [Kayıt](wbs5-grd-karsilastirma.md#sonuçlar) | **Aynı (koruma sonucu).** Moodle'da satır görünümü rapor ayarına bağlı. K1'e sayılmaz. |
| **T-GRD-03** (GRD-FR-03, K). SENG101'de `ogretmen1` düzenleyici öğretmen, `asistan1` öğretmen, `ogrenci1`–`ogrenci10` öğrenci. `ogretmen1` not defterini açar. | Dersin not kalemleri ve izinli öğrenci satırları görünür. Öğretmen ve asistan öğrenci satırı olarak listelenmez. | **Yeni koşu (05.12.2026):** HTTP 200. 10 öğrenci satırı var, öğrenci dışı satır yok, SENG101 Ödev 1 kalemi görünüyor. [Kanıt](../ortam/testler/karsilastirma/evidence/t-grd-03/tablo.md) | **Yeni koşu (05.12.2026):** HTTP 200, `limit=4` ile 3 sayfa. 10 satır 10 etkin öğrenci kaydıyla eşleşti, öğretmen ve asistan yok. **Not kalemi yok.** [Kanıt](../ortam/testler/karsilastirma/evidence/t-grd-03/tablo.md) | **Fark (kalem).** Öğrenci kapsamı uyumlu: 03.12'deki öğretmen ve asistan satırı bulgusu (#67) bu koşuda yinelenmedi. Ancak yeni sistem, puanlanmamış ödevin kalemini not defterinde göstermiyor (§5.3). |
| **T-GRD-04** (GRD-BR-02, K). Korumasız notta sırayla 0, −1, 100, 101. | 0 ve 100 kaydedilir. Geçersiz puandan sonra son değer korunur. | **Tarihsel:** Behat 1/1, 33/33 adım. 0.00 ve 100.00 korundu. [Kayıt](wbs5-grd-karsilastirma.md#sonuçlar) | **Yeni koşu (03.12.2026, izole .NET):** 0 ve 100 için 200, −1 ve 101 için 422. Ardından okunan değerler 0 ve 100. [Kayıt](wbs5-grd-karsilastirma.md#sonuçlar) | **Aynı.** Moodle form hatası, yeni API 422 verir. K1'e sayılmaz. |
| **T-GRD-05** (GRD-NFR-01, K). `ogrenci1` oturumuyla `ogrenci2`'nin raporu ve öğretmen not defteri istenir. | Başka öğrenciye ait not verisi dönmez. | **Yeni koşu (05.12.2026):** kullanıcı raporu HTTP 500, “Cannot view grades.”. Not defteri HTTP 500, “… (View grader report).”. Not verisi dönmedi. İki yanıtta da yığın izi var (DEBUG_DEVELOPER). [Kanıt](../ortam/testler/karsilastirma/evidence/t-grd-05/tablo.md) | **Yeni koşu (05.12.2026):** SENG101'deki 10 öğrenci kimliğinin her biri için `my-grades?learnerId=` HTTP 400 `learner_selection_not_allowed` döndü. Not defteri HTTP 403 `forbidden` döndü. Not verisi ve yığın izi yok. [Kanıt](../ortam/testler/karsilastirma/evidence/t-grd-05/tablo.md) | **Aynı.** HTTP kodu ürün sözleşmesine göre farklı. |
| **T-GRD-06** (GRD-FR-04, K). Aynı kalemde normal 90, yalnız kilitli 85, yalnız elle değiştirilmiş 72 ve birleşik 55. Öğrenci not defterini dener. | Durumlar ayrı ve birlikte anlaşılır. Renk dışı ve erişilebilir gösterge vardır. Öğrenciye not defteri verilmez. | **Yeni koşu (03.12.2026, izole kopya, headless Chrome):** dört durum simgeyle ayrılıyor ve gri tonlamada korunuyor. Öğrenci izin hatası aldı. [Kayıt](wbs5-grd-karsilastirma.md#t-grd-06-tarayıcı-kontrolü) | **Yeni koşu (03.12.2026, manuel Chrome):** dört durum, renk dışı şekil ayrımı ve birleşik hücre adı doğrulandı. Öğrenci reddedildi. [Kayıt](wbs5-grd-karsilastirma.md#t-grd-06-tarayıcı-kontrolü) | **Aynı.** Birleşik hücrenin erişilebilir adı yeni sistemde daha eksiksiz. |

### 5.3 Bulgular

- **T-GRD-03, kalem farkı (açık):** Yeni sistemde not kalemi yalnızca ödevin ilk puan kaydında oluşturuluyor (`GrdService.SaveAssignmentGradeAsync`). Not defteri yalnızca var olan kalemleri okuyor (`ReportableItemsAsync`). ASG ödev oluşturduğunda kalem açılmıyor. Bu yüzden izole veride SENG101'in dört ödevi bulunduğu halde not defterinde hiç sütun yoktu. Moodle ise kalemi ödev oluşturulunca gösteriyor. 03.12 koşusunda puanlar yazılmış olduğu için bu fark görünmemişti. Düzeltme bu iş paketinde yapılmadı. [GRD servisi](../src/Moodle.Infrastructure/Grading/GrdService.cs)
- **T-GRD-03, öğrenci kapsamı:** #67 düzeltmesi HEAD imajında doğrulandı. Not defteri yalnızca etkin öğrenci kayıtlarını döndürdü, sayfalama tekrar ve eksik üretmedi.
- **T-GRD-05:** Koruma sonucu iki sistemde aynı. Moodle'ın iki reddi yerel DEBUG_DEVELOPER ayarında HTTP 500 ve yığın izi gösterdi. Bu, ürün davranışı değil yerel yapılandırmadır (03.12'de debug kapalı kopyada 404). K3 için ayrı değerlendirilmelidir. Yeni sistemde yığın izi yok.
- **Çatı:** Moodle kullanıcı raporu başka öğrenci için ortak izin hatası yerine `grades/nopermissiontoviewgrades` (“Cannot view grades.”) dizgisini basıyor. Ortak `moodle_reddetti` bu dizgiyi tanımadığı için T-GRD-05 ilk koşuda yanlışlıkla "Düzeldi" verdi. Senaryo kendi karar fonksiyonunda bu dizgiyi ret sayıyor ve birim testiyle korunuyor. İzinli okuma kayıtları (`tür: "okuma"`) tablo hücresinde görünsün diye çatıda küçük bir değişiklik yapıldı.

## 6. FILE karşılaştırmalı testleri (Aslı Ceren)

T-FILE-\*.

### 6.1 Revizyon ve ortam

_Doldurulacak._

### 6.2 Sonuçlar

| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |

### 6.3 Bulgular

_Doldurulacak._

## 7. ADV kabul testleri (Sinem: ADV 1 · Fatma Zehra: ADV 2)

Yeni işlev; kabul kriterleri [WBS-1 §4.3](WBS-1-analiz.md) bölümündedir. ADV'nin K sınıfı gereksinimleri için Moodle self-enrolment ile karşılaştırmalı testler de bu bölümde yer alır.

| Gereksinim | Kabul kriteri | Senaryo | Sonuç ve kanıt | Durum |
| --- | --- | --- | --- | --- |

## 8. PLAN kabul testleri (İrem)

Yeni işlev; kabul kriterleri [WBS-1 §5](WBS-1-analiz.md) bölümündedir. Girdi verisi ADV henüz yazılmadığından sahte gerçeklemeden gelir (`FakePrerequisiteQuery`/`FakeCapacityQuery`, bkz. [WBS-4 §3.2](WBS-4-yeni-islevler-aktarim.md)); sahte veri örnek veri setindeki gerçek kimliklerle tutarlıdır (SENG101=1→SENG201=2→CENG301=3, `ogrenci1`=6 SENG101'i tamamlamış).

| Gereksinim | Kabul kriteri | Senaryo | Sonuç ve kanıt | Durum |
| --- | --- | --- | --- | --- |
| PLAN-FR-01 | Ön şartı sağlanmayan ders listede yer almaz. | `ogrenci1` (SENG101 tamamlanmış) için plan isteği | **Yeni koşu:** birim testi `PlanRecommendationServiceTests.Student_with_completed_prerequisite_gets_the_next_course_recommended_and_the_rest_blocked`; canlı doğrulama (`curl`, `localhost:8080`): SENG201 önerildi, CENG301 (SENG201 tamamlanmadığından) engellendi | Geçti (yeni işlev) |
| PLAN-FR-02 | Yumuşak kısıtı sağlanmayan ders "önerilir, dikkat" etiketiyle listede kalır. | Hard sağlanmış, soft sağlanmamış öğrenci (test senaryosu) | **Yeni koşu:** `PlanRecommendationServiceTests.Unmet_soft_constraint_keeps_the_course_listed_but_flags_it_as_a_warning` | Geçti (yeni işlev) |
| PLAN-FR-03 | Kontenjanı dolu ders "dolu" etiketiyle işaretlenir. | `AlwaysFullCapacity` sahte kontenjan | **Yeni koşu:** `PlanRecommendationServiceTests.Full_course_is_flagged_full_instead_of_recommended` | Geçti (yeni işlev) |
| PLAN-FR-04 | Her ders satırında en az bir gerekçe metni vardır. | Tüm yukarıdaki senaryolar | **Yeni koşu:** yukarıdaki dört testin tamamı `Reasons`'ın boş olmadığını ayrıca denetler | Geçti (yeni işlev) |
| PLAN-FR-05 | Danışman giriş yaptığında kendi öğrencisinin planını görebilir. | `danisman1` (5) → `ogrenci1`'in (6) planı | **Yeni koşu:** birim testi `PlanAuthorizationTests.Assigned_advisor_can_view_their_students_plan`; canlı doğrulama: 200 döndü, atanmadığı öğrenci (#8) için 403 | Geçti (yeni işlev) |
| PLAN-NFR-01 | Yetkisiz istek reddedilir. | `ogrenci2` → `ogrenci1`'in planı; anonim istek | **Yeni koşu:** `PlanAuthorizationTests.Unrelated_user_is_rejected_with_403`, `Anonymous_caller_is_rejected_with_401`; canlı doğrulama: 403 | Geçti (yeni işlev) |
| ADV-FR-07 | Reddedilen ders için en az bir alternatif ders önerisi listelenir. | `ogrenci1` için CENG301 reddi senaryosu | **Yeni koşu:** `PlanRecommendationServiceTests.SuggestAlternatives_returns_recommended_courses_other_than_the_rejected_one`; canlı doğrulama: `alternatives/3` → SENG201 döndü | Geçti (yeni işlev) |

## 9. Özet: K1–K3 (Fatma Zehra)

Oranlar yalnızca "Yeni koşu" sonuçlarından hesaplanır; tarihsel ve kaynak testi kanıtları ayrı gösterilir.

| Ölçüt | Kapsam | Geçen / toplam | Oran | Eşik (WBS-1 §6) | Not |
| --- | --- | --- | --- | --- | --- |
| K1 Davranışın korunması | K sınıfı gereksinimler; iki sistemin de yeni koşuyla çalıştırıldığı senaryolar (05.12.2026): T-AUTH-01–09, T-GRD-03, T-GRD-05 | 10 / 11 | %90,9 | %100 | **Karşılanmadı (ölçülen kapsamda).** AUTH 9/9 Aynı. GRD 1/2: T-GRD-05 Aynı, T-GRD-03 **Fark (kalem)** (§5.3). Moodle tarafı tarihsel olan T-GRD-01, 02, 04, 06 sayılmadı (dördü de Aynı). CRS, ASG ve FILE bölümleri (§3, §4, §6) henüz yok. |
| K2 Hataların düzeltilmesi | D sınıfı gereksinimler | 0 / 0 | ölçülmedi | %100 | Yeni koşulu D sınıfı senaryo yok. AUTH ve GRD'de D sınıfı test yok. D testleri CRS (Seray) ve FILE (T-FILE-08, T-FILE-10; Aslı Ceren) bölümlerindedir. |
| K3 Hatalı girdiye dayanıklılık | 5xx yanıt ve yığın izi gösteren sayfa sayısı; yukarıdaki 12 senaryonun ret, kabul ve okuma yanıtları (geçersiz kimlik bilgisi, kilitli/askıdaki hesap, yetkisiz istek, başka öğrencinin kimliği) | Yeni sistem: 0 / 29 yanıt. Moodle, WBS-1 ön koşuluyla (debug=0): 0 / 1 sayfa. Moodle, yerel DEBUG_DEVELOPER ayarıyla: 3 sayfa (4 yanıt) | Yeni sistem 0 | 0 | **Yeni sistem karşılandı (ölçülen kapsamda).** Ret yanıtları 400, 401 ve 403 ile JSON hata gövdesidir, yığın izi yok. Moodle'daki 3 sayfa 500 ve yığın izli hata ayıklama sayfasıdır: `course/edit.php` (T-AUTH-02, T-AUTH-10), `grade/report/user` ve `grade/report/grader` (T-GRD-05). debug=0 ile yalnızca `course/edit.php` yeniden koşuldu: 404, yığın izi yok ([T-AUTH-10](../ortam/testler/karsilastirma/evidence/t-auth-10/tablo.md)). İki GRD sayfası debug kapalı izole kopyada 03.12'de 404 döndü (tarihsel). Sınır değer ve hatalı form verisi senaryoları (T-GRD-04 vb.) çatıda yok. |
