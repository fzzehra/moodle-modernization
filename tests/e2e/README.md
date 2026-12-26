# Gerçek Playwright kabulü

Önce izole asg-v2 Compose ortamını güncel uygulamayla kurun. PostgreSQL 17 ve gerçek
ClamAV sağlıklı olmalıdır. Canlı/ortak veritabanında fixture veya maintenance çalıştırmayın.

## Gerçek kimlik fixture'ı
tests/Moodle.E2eFixtures yalnız test yürütücüsüdür; uygulama endpoint'i değildir.
E2E_AUTH_CONNECTION ile izole veritabanı bağlantısını verin; bağlantıyı konsola yazmayın.
Rastgele kullanıcı adı, pozitif kullanıcı kimliği ve parola ile gerçek Identity üzerinden
SiteAdmin, öğretmen ve iki öğrenci (learner, learner2) kullanıcısı oluşturulur. Öğretmen/öğrenci rollerini
testler gerçek CRS kayıt API'siyle ilgili derse atar. Üretim seed/şifresi değişmez.

    dotnet build tests/Moodle.E2eFixtures -c Release -o coverage/e2e-fixture-bin
    dotnet coverage/e2e-fixture-bin/Moodle.E2eFixtures.dll coverage/e2e-admin.json
    E2E_ADMIN_FIXTURE=/absolute/path/coverage/e2e-admin.json npx playwright test

Konteynerde asg-v2_default ağı, E2E_BASE_URL=http://modern:8080 ve fixture dosyası için
salt okunur mount kullanılır. Kaynak ağacı salt okunur tutulabilir; çıktılar coverage altındadır.

## Temizleme (başarıda da hatada da)
Shell finally/trap içinde AYNI yürütücüyü AYNI fixture dosyasıyla yeniden çağırın.
Dosya varsa fixture'daki dört kullanıcı Identity ile silinir; ardından dosya kaldırılır. learner2
alanları olmayan eski fixture dosyaları da okunur ve yalnız içindeki üç kullanıcı silinir.
Dosyayı bu çağrıdan önce silmeyin. Yeni bir kullanıcı/parola oluşturmak için önce
önceki koşunun temizliği tamamlanmalıdır. Parola ve bağlantı dosyaları Git'e eklenmez.

## Dokuz gerçek senaryo
Mevcut AUTH, dosya/ClamAV, sahiplik, ortak FILE yöneticisi ve negatif yönetici testleri korunur.
Eski bölüm yokluğu testi, gerçek yanlış ders-bölüm ilişkisi ve yetkisiz oluşturma testi oldu.
A/B testleri gerçek kategori, ders, kullanıcı kayıtları ve bölüm oluşturur; ASG oluşturma,
öğrenci liste/gönderme, öğretmen okuma ve GRD puan aktarımını doğrular.
Ders ve kategori API ile silinir; ASG silme olayı tamamlanana kadar poll yapılır.
Kullanıcılar shell cleanup adımında silinir. E2E_SECTION_ID ve skip gerekmez.
Pozitif SiteAdmin testi mevcut ayar değerlerini kaydeder ve gerçek maintenance çalıştırır.

Tekrarlanabilir Docker çalıştırıcısı: izole bağlantıyı E2E_AUTH_CONNECTION ortam değişkeninde
verip depo kökünde sh tests/e2e/run-isolated.sh çağırın. Betik kaynakları salt okunur bağlar,
derlemeyi geçici konteyner dizininde yapar, gerçek Identity fixture'ını oluşturur ve EXIT
trap ile siler. Docker ağı E2E_DOCKER_NETWORK ile değiştirilebilir; varsayılan asg-v2_default.
Uygulama Compose'da önceden güncel sürümle çalışmalıdır. JavaScript bağımlılıkları
tests/e2e altında kurulu olmalıdır. Bağlantı dizesini komut geçmişine yazmayın.

## ADV 1 nihai kabul senaryoları
specs/adv-acceptance.spec.mjs T-ADV-01, T-ADV-02, T-ADV-03, T-ADV-06 ve gizli ön koşul maskelemesini
aynı izole fixture ile koşar. T-ADV-06 kontenjanı fixture'ın ikinci öğrencisiyle (learner2Id)
doldurur; öğretmen hesabı Student olarak kullanılmaz. Her test kendi kategori ve
derslerini oluşturur. Temizlik U-8 sözleşmesine göre önce ön koşul kurallarını, sonra dersleri ters sırayla siler
(başka dersin ön koşulu olan ders 409 course_required_as_prerequisite verir). Kayıt talepleri tarihsel kayıttır,
silinmez; T-ADV-03 ders silindikten sonra otomatik onaylı talebin durumunun ve kararının değişmediğini doğrular. Danışman onayı kapalıdır; ADV-FR-07 ve ADV 2 kapsam dışıdır.
canSubmit=false durumunda tarayıcıda etkin talep düğmesi olmadığı, 422/409 ise API düzeyinde doğrulanır.
Maskeleme testi gizli dersin kimliğini ve adını tarayıcıdaki uygunluk/talep ağ yanıtlarında ve sayfada arar.
Ön koşul yönetimi ve öğrenci kayıt arayüzleri main'e alınmadan nihai kabul koşusu yapılmaz.

    E2E_ADMIN_FIXTURE=/absolute/path/coverage/e2e-admin.json npx playwright test specs/adv-acceptance.spec.mjs

## Görsel regresyon
`specs/visual.spec.mjs` on sayfayı açık ve koyu temada, 1440x900 boyutunda `toHaveScreenshot` ile karşılaştırır:
giriş, ana sayfa, dersler, ders ayrıntısı, ödev listesi, Notlarım, not defteri, not ekranı, 404 ve açık bildirim zili.
Referanslar `specs/visual.spec.mjs-snapshots/` altındadır ve yalnız `mcr.microsoft.com/playwright:v1.56.1-noble`
konteynerinde geçerlidir; Linux dışında testler atlanır. Test kendi `Visual regression` kategorisini ve dersini kurar,
bitince siler. Rastgele kullanıcı adları, tarih ve kimlik numaraları sayfada sabit metinle değiştirilir, bildirim zilinin
yanıtları sabittir. Ana sayfadaki "Suggested next courses" bölümü sitedeki diğer derslere bağlı olduğu için kapsam dışıdır.
Süs efektleri ve animasyonlar kapalıdır. Eksik referans testi düşürür; fark olunca beklenen, gerçek ve fark görüntüleri
`coverage/playwright/report` raporundadır (CI: `playwright-report` artifact'ı).

Tasarım **bilerek** değiştiğinde, izole ortam güncel kodla açıkken (`up -d --build`) referansları yenileyin, görüntüleri
gözle inceleyin ve değişikliğe ekleyin:

    E2E_AUTH_CONNECTION=... sh tests/e2e/update-visual.sh
