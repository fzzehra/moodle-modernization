# WBS-5 GRD eski–yeni karşılaştırması

**03.12.2026 · Geçici çalışma kaydı.** Ortak WBS-5 şablonu erişilebilir Git geçmişinde ve uzak dal listesinde bulunmadı.

## Revizyon ve ortam

- **Moodle:** `cfe123f26fc7071981fe949cb16cd5a08a8234f1` (5.3.1). Docker kaynak bağında Git ile doğrulandı. Mevcut Moodle girişi `http://localhost:8000/login/index.php` HTTP 200 döndürdü.
- **Yeni sistem:** Kaynak ve otomatik test revizyonu `cf1a66ab1b8c05b572822f83cdadefbd37d93640`. Mevcut ve izole .NET HTTP koşuları, Docker imaj kimliği `sha256:689979cdae822ac42768e090c03caed37fc451cfecc9aa7c5dc884a2fd54bb4f` ile yapıldı. Bu yerel imajın kaynak commit'i ayrıca doğrulanmadı. Mevcut `http://localhost:8080/api/v1/health` ve izole `http://localhost:8185/api/v1/health` HTTP 200 döndürdü.
- **Mevcut kayıtlar:** İki uygulamada SENG101 ve ortak roller görüldü. Moodle'da Ödev 1 ve altı gönderilmiş teslim vardı. Mevcut .NET veritabanında SENG101 altında Vize, Final ve Proje vardı. Ödev 1 karşılaştırması bu kayıtlarda yürütülmedi.
- **İzolasyon:** `wbs5-grd-postgres` için ayrı geçici veri alanı kullanıldı. `grd_lab` sentetik seed ile hazırlandı. `grd_moodle` eski veritabanının bağımsız kopyasıdır. Geçici Moodle kaynak bağı salt okunur kullanıldı. Karşılaştırma yazmaları yalnızca bu iki veritabanına yapıldı. Mevcut veri birimleri silinmedi veya sıfırlanmadı.
- **Ortak başlangıç verisi:** SENG101, SENG101 Ödev 1, 0–100 not kalemi, `ogretmen1` düzenleyici öğretmen, `ogrenci1`–`ogrenci4` öğrenci. Ödev ve kullanıcılar adlarıyla eşleştirildi. T-GRD-01/04 için izole .NET verisinde `ogrenci5`, deneme 0 kullanıldı. Moodle tarihsel Behat sınır testi ayrı sayısal ödev kullanır.

## Sonuçlar

Aşağıdaki satırlarda eski ve yeni revizyonlar yukarıdaki ortam kaydına göre değerlendirilir. Moodle geçmiş koşuları yeni birer koşu olarak sayılmadı. .NET kaynak testleri ve Docker HTTP gözlemleri ayrı kanıt türleridir.

| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |
| **T-GRD-01**. Deneme 0 için 100. Kilitli 85, elle değiştirilmiş 72 ve normal 90 için 88 denemesi. | 100 doğru denemede kaydolur ve rapora aktarılır. Korunan değerler kalır, normal değer 88 olur. | **Tarihsel:** Form ve raporda 100, deneme 0 eşleşmesi, 85/72 koruması ve 90→88 aktarımı. [Deneme kaydı][attempt] · [Koruma kaydı][protection] | İzole Docker'da 100 aynı denemede kaydoldu ve öğrenci raporuna aktarıldı. Geçici veritabanında 85, 72, 88 ve 100 doğrulandı. Kaynak entegrasyon testleri korunan yazmada 409 doğruladı. [HTTP/fixture kaydı][live] · [Entegrasyon TRX][integration] | Nihai değer uyumlu. Yeni API, korunan yazmayı çatışma olarak reddeder. Canlı birleştirilmiş kontrolün ilk çalıştırıcısı sayıları ondalık metin olarak kıyasladığı için durdu. Kalıcı değerler ardından sayısal olarak doğrulandı. |
| **T-GRD-02**. Öğrenci 1, görünür 85, ardından gizli puan ve gizli kalem. | Kendi görünür puanı okunur. Gizli değer açıklanmaz. | **Tarihsel:** Kendi 85 puanı, gizli not ve kalem için 4/4 Behat senaryosu. [İzin günlüğü][permissions] · [Gizli notlar][hidden] | İzole HTTP kontrolünde 85 görünür. Gizli puan boş döndü. Gizli kalem listeden çıkarıldı. [HTTP/fixture kaydı][live] | Moodle'da satır görünümü rapor ayarına bağlı. Yeni sistem gizli kalemi çıkarıyor. |
| **T-GRD-03**. Öğretmen not defteri, Ödev 1 ve öğrenci kapsamı. | İzinli öğrenciler ve ders kalemi görünür. Öğretmen ve asistan öğrenci satırı olarak listelenmez. | **Tarihsel:** Ödev kalemi ve izinli öğrenci satırı görüldü. Tarihsel HTTP kontrolü öğretmen/asistan satırı yokluğunu ayrıca kanıtlamıyor. [İzin günlüğü][permissions] | Ödev 1 ve on öğrenci dönüyor. JSON ayrıca `ogretmen1` ve `asistan1` satırlarını döndürdü (12 satır, kimlikler 2, 4 ve 6–15). [Canlı kalan kontroller][remaining] · [Not defteri sorgusu][grd] · [CRS kayıt sorgusu][crs] | **Öğrenci kapsamı farkı.** Yeni sorgu aktif ders kayıtlarını rol filtresi olmadan alıyor. Öğrenciye özel kabul ölçütü sağlanmadı. Moodle rol filtresinin sonucu tarihsel kayıttan çıkarılamaz. |
| **T-GRD-04**. Korumasız ayrı notta sırayla 0, −1, 100, 101. | 0 ve 100 kaydedilir. Geçersiz puandan sonra son değer korunur. | **Tarihsel:** 1/1 senaryo, 33/33 adım. Formda 0.00 ve 100.00 korundu. [Puan sınırı günlüğü][grading] | İzole HTTP kontrolü: 0 ve 100 için 200, −1 ve 101 için 422. Ardından okunan değerler 0 ve 100. [Canlı kalan kontroller][remaining] | Sonuç uyumlu. Moodle form hatası gösterir, yeni API 422 döndürür. |
| **T-GRD-05**. Öğrenci 1 oturumuyla öğrenci 2'nin raporu. | Başka öğrenciye ait not verisi dönmez. | **Tarihsel:** Hata ayıklama kapalıyken 404 ve not tablosu yok. [İzin günlüğü][permissions] | İzole API'de `my-grades?learnerId=7` 400. Entegrasyon koşusu ret yanıtının not içermediğini de denetledi. [Canlı kalan kontroller][remaining] · [Entegrasyon TRX][integration] | Koruma sonucu uyumlu. HTTP kodu ürün sözleşmesine göre farklı. |
| **T-GRD-06**. Aynı kalemde normal 90, yalnız kilitli 85, yalnız elle değiştirilmiş 72 ve birleşik 55. Öğrenci defter erişimini dener. | Uygun simgeler ayrı ve birlikte anlaşılır. Renk dışında anlam ve erişilebilir metin bulunur. Öğrenciye not defteri verilmez. | Tarihsel paketler kilit ve elle değiştirmeyi ayrı ayrı doğruluyor. Dört durum Moodle kopyasında hazırlandı. Görsel ve erişilebilirlik kanıtı bekliyor. [Kilit][locking] · [Elle değiştirme][override] | **.NET manuel kabulü başarılı.** Chrome'da dört durum, renk dışı şekil ayrımı, birleşik hücrenin erişilebilirlik adı ve öğrenci erişim reddi doğrulandı. Otomatik API ve bileşen kanıtları da mevcut. [Canlı kalan kontroller][remaining] · [Bileşen TRX][unit] | **Eski–yeni kabulü bekliyor.** İzole Moodle giriş engeli nedeniyle görsel ve erişilebilirlik eşleşmesi henüz doğrulanmadı. |

**Yeni otomatik koşular:** `GrdBlazorTests | GrdValidationTests` 52/52, `GrdGradeEndpointTests | GrdReportEndpointTests` 69/69. İki koşuda da başarısız ve atlanan test yok. Entegrasyon koşusu kendi geçici PostgreSQL container'ını kullandı. [Bileşen TRX][unit] · [Entegrasyon TRX][integration]

