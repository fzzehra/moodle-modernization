# ADV K sınıfı Moodle karşılaştırması: sonuç raporu

Koşu: 2026-12-09, `run.wbbg692y` (19:29 UTC'de başladı). Ham kanıt: [kayit.json](kayit.json); çatının ürettiği tablo: [tablo.md](tablo.md).
Senaryolar: `ortam/testler/karsilastirma/senaryolar/t_adv_06.py`, `t_adv_06_tf.py`, `t_adv_br01.py`, `t_adv_br02.py`,
`t_adv_br04.py` ve ortak yardımcılar `_adv.py`. Komut:

```
python -I ortam/testler/karsilastirma/calistir.py T-ADV-06 T-ADV-06-TF T-ADV-BR01 T-ADV-BR02 T-ADV-BR04 --cikti <dizin> --derlendi
```

Bu rapor ortak WBS-5, ADV.md ve izlenebilirlik belgelerine henüz işlenmedi. Bekleyen PR'lar merge edildikten sonra
işlenecek.

## 1. Gereksinim bazında sonuç

| Gereksinim | Senaryo | Sonuç | Özet |
| --- | --- | --- | --- |
| ADV-FR-06, ADV-BR-03 | T-ADV-06 | **Aynı** | Kontenjan 1 iken ilk öğrenci kaydoldu. İkinci öğrenci reddedildi (Moodle: düğme gizli, "Maximum number of users allowed to self-enrol was already reached."; yeni: `409 adv_course_full`, `canSubmit=false`). İkinci öğrenci için kayıt oluşmadı; ilk kayıt değişmedi. |
| ADV-FR-06, ADV-BR-03 (tasarım farkı) | T-ADV-06-TF | **Fark (bilinçli)** | Kontenjan 1 ve derste elle kayıtlı bir öğrenci varken Moodle self-enrolment'ı kabul etti, yeni sistem talebi reddetti. Kontenjan sayımındaki bilinçli tasarım farkı ölçüldü (§3, F1). Kusur değildir. |
| ADV-BR-01 | T-ADV-BR01 | **Aynı** | Kaydeden (Moodle `modifierid`, yeni `EnrolledBy`) ve kayıt zamanı (Moodle `timecreated`, yeni `EnrolledAt`) iki sistemde de işlemi yapan kullanıcı ve işlem anıyla (±5 sn pencere) yazıldı. Öğrencinin kendi kaydında kaydeden öğrencinin kendisi, elle kayıtta yöneticidir. |
| ADV-BR-02 | T-ADV-BR02 | **Kısmen** | Aynı yol ve aynı yöntemle yapılan ikinci denemeler iki sistemde de yeni kayıt oluşturmadı; kabul ölçütü iki sistemde de karşılandı. Farklı yöntemle yapılan ikinci kayıtta (3. adım) bilinçli tasarım farkı var (§3, F2). |
| ADV-BR-04 | T-ADV-BR04 | **Kısmen** | Altı elle kayıt denemesinde karar iki sistemde de ders bağlamındaki role göre aynı verildi. Aynı öğretmen bir derste kabul, diğerinde ret aldı; reddedilen isteklerde veri değişmedi. Kontenjan ayarı yetkisinde bilinçli tasarım farkı var (§3, F3). |

"Kısmen" şu anlama gelir: eşdeğer koşullu adımların hepsi aynı sonucu verdi, aynı senaryodaki tasarım farkı adımı farklı
sonuç verdi. Hiçbir senaryoda eşdeğer koşullu bir adım farklı sonuç vermedi.

Çatının özetinde "(beklenen: Aynı)" görünür, çünkü `beklenen_durum` K sınıfı için her zaman Aynı döner
(`karsilastirma.py`). Bu yüzden T-ADV-06-TF, T-ADV-BR02 ve T-ADV-BR04 için `calistir.py`'nin çıkış kodu 1'dir. Bu
senaryoların beklenen sonucu, `beklenen` metninde tasarım farkının ölçümü olarak yazılıdır. Çatıdaki genel kural
değiştirilmedi.

## 2. Eşdeğer koşullu adımlar

Aşağıdaki adımlar karara girer (gözlem türü `kabul`/`ret`).

| Senaryo / adım | Moodle | Yeni sistem | Sonuç |
| --- | --- | --- | --- |
| T-ADV-06: `ogrenci7` boş derse (kontenjan 1) kendi kaydı | 200, self kaydı oluştu | 201, talep otomatik onaylandı (durum 4), Student kaydı oluştu | Aynı |
| T-ADV-06: `ogrenci6` dolu derse kendi kaydı | 200, düğme yok, kontenjan uyarısı, kayıt yok | 409 `adv_course_full`, kayıt/talep yok | Aynı |
| T-ADV-BR01: `ogrenci7` kendi kaydı | kaydeden `ogrenci7`, zaman pencerede | kaydeden `ogrenci7`, zaman pencerede | Aynı |
| T-ADV-BR01: `yonetici1` `ogrenci6`'yı elle kaydeder | kaydeden `yonetici1`, zaman pencerede | kaydeden `yonetici1`, zaman pencerede | Aynı |
| T-ADV-BR02 1: kendi kaydının aynı yolla tekrarı | 200, düğme yok, tek self satırı | 403 `forbidden` (`canSubmit=false`), tek kayıt | Aynı |
| T-ADV-BR02 2: elle kaydın aynı yöntemle tekrarı | 200, tek manual satırı | 409 `enrolment_conflict`, tek kayıt | Aynı |
| T-ADV-BR04: A'da düzenleme yetkili öğretmen (`ogretmen1`) | kabul | 201 kabul | Aynı |
| T-ADV-BR04: A'da düzenleme yetkisiz öğretmen (`ogretmen2`) | 404 "Sorry, but you do not currently have permissions to do that (Enrol users)." | 403 `forbidden` | Aynı (ret, veri değişmedi) |
| T-ADV-BR04: A'da öğrenci (`ogrenci7`) | 404 izin hatası | 403 `forbidden` | Aynı |
| T-ADV-BR04: A'da rolü olmayan danışman (`danisman1`) | 200, ders kayıt sayfasına yönlendirme (`require_login`) | 403 `forbidden` | Aynı |
| T-ADV-BR04: B'de rolü olmayan, A'da düzenleme yetkili öğretmen (`ogretmen1`) | 200, ders kayıt sayfasına yönlendirme | 403 `forbidden` | Aynı |
| T-ADV-BR04: B'de düzenleme yetkili, A'da yetkisiz öğretmen (`ogretmen2`) | kabul | 201 kabul | Aynı |

Bazı adımlarda ret mekanizması farklıdır, sonuç aynıdır:
- Moodle dolu dersi veya var olan kaydı kayıt düğmesini gizleyerek reddeder. Yeni sistem aynı durumu HTTP koduyla
  reddeder.
- Yeni sistemde, derste rolü olan kullanıcının kayıt talebi `AdvRequestCreate` politikasıyla `403` döner.
- Moodle rolü olmayan kullanıcıyı `require_login` ile ders kayıt sayfasına yönlendirir.

Karar ölçütü veri durumudur: her ret adımında kayıt tablosu önce ve sonra okundu, değişmedi.

## 3. Bilinçli tasarım farkları

Bu adımlarda iki sisteme aynı girdi verildi, sonuç `fark` gözlemi olarak kaydedildi. Bu adımlar karar fonksiyonunda
eşdeğer koşullu sonucu bozmaz, senaryoyu "Kısmen" ya da "Fark" olarak işaretler.

| # | Konu | Moodle davranışı | Yeni sistem davranışı | Dayanak | Ölçüm |
| --- | --- | --- | --- | --- | --- |
| F1 | Kontenjan sayımı | Self örneğinin `customint3` sınırı yalnızca aynı örnekteki (`enrolid`) kayıtları sayar; elle kayıtlar sayılmaz (`enrol/self/lib.php` `can_self_enrol`, T-ADV-E01 ek bulgusu, ADV-BUG-04). | `maxActiveStudents` dersteki bütün etkin Student kayıtlarını sayar. | ADV ortak sözleşmeleri K2 | T-ADV-06-TF: Moodle kabul (ikinci öğrenci kaydı oluştu), yeni `409 adv_course_full` (`activeStudents=1`, `isFull=true`) |
| F2 | Kayıt benzersizliği | Benzersizlik kayıt yöntemi örneği başınadır (`user_enrolments (enrolid, userid)`); aynı öğrenci aynı derste self ve manual olarak iki satırla kayıtlı olabilir. | Benzersizlik ders başınadır, tek örtük kayıt yöntemi vardır. | WBS-4 §0, CRS-FR-06 sapması | T-ADV-BR02 3. adım: Moodle "2 kayıt satırı (self, manual)", yeni `409 enrolment_conflict`, tek kayıt |
| F3 | Kontenjan ayarı yetkisi | `enrol/self:config`: düzenleme yetkili öğretmen ve yönetici. Düzenleme yetkisiz öğretmen `enrol/editinstance.php` sayfasına erişemez. | `adv.capacity.manage`: dersin her öğretmeni ve site yöneticisi. | ADV ortak sözleşmeleri K4 | T-ADV-BR04: `ogretmen2` (A'da Teacher) Moodle'da 404 "You don't have permission to access this page.", kontenjan 5 kaldı; yeni 200, `maxActiveStudents` 9, `version` 2 |

Not: F3 yalnızca kontenjan ayarı içindir. Elle kayıt yetkisinde (`enrolment.create`) yeni sistem de Moodle gibi yalnızca
düzenleme yetkili öğretmene ve yöneticiye izin verir. Bunu §2'deki T-ADV-BR04 satırları gösteriyor.

## 4. Kapsam ve sınırlar

- **Danışman onayı yolu karşılaştırılmadı.** Yeni sistemde öğrencinin kendi kaydı danışman onayı kapalı derste
  otomatik onaylanan talep olarak ölçüldü. Moodle self-enrolment'ının onay adımı yoktur. Danışman onaylı talepte
  `EnrolledBy`'ın karar veren kişi olması yeni sistemin kendi testleriyle doğrulanır. Bu karşılaştırmanın konusu
  değildir.
- **Eşzamanlılık karşılaştırılmadı.** Kontenjanın eşzamanlı taleplerde aşılmaması (K1) yeni sistemin PostgreSQL
  testleriyle doğrulanır (`K1_Concurrent_auto_approvals_fill_exactly_the_capacity_and_leave_no_pending_rows`).
- **Mevcut kanıtlar yeniden üretilmedi:**
  - T-CRS-01–07 kanıtı (`evidence/t-crs-01-07`) ve yeni sistemin otomatik testleri olduğu gibi bırakıldı.
  - T-ADV-E01 ve T-ADV-E03 tarihsel Moodle deneyleridir; burada yalnızca F1'in dayanağı olarak anılır.
- Her senaryo yalnızca `TADV` önekli geçici dersler kullandı ve dersleri `finally` içinde sildi. Silme iki sistemde de
  doğrulandı (Moodle `m_course/m_enrol/m_user_enrolments/m_context` = 0; yeni `crs_courses/crs_enrolments/crs_sections`
  = 0). Koşu sonunda iki sistemde de `TADV%` dersi kalmadı.

## 5. Yan gözlem: ders silindikten sonra ADV satırları

Silme adımının hemen ardından yeni sistemde bazı `adv_course_capacities` ve `adv_enrolment_requests` satırları
görüldü. Bu sayılar `kayit.json`'da "ADV satırları (bilgi)" gözlemleriyle kayıtlıdır. Koşu bittikten sonra
(19:29 UTC'den sonra) yeniden kontrol edildi:
- **Kontenjan satırları:** silinmiş derslere ait `adv_course_capacities` satırı kalmadı (0). Temizlik U-8 olay
  işleyicisiyle asenkron yapılıyor; silmenin hemen ardından görülen satırlar bu gecikmeden kaynaklanıyor.
- **Kayıt talepleri:** silinmiş derslere ait 11 `adv_enrolment_requests` satırı var, hepsinde `CourseDeletedAt` dolu.
  Bu, U-8 tasarımına uygundur: talepler silinmez, karar geçmişi korunur (ADV.md §8, "Karar geçmişi korunur").

Sonuç: kusur bulunmadı. Bu gözlem karara girmez.

## 6. Ortam

Paylaşılan kurulumlara (Moodle 8000, yeni sistem 8080) ve diğer oturumların ortamlarına dokunulmadı.

**İzole Moodle kopyası**
- Konteynerler `advcmp-mdl-db` (postgres:17) ve `advcmp-mdl-web` (moodlehq/moodle-php-apache:8.3), adres
  `http://localhost:8191`, ağ `advcmp-net`.
- Veritabanı, paylaşılan Moodle veritabanının salt okunur `pg_dump` dökümünden kuruldu; 17 kullanıcı, 5 ders.
- Kaynak `cfe123f26fc7071981fe949cb16cd5a08a8234f1` revizyonu, salt okunur bağlandı.
- `config.php` izole kopyaya özgüdür: `debug=0`, `debugdisplay=0` (kanıtta `m_config` ile doğrulandı), e-posta
  gönderimi kapalı (`noemailever`).
- Yalnızca bu kopyada çalışma zamanı ayarı yapıldı: `opcache.validate_timestamps=0`, `opcache.memory_consumption=256`,
  `opcache.max_accelerated_files=20000`, `pcov.enabled=0`. Gerekçe: kaynak WSL'den bağlı olduğu için sayfa başına
  yaklaşık 7,5 sn süren zaman damgası denetimini kaldırmak. Bu ayarlar Moodle davranışını değiştirmez, kod salt
  okunurdur.
- `MOODLE_IZOLE_KOPYA=1`; `izole_kopya_dogrula` paylaşılan kurulumu reddeder.

**Yeni sistem**
- Compose projesi `advcmp-yeni`, adres `http://localhost:8192`; veritabanı portu dışarı açılmadı.
- `af2fd89afe08fd21bda474daa1e28d13cfb0e7ba`'dan derlendi, imaj
  `sha256:6b9800c6e0c510365a19237165d5b38f3d53f480debc2fefbfc7bce1c28bd55c`.
- `SEED_SAMPLE_DATA=true`, ClamAV dahil; gerçek AUTH ve ADV servisleri (`UseFakeIdentity=false`).
- Kanıttaki "çalışma ağacı kirli" ibaresi bu dalın senaryo dosyalarını gösterir. Uygulama kodu değiştirilmedi.

**Kimlik bilgileri:** örnek kullanıcıların kimlik bilgileri yalnızca süreç belleğinde kullanıldı. Kanıta yazılmadı,
parola değiştirilmedi. Moodle `sesskey` değeri kanıtta `sesskey=***` olarak maskelendi.

**Kendi testleri:** çatının birim testleri `python -I -m unittest discover -s ortam/testler/karsilastirma -t
ortam/testler/karsilastirma` ile 82/82 geçti.
