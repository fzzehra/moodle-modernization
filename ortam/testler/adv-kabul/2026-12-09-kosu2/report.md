# ADV 1 nihai kabul: 2. koşu (Playwright, 09.12.2026)

İlk koşunun kanıtı ayrı tutuldu: [../2026-12-09/report.md](../2026-12-09/report.md).

**Sonuç: kabul kısmen tamamlandı.**
- T-ADV-03 ve T-ADV-06 geçti.
- T-ADV-01, T-ADV-02 ve gizli ön koşul maskelemesi oturum açma adımında 5 sn bekleme süresini aştı. Senaryo adımlarına ulaşılmadı.
- Hiçbir ADV doğrulaması yanlış değer görmedi. Doğrulamalar ve başarı kriterleri değiştirilmedi.

## İlk koşudan farklar
- ADV spec'ine yalnız `test.describe.configure({ timeout: 120_000 })` eklendi (onay: Sinem). Ortak `playwright.config.mjs`, ASG spec'leri ve uygulama kodu değişmedi.
- Kaynak: worktree `main` 0d7b5ff'e ilerletildi. b730d67'den sonraki değişiklikler yalnız WBS-6 K11 belgeleri; `adve2e` image (b730d67) işlevsel olarak günceldir.
- Runner (`run-isolated.sh`) tek spec seçemediği için bütün paket yeniden koşuldu. Aynı izole `adve2e` ortamı kullanıldı. Yeni rastgele fixture kullanıcıları oluşturuldu ve koşu sonunda silindi.
- Koşu başlangıcı 10:58:05Z; test kısmı 10,7 dk.

## ADV sonuçları

| Senaryo | 2. koşu | Süre | Açıklama |
| --- | --- | --- | --- |
| T-ADV-01 (ADV-FR-01) | ✘ | 45,6 sn | Yönetici ve öğretmen girişi başarılı. Üçüncü oturumda (öğrenci) giriş sonrası `toHaveURL(/\/$/)` 5 sn içinde gerçekleşmedi. Öğretmenin giriş isteği 7,1 sn sürdü. Öğrenci hesabında `AccessFailedCount` 0, yani parola reddi yok. Ders oluşturulmadı. |
| T-ADV-02 (ADV-FR-02) | ✘ | 21,2 sn | Aynı neden: giriş sonrası yönlendirme 5 sn'yi aştı. |
| T-ADV-03 (ADV-FR-03) | **✓** | 15,6 sn | Zorunlu ön koşul sağlandı, yumuşak ön koşul uyarısı uygunluk yanıtında ve sayfada gösterildi. Tarayıcıdaki talep `201`, `softWarnings` yumuşak dersi içerdi, "Kaydınız yapıldı" gösterildi, öğrenci kaydoldu. Ders silindikten sonra talep aynı durum ve kararla `mine` listesinde kaldı. |
| T-ADV-06 (ADV-FR-06) | **✓** | 8,9 sn | Kontenjan 1/1 (learner2). Tıklanabilir talep düğmesi yok, API `409 adv_course_full`. İlk koşuda da geçmişti. |
| Gizli ön koşul maskelemesi | ✘ | 7,1 sn | Aynı neden. Günlükte yönlendirme 5 sn sınırında tamamlanıyor: `navigated to "http://modern:8080/"`. Senaryo adımlarına ulaşılmadı. İlk koşudaki kısmi kanıt (zaman aşımına kadar geçen doğrulamalar) [1. koşu raporunda](../2026-12-09/report.md). |

**Değerlendirme:**
- Kalan üç başarısızlık oturum açma yardımcısındaki `toHaveURL` beklemesinden kaynaklanıyor. Bu bekleme Playwright'ın varsayılan 5 sn `expect` süresini kullanır ve `asg-file.spec.mjs` ile aynı desendir. Ortam yükü altında giriş isteği 7 sn'ye kadar sürdü.
- ASG'nin "Gerçek FILE ve ClamAV" testi de aynı hatayla düştü.
- Bu bir uygulama hatası değil, ortam yavaşlığıdır. Yine de bu üç senaryo için kabul kanıtı oluşmadı.

## ASG sonuçları (ADV dışında, bilgi için)
- `asg-file.spec.mjs`: 8 geçti, 2 başarısız.
  - "Gerçek FILE ve ClamAV": giriş sonrası `toHaveURL`, 5 sn.
  - "Ortak FILE yöneticisi": taslak listesinde dosya bulunamadı. İlk koşuda da aynı.
- `asg-layout.spec.mjs`: 16 atlandı (`ASG_LAYOUT_FIXTURE` verilmedi).
- İlk koşuda başarısız olan bazı ASG testleri bu koşuda geçti; sonuçlar zamanlamaya duyarlı. ASG koduna müdahale edilmedi.
- Toplam: 10 geçti, 5 başarısız, 16 atlandı. Çıkış kodu 1.

## U-8 temizlik ve tarihsel kayıt doğrulaması
Ayrıntı: [u8-db-check.txt](u8-db-check.txt). Koşu öncesi taban: en büyük ders kimliği 15, işleme kaydı 12, en büyük talep kimliği 2.
- Bu koşuda oluşturulan dersler (16–24, ASG dersleri dahil) silindi, her biri için ADV işleme kaydı var. Kalan ders yok.
- Kalan ön koşul kuralı 0, kontenjan 0, test derslerine ait tamamlama 0.
- Yeni talep 3 (ders 19, T-ADV-03 hedefi) AutoApproved (4), karar alanları dolu, `CourseDeletedAt` dolu.
- İlk koşunun talepleri 1 ve 2 değişmeden duruyor.
- Fixture kullanıcısı kalmadı (0).

## Sonraki adım (onay bekliyor)
ADV spec'indeki oturum açma yardımcısında yalnız giriş sonrası yönlendirme beklemesine açık süre verilmesi önerilir: `await expect(page).toHaveURL(/\/$/, { timeout: 30_000 })`. Beklenen URL ve diğer bütün doğrulamalar aynı kalır; yalnız bekleme süresi değişir. Ardından üçüncü koşuyla T-ADV-01, T-ADV-02 ve maskeleme yeniden doğrulanmalı. ASG spec'indeki aynı desen ASG sahiplerine bildirilmeli.

## Kanıt dosyaları
- [run-isolated.txt](run-isolated.txt): runner çıktısı, ANSI kodları ve satır sonu boşlukları temizlendi.
- [u8-db-check.txt](u8-db-check.txt): U-8 veritabanı kontrolü.