## T-GRD-03 kök neden ve düzeltme kaydı

Düzeltme öncesinde `GrdService.GetGradebookAsync`, `IEnrolmentQuery.ListEnrolledUserIdsAsync` sonucunu doğrudan sayfalıyordu. `CrsService.ListEnrolledUserIdsAsync` ders, askı durumu ve tarih aralığına göre filtreler. Rol koşulu bulunmadığından `EditingTeacher` ve `Teacher` kayıtları da not defterine geliyordu. İstek sahibinin `grade.viewall` denetimi not defterine giriş yetkisini kontrol eder. [Not defteri sorgusu][grd] · [CRS kayıt sorgusu][crs] · [GRD API](../src/Moodle.Api/Grading/GrdEndpoints.cs)

`GrdApiFixture` gerçek `IEnrolmentQuery` kaydını bir test ikiziyle değiştiriyor. T-GRD-03 testi `SetEnrolledLearners(courseId, 5, 3, 4)` ile öğrenci kimliklerini baştan veriyor. Derse kayıtlı olmayan 99 numaralı kullanıcı dışlanıyor, ancak aynı derse etkin kayıtlı öğretmen ve asistan fikstüre eklenmiyor. Sayfalama testi de önceden belirlenmiş kimlik listesiyle çalışıyor. Blazor testi hazır API yanıtını gösterdiği için üretim CRS sorgusunu yürütmüyor. [GRD API fikstürü](../tests/Moodle.IntegrationTests/GrdApiFixture.cs) · [GRD rapor testleri](../tests/Moodle.IntegrationTests/GrdReportEndpointTests.cs)

`GetGradebookAsync` artık `IAssignmentLearnerQuery.ListRequiredLearnerIdsAsync` sorgusunu kullanıyor. `CrsService` bu sorguda tarih ve askı kurallarına ek olarak `Role == "Student"` koşulunu sayfalama öncesi uygular. Genel kayıt sorgusu ve öğretmenin not defteri erişim kuralı mevcut sözleşmesini korur. [Gerçek CRS regresyon testi](../tests/Moodle.IntegrationTests/GrdRealCrsGradebookTests.cs) aynı dersteki etkin öğrenci, öğretmen ve asistan kayıtlarına askıdaki ve gelecekte başlayacak öğrenci kayıtlarını ekler. Öğretmen oturumunda birer satırlık iki sayfa ve doğru imleçleri doğrular.

**İlk başarısızlık:** Yukarıdaki tarihsel canlı koşu 12 satırda öğretmen ve asistanı gösterdi. Yeni regresyon testi de düzeltme öncesi ikinci öğrenci sayfasından sonra beklenmedik bir imleç dönmesi nedeniyle başarısız oldu. [Düzeltme öncesi TRX](../TestResults/t-grd-03-before.trx)

**Düzeltme sonrası, 03.12.2026:** `cf1a66a` tabanı üzerindeki çalışma ağacıyla yeni regresyon testi geçti. İlgili entegrasyon koşusu 80/80, birim ve bileşen koşusu 79/79 başarılı oldu. İki koşuda da başarısız ve atlanan test yok. [Entegrasyon TRX](../TestResults/t-grd-03-after-integration.trx) · [Birim TRX](../TestResults/t-grd-03-after-unit.trx)

Aynı sentetik SENG101 verisinin ayrı veritabanı kopyasıyla çalışan güncellenmiş .NET uygulamasında öğretmen Ödev 1'i ve yalnızca 10 öğrenci satırını gördü. `limit=4` ile sayfalar `6–9`, `10–13` ve `14–15`, sonraki sayfa imleçleri sırasıyla `9`, `13` ve `null` döndü. Öğretmen (2) ve asistan (4) listelenmedi. Yeni sistemde T-GRD-03 öğrenci kapsamı ve sayfalama düzeltmesi doğrulandı. Moodle karşılığı bu turda yeniden çalıştırılmadı. [İzole .NET doğrulaması](../TestResults/t-grd-03-after-live.log)

## T-GRD-06 tarayıcı kontrolü

