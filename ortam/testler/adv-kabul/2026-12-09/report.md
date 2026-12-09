# ADV 1 nihai kabul koşusu (Playwright, 09.12.2026)

**Sonuç: kabul tamamlanmadı.** Beş ADV senaryosundan yalnız T-ADV-06 geçti. Diğer dördü 30 saniyelik varsayılan test süresi içinde bitmedi. Hiçbir ADV doğrulaması (assertion) başarısız olmadı. Testler gevşetilmedi. Yeniden koşu bekleniyor.

## Ortam
- Kaynak: `main` b730d67, #178 öğrenci arayüzü dahil. Worktree daha sonra 8a922c9'a ilerletildi; arada yalnız WBS-6 belgeleri değişti, uygulama kodu aynı.
- Değişiklikler commit edilmedi:
  - ADV spec: `tests/e2e/specs/adv-acceptance.spec.mjs`.
  - İkinci öğrenci fixture'ı: `tests/Moodle.E2eFixtures/Program.cs`.
- İzole Compose projesi `adve2e`:
  - `docker/docker-compose.yml` ve `docker/docker-compose.v2-test.yml` ile yerel override.
  - Uygulama yalnız `127.0.0.1:8189`'da; DB portu dışarı açık değil. Ağ `adve2e_default`.
  - PostgreSQL 17, gerçek ClamAV, `SEED_SAMPLE_DATA=true`.
  - Diğer Docker ortamlarına dokunulmadı.
- Yürütücü: `tests/e2e/run-isolated.sh`, `E2E_DOCKER_NETWORK=adve2e_default`.
  - Çalışma ağacındaki kopya `core.autocrlf` yüzünden CRLF olduğu için Git blob'uyla bayt bayt aynı LF kopyası çalıştırıldı.
  - Betik bütün spec'leri tek worker ile sırayla koşar.
- Koşu: 08:58:44Z – 10:49:50Z. Süre büyük ölçüde Playwright image indirmesi; test kısmı 23,9 dk.
- Gerçek Identity fixture'ı rastgele kullanıcılar oluşturdu: SiteAdmin, öğretmen, learner ve learner2. EXIT trap bu kullanıcıları sildi; `admin.json` kaldırıldı.

## ADV sonuçları

| Senaryo | Sonuç | Süre | Açıklama |
| --- | --- | --- | --- |
| T-ADV-01 (ADV-FR-01) | ✘ zaman aşımı | 36,7 sn | Tarayıcı açılışı 13,5 sn, ilk `/login` 26,6 sn. Süre, ilk oturum açılışı sırasında doldu; ders oluşturmaya sıra gelmedi. |
| T-ADV-02 (ADV-FR-02) | ✘ zaman aşımı | 31,5 sn | Tarayıcı açılışı 19,6 sn. Süre, kurulum (ders ve ön koşul) sonrası uygunluk yanıtı beklenirken doldu. |
| T-ADV-03 (ADV-FR-03) | ✘ zaman aşımı | 32,4 sn | Uygunluk ve talep yanıtları alındıktan sonra süre doldu. Temizlik kural silerken kesildi. |
| T-ADV-06 (ADV-FR-06) | **✓ geçti** | 25,3 sn | Kontenjan 1/1, ikinci öğrenci (learner2) ile dolduruldu. Tarayıcıda tıklanabilir talep düğmesi yok, gerekçe "Dersin kontenjanı dolu." API `409 adv_course_full`. Öğrenci kaydedilmedi. |
| Gizli ön koşul maskelemesi | ✘ zaman aşımı | 33,8 sn | Süre son K9b doğrulamaları sırasında doldu. Trace'e göre süre dolmadan şu adımların doğrulamaları hatasız geçti: zorunlu gizli ön koşulda uygunluk ağ yanıtı ve sayfa (gizli kimlik ve ad yok), maskelenmiş `422` gövdesi, önerilen gizli ön koşulda uygunluk yanıtı, tarayıcıdaki talep ve öğretmenin yönetim listesi isteği. Kısmi kanıttır; test geçmediği için kabul sayılmaz. |

Ayrıntılı adım süreleri: [adv-trace-timings.txt](adv-trace-timings.txt). Koşu günlüğü: [run-isolated.txt](run-isolated.txt). Güvenlik nedeniyle günlükteki oturum çerezi, antiforgery çerezi ve `X-CSRF-TOKEN` değerleri `<gizlendi>` ile maskelendi; başlık adları korundu. Satır sonu boşlukları temizlendi, başka içerik değişmedi.

**Değerlendirme:** Başarısızlıkların hepsi `Test timeout of 30000ms exceeded`. Playwright'ın 30 saniyelik varsayılan bütçesi tarayıcı başlatmayı da kapsar. Koşu sırasında aynı makinede başka Docker ortamları da çalışıyordu (Docker VM toplam bellek 3,7 GiB). Hiçbir ADV beklentisi yanlış değer görmedi. Bu koşu, T-ADV-01/02/03 ve maskeleme için kabul kanıtı sayılmaz.

## ASG sonuçları (ADV kapsamı dışında, bilgi için)
- `asg-file.spec.mjs`: 5 geçti, 5 başarısız.
  - Başarısızlar:
    - "Başka öğrencinin taslağına erişim reddedilir": örnek hesapla girişte `toHaveURL` başarısız.
    - Tam senaryo A ve B: zaman aşımı.
    - Ortak FILE yöneticisi: taslak listesinde dosya bulunamadı.
    - FILE çöp kutusu: zaman aşımı, ardından `toHaveCount` beklentisi karşılanmadı.
  - ASG kodu ve spec'i değiştirilmedi. Bu sonuçlar ASG sahiplerine bilgi olarak iletilmeli.
- `asg-layout.spec.mjs`: 16 test atlandı. `ASG_LAYOUT_FIXTURE` verilmediğinde spec kendini atlar.
- Toplam: 6 geçti, 9 başarısız, 16 atlandı. Çıkış kodu 1.

## U-8 temizlik doğrulaması
Ayrıntı: [u8-db-check.txt](u8-db-check.txt). Koşu öncesi taban: en büyük ders kimliği 3, işleme kaydı 0, talep 0.
- ADV testlerinin oluşturduğu dokuz dersin (4–12) CRS satırı silindi. Her biri için ADV işleme kaydı (`adv_course_deletion_receipts`) var.
- Kalan ön koşul kuralı 0, kontenjan satırı 0, test derslerine ait tamamlama kaydı 0.
- Kayıt talepleri tarihsel kayıt olarak kaldı:
  - Talep 1: ders 8, T-ADV-03 hedefi.
  - Talep 2: ders 12, maskeleme testindeki önerilen hedef.
  - İkisi de AutoApproved (4), karar alanları dolu, `CourseDeletedAt` dolu. Sözleşme §6 ile uyumlu.
- Ders 15 ("E2E isolated") kaldı. ASG tam senaryosunun yarıda kalan temizliğine aittir, ADV'ye ait değildir.
- Zaman aşımına uğrayan ADV testlerinde de kalıntı kalmadı.
- `CourseDeletedAt` API'de dönmediği için bu alan yalnız veritabanında doğrulandı. API değişikliği yapılmadı (karar: Sinem).

## Sonraki adım (onay bekliyor)
Yalnız ADV spec'i için test süresi bütçesinin yükseltilmesi önerilir, örneğin 120 sn (`test.describe.configure({ timeout: 120_000 })`). Doğrulamalar değişmez. Ardından yeniden koşu yapılmalı. Ortak `playwright.config.mjs` değişmez.
