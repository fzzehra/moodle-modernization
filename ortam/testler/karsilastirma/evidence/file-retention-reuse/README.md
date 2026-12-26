# FILE saklama ve yeniden kullanım • 26.12.2026

[Eski koşu](legacy.json) Moodle cfe123f, [yeni koşu](modern.json) 330709fe (uygulama kaynakları b54788c ile aynı). Bu ek doğrulama WBS-5 T-FILE-07 sonucunu veya T-FILE-08/10 kanıtlarını değiştirmez. İki tarafta aynı veri bütünlüğü kuralı farklı servis düzeyi mekanizmalarıyla sınandı.

| Risk | Moodle | Yeni sistem |
|---|---|---|
| FILE-BUG-03 | Yeni silinen tekil içerik çöpteydi. Dosya sistemi bakımı hemen çağrılınca silindi. | 24 saatlik sınırda eski kayıt ve içerik silindi. 5 saat önce çöpe taşınan dosyanın kaydı ve içeriği korundu. |
| FILE-BUG-04 | Silme kararı ile fiziksel taşıma arasına aynı içerikle yeni kayıt eklendi. Referans 0 → 1 oldu. Silme tamamlanınca içerik çöpteydi. Dosya sistemi bakımından sonra DB referansı 1, canlı dosya ve çöp kopyası yoktu. | Gerçek PostgreSQL satır kilidi altında yeniden kullanımın iki varyantında da 0 blob silindi. Silme işleminin aynı içerik kilidini beklediği ek test geçti. |

**Sınır.** Moodle'da [CLI deneyinde](legacy.php) geçici filedir ve trashdir ile geri alınan işlem kullanıldı. Test alt sınıfı, değişmeyen remove_file kararından hemen sonra gerçek yüklemeyi çağırarak işlem sırasını belirler. Bu koşul doğal yarış sıklığını ölçmez. Dosya sistemi cron doğrudan çağrıldı, zamanlayıcı gecikmesi beklenmedi. Yalnız tek kullanımlık Moodle kopyasında `docker exec -i -e K2_LAB=isolated ceren-f10-old php < legacy.php` ile çalıştırılır.

Yeni tarafta FileMaintenanceTests kontrollü saat ve test deposu, gerçek PostgreSQL ve ayrı bağlantılar kullanır. TRX içinden yalnız ad, süre ve sonuç çıkarıldı. Dört test geçti, hata ve atlama yok. Filtre:

```sh
dotnet test tests/Moodle.IntegrationTests --filter 'FullyQualifiedName~FileMaintenanceTests.FILE_BR_04_BUG_03|FullyQualifiedName~FileMaintenanceTests.FILE_BUG_04_temizlik|FullyQualifiedName~FileDeleteBlobLockTests'
```

[İzlenebilirlik](../../../../../docs/izlenebilirlik.md) içindeki 16 D maddesinden FILE-BUG-01 ve 02 için WBS-5 karşılaştırması 2/2. FILE-BUG-03 ve 04 için burada iki ek servis düzeyi doğrulama var. Yeni testler aynı uçtan uca protokolde olmadığı için 2/2 paydasına eklenmedi. Bakım uygulaması Fatma Zehra, silme kilidi İrem (#74), taslak yükleme ve FILE karşılaştırma kanıtı Aslı Ceren kapsamındadır.

CRS geliştirmesi Sinem, WBS-5 §3 karşılaştırmaları Seray kapsamındadır. Kalan 12 madde CRS-FR-05, 06, 08, 09, 10, 11 ile CRS-NFR-02, 03, 04, 06, 07, 08. T-CRS-04/05/07 hatanın kendisini göstermiyor. Eski hatayı tetikleyen ve yeni düzeltmeyi doğrulayan senaryolar tamamlanmadan genel K2 kabulü açık.