**.NET manuel kabulü başarılı (03.12.2026).** Sinem'in ekran görüntüleriyle doğruladığını bildirdiği kontrol, izole `localhost:8185` ortamındaki SENG101 Ödev 1 not defterinde yapıldı.

| Satır | Puan | Gözlenen durum |
| --- | --- | --- |
| Öğrenci #6 | 85 | Yalnız kilitli göstergesi |
| Öğrenci #7 | 72 | Yalnız elle değiştirilmiş göstergesi |
| Öğrenci #8 | 90 | Normal, koruma göstergesi yok |
| Öğrenci #9 | 55 | İki gösterge aynı hücrede |

Göstergeler renk dışında şekilleriyle de ayırt edildi. Chrome Accessibility panelinde Öğrenci #9 hücresinin erişilebilirlik adı hem “Kilitli” hem “Elle değiştirilmiş” açıklamasını içeriyordu. `ogrenci1` ile öğretmen not defterine erişim engellendi ve “Bu notları görüntüleme veya düzenleme yetkiniz yok.” mesajı gösterildi. Başka öğrencilerin notları görüntülenmedi. Ekran görüntüleri repo dosyası olarak eklenmedi.

**Erişim durumu:** İzole .NET uygulaması `localhost:8185` üzerinde sağlık denetimini geçti. Moodle test veritabanında dört durum doğrulandı, ancak `localhost:8186` giriş isteği kopyanın ilk çalıştırmasında yönlendirme döngüsüne girdi ve Apache ile tekrarda zaman aşımına uğradı. Moodle tarayıcı adımlarını, kopya girişi doğrulanınca uygulayın. Asıl `8000` ortamı bu dört durum için kullanılmamalı. Geçici PostgreSQL veri alanı container yaşam döngüsüne bağlıdır.

1. Ayrı tarayıcı profilleri veya ayrı gizli pencereler kullanın. Aynı localhost üzerindeki portlar çerezleri paylaşabildiği için bir sistemdeki oturum diğerini etkileyebilir.
2. Geçici Moodle adresi `http://localhost:8186`. `ogretmen1` ile **SENG101 → Notlar → Notlandırıcı raporu** ekranını açın. Geçici .NET adresi `http://localhost:8185/courses/1/gradebook`. Sentetik test hesaplarında parola kullanıcı adıyla aynıdır.
3. SENG101 Ödev 1 sütununda `ogrenci3 = 90` normal, `ogrenci1 = 85` yalnız kilitli, `ogrenci2 = 72` yalnız elle değiştirilmiş, `ogrenci4 = 55` birleşik durumunu kontrol edin. .NET satır kimlikleri sırasıyla 8, 6, 7 ve 9. Dört hücreyi aynı ekran görüntüsünde ve birleşik hücreyi erişilebilirlik ağacında kaydedin. Ayrımın renk dışında anlaşılabilir olup olmadığını ve iki durumun bir arada okunup okunmadığını not edin.
4. Ayrı öğrenci oturumunda `ogrenci1` ile öğretmen not defterini doğrudan açmayı deneyin. Korunan tablonun sunulmadığını kaydedin. Görsel farklılığı ve varsa erişim mesajını her sistem için ayrı yazın.

[attempt]: ../ortam/testler/asg-grd/evidence/final-check/grade-attempt.log
[protection]: ../ortam/testler/asg-grd/evidence/final-check/grade-protection.log
[permissions]: ../ortam/testler/asg-grd/evidence/final-check/production-permissions.log
[hidden]: ../ortam/testler/asg-grd/evidence/final-check/hidden_grades.log
[grading]: ../ortam/testler/asg-grd/evidence/final-check/grading.log
[locking]: ../ortam/testler/asg-grd/evidence/final-check/locking.log
[override]: ../ortam/testler/asg-grd/evidence/final-check/grade_override.log
[grd]: ../src/Moodle.Infrastructure/Grading/GrdService.cs
[crs]: ../src/Moodle.Infrastructure/Courses/CrsService.cs
[live]: ../TestResults/wbs5-grd-modern-fixture.log
[remaining]: ../TestResults/wbs5-grd-modern-remaining.log
[integration]: ../TestResults/wbs5-grd-integration.trx
[unit]: ../TestResults/wbs5-grd-unit.trx
