# T-ADV-07 (ADV-FR-07) gerçek tarayıcı kabulü (Playwright, 09.12.2026)

**Sonuç: geçti.** Öğrencinin kendi reddedilmiş talebinin ayrıntısında ret durumu ve gerekçesi gösterildi. Gerekçenin altında görünür bir alternatif ders listelendi. Öğrencinin göremediği gizli ders listede yer almadı.

## Ortam
- Kaynak: worktree `moodle-modernization-adv-t07`, branch `sinem/adv-t07-acceptance`, main `198755d` (#184 dahil).
- İzole compose projesi `adve2e`: image bu kaynaktan yeniden derlendi. Mevcut volume'ler korundu: veritabanı, dosyalar, anahtarlar ve ClamAV.
- Tarayıcı: `mcr.microsoft.com/playwright:v1.56.1-noble`, Chromium, 1 worker.
- Kullanıcılar: `tests/Moodle.E2eFixtures` ile rastgele oluşturuldu; yönetici, öğretmen ve iki öğrenci. Koşu sonunda silindi.

## Senaryo
Spec: `tests/e2e/specs/adv-alternatives.spec.mjs` (#184). **Değiştirilmeden** koşuldu.
- Öğrenci giriş yaptı, "Kayıt taleplerim" üzerinden talebin ayrıntısını açtı.
- Tarayıcının yaptığı `GET /api/v1/students/me/plan/alternatives/{reddedilen ders}` isteği `200` döndü.
- Durum "Reddedildi" olarak gösterildi.
- Gerekçe görünürdü ve "Belirtilmedi" değildi.
- "Alternatif ders önerileri" bölgesinde görünür alternatifin kısa adı göründü. Gizli dersin kısa adı görünmedi.
- Öneri bölümü belge sırasında gerekçeden sonra geliyor.

| Adım | Sonuç | Süre |
| --- | --- | --- |
| Hazırlık (`hazirlik/t07-prep.spec.mjs`) | ✓ | 12,2 sn |
| **T-ADV-07** (`specs/adv-alternatives.spec.mjs`) | **✓** | 9,4 sn |
| Temizlik (`hazirlik/t07-cleanup.spec.mjs`) | ✓ | 10,4 sn |

Ayrıntı: [run-t07.txt](run-t07.txt). Koşu çıkış kodu 0.

## Hazırlanan veri
Spec, hazırlanmış bir reddedilmiş talep bekler (ortam değişkenleri `ADV_ALTERNATIVES_*`). Veri depo dışındaki bir hazırlık adımıyla, yalnız gerçek API'ler üzerinden oluşturuldu. Adımın kopyası [hazirlik/](hazirlik/) klasöründe. Kimlikler: [t07-state.json](t07-state.json).
- **Dersler:**
  - reddedilen ders: görünür, danışman onayı açık (ders 40);
  - görünür alternatif: ders 41;
  - gizli ders: `visible=false`, ders 42.

  Öğrencinin hiçbir derste rolü yok.
- **Talep:** Öğrenci reddedilecek derse talep verdi: `201`, talep 6, durum Pending (1).
- **Ret:** Site yöneticisi gerçek karar ucuyla (`POST /api/v1/enrollment-requests/6/decision`) gerekçeli ret verdi: `200`, durum Rejected (3).
  - `adv.request.decide` site bağlamında yalnız site yöneticisinde bulunuyor.
  - Danışman ataması tablosuna doğrudan yazılmadı.
- **API ön kontrolü** (tarayıcıdan bağımsız):
  - Öğrencinin alternatif yanıtında ders 41 vardı; 42 ve 40 yoktu.
  - Yanıt 5 ders içeriyordu. Diğerleri ortamdaki önceden var olan görünür dersler; PLAN reddedilen ders dışındaki bütün önerilen görünür dersleri döndürür.

## Veritabanı doğrulaması
- [db-before-cleanup.txt](db-before-cleanup.txt):
  - Talep 6: ders 40, Status 3, gerekçe kayıtlı, `DecidedAt` ve `DecidedByUserId` dolu.
  - Ders 42 `Visible=false`.
- [db-after-cleanup.txt](db-after-cleanup.txt):
  - 40–42 numaralı dersler silindi, her biri için ADV silme kaydı var.
  - Ön koşul kuralı ve kontenjan kalıntısı yok.
  - Talep 6 tarihsel kayıt olarak kaldı: Status 3, gerekçe aynı, `CourseDeletedAt` dolu.
  - Fixture kullanıcısı kalmadı.
- Taban: [baseline.txt](baseline.txt). Değerler sırasıyla en büyük ders kimliği, ders sayısı, en büyük talep kimliği, silme kaydı sayısı ve E2E kullanıcı sayısı: `15|4|5|35|0`.

## Gözlemler
- Spec gerekçenin "Belirtilmedi" olmadığını doğruluyor, ama metnin karar ucuna verilen gerekçeyle aynı olduğunu doğrulamıyor. Gerekçe metni veritabanında doğrulandı.
- Spec kendi süre değerlerini kullanıyor: test için varsayılan 30 sn, giriş sonrası beklemede 5 sn. Bu koşuda aşılmadı. Önceki ADV koşularında yavaş ortamda bu tür süreler aşılmıştı.
- Uygulama günlüğünde hata ya da istisna yok.

## Hassas veri
- Kanıt dosyalarında veritabanı parolası, fixture parolası, çerez ve belirteç değeri yok. Fixture kullanıcı adları da yok.
- Hazırlık betiği parolayı yalnız konteyner içinde, geçici bir dosya üzerinden spec'e verir. Dosya hemen silinir; parola yazdırılmaz.
- Uygulama konteyneri günlüğü de tarandı: parola, çerez ve belirteç eşleşmesi 0.
