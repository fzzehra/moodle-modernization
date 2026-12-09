# ADV 1 nihai kabul: 3. koşu (Playwright, 09.12.2026)

Önceki koşuların kanıtı ayrı tutuldu: [1. koşu](../2026-12-09/report.md), [2. koşu](../2026-12-09-kosu2/report.md).

**Sonuç: ADV 1 kabulü tamamlandı.** Beş ADV senaryosunun beşi de geçti: T-ADV-01, T-ADV-02, T-ADV-03, T-ADV-06 ve gizli ön koşul maskelemesi. Doğrulamalar ve başarı kriterleri hiçbir koşuda değiştirilmedi.

## 2. koşudan farklar
- ADV spec'inin oturum açma yardımcısında yalnız giriş sonrası yönlendirme beklemesine açık süre verildi: `await expect(page).toHaveURL(/\/$/, { timeout: 30_000 })` (onay: Sinem). Beklenen URL aynı kaldı. 120 sn'lik ADV test süresi korundu.
- Ortak `playwright.config.mjs`, ASG spec'leri ve uygulama kodu değişmedi.
- Kaynak: worktree `main` af2fd89. b730d67'den sonraki değişiklikler yalnız `docs/` ve `ortam/` altında; `adve2e` image (b730d67) işlevsel olarak günceldir.
- Runner (`run-isolated.sh`) tek spec seçemediği için bütün paket koşuldu: 31 test, 1 worker. Aynı izole `adve2e` ortamı kullanıldı. Yeni rastgele fixture kullanıcıları oluşturuldu ve koşu sonunda silindi.
- Koşu başlangıcı 11:46:52Z; test kısmı 3,4 dk. Çıkış kodu 0.

## ADV sonuçları

| Senaryo | 3. koşu | Süre | Önceki koşular |
| --- | --- | --- | --- |
| T-ADV-01 (ADV-FR-01) | **✓** | 19,7 sn | 1. koşu zaman aşımı (30 sn), 2. koşu giriş beklemesi (5 sn) |
| T-ADV-02 (ADV-FR-02) | **✓** | 9,5 sn | 1. koşu zaman aşımı, 2. koşu giriş beklemesi |
| T-ADV-03 (ADV-FR-03) | **✓** | 8,4 sn | 1. koşu zaman aşımı, 2. koşu ✓ |
| T-ADV-06 (ADV-FR-06) | **✓** | 8,8 sn | 1. ve 2. koşu ✓ |
| Gizli ön koşul maskelemesi | **✓** | 11,5 sn | 1. koşu zaman aşımı, 2. koşu giriş beklemesi |

Doğrulananlar (spec: `tests/e2e/specs/adv-acceptance.spec.mjs`):
- **T-ADV-01:** Öğretmen zorunlu ön koşulu arayüzden tanımladı. Öğrenci uygunluk ekranında ön koşulu ders etiketiyle gördü.
- **T-ADV-02:** Zorunlu ön koşul sağlanmadan tarayıcıda gönderilebilir talep düğmesi yok, API `422 adv_prerequisite_not_met`.
- **T-ADV-03:** Yumuşak ön koşul uyarısına rağmen talep `201` ile oluştu ve öğrenci kaydoldu. Ders silindikten sonra talep aynı durum ve kararla `mine` listesinde kaldı.
- **T-ADV-06:** Kontenjan 1/1 iken (ikinci öğrenci learner2 ile dolu) gönderilebilir düğme yok, API `409 adv_course_full`.
- **Maskeleme:** Gizli dersin adı, kısa adı, `Ders #id` biçimi ve notu uygunluk, 422 ve 201 yanıtlarında ve sayfa metninde görünmedi. Öğretmenin K9b listesi de kontrol edildi.

**Değerlendirme:** 1. ve 2. koşulardaki başarısızlıklar ortam yavaşlığından kaynaklanan bekleme süreleriydi; hiçbir ADV doğrulaması yanlış değer görmedi. Bu koşuda beş senaryo da kabul kanıtı üretti.

## ASG sonuçları (ADV dışında, bilgi için)
- `asg-file.spec.mjs`: 10 testin 10'u geçti.
  - 1. ve 2. koşuda düşen "Ortak FILE yöneticisi" (taslak listesinde dosya bulunamadı) bu koşuda geçti.
  - 2. koşuda giriş beklemesiyle düşen "Gerçek FILE ve ClamAV" de geçti.
  - Üç koşudaki farklı sonuçlar ASG testlerinin zamanlamaya duyarlı olduğunu gösteriyor.
- `asg-layout.spec.mjs`: 16 atlandı (`ASG_LAYOUT_FIXTURE` verilmedi).
- ASG spec'leri ve kodu değiştirilmedi. ASG spec'indeki giriş beklemesi hâlâ varsayılan 5 sn kullanıyor; bu, ASG sahiplerine bildirilmeli.
- Toplam: 15 geçti, 0 başarısız, 16 atlandı.

## U-8 temizlik ve tarihsel kayıt doğrulaması
Ayrıntı: [u8-db-check.txt](u8-db-check.txt). Koşu öncesi taban: en büyük ders kimliği 15 (ASG artığı), 20 işleme kaydı (en büyük CourseId 24), en büyük talep kimliği 3.
- Bu koşuda oluşturulan dersler (25–39) silindi, her biri için ADV işleme kaydı var. 24'ün üstünde kalan ders yok.
- Kalan ön koşul kuralı 0, kontenjan 0, test derslerine ait tamamlama 0.
- Yeni talepler 4 (ders 31) ve 5 (ders 35): AutoApproved (4), `DecidedAt` dolu, `CourseDeletedAt` dolu.
- Önceki koşuların talepleri 1–3 değişmeden duruyor.
- AutoApproved taleplerde `DecidedByUserId` boş, çünkü karar sistem tarafından verildi. `decided` sütunu 2. koşudaki gibi `DecidedAt` doluluğunu gösterir.
- Fixture kullanıcısı kalmadı (0).

## Kanıt dosyaları
- [run-isolated.txt](run-isolated.txt): runner çıktısı, ANSI kodları temizlendi.
- [u8-db-check.txt](u8-db-check.txt): U-8 veritabanı kontrolü.
