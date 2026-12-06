# ASG arayüz uyumu

Altı mevcut ASG ekranı ortak app.css renkleri, CRS panel/form/tablo düzeni ve mobil davranışla uyumlu hâle getirildi. API uçları, yetkilendirme, iş kuralları ve altı Razor sayfasının @code blokları main ile aynı. Yeni düzenleme ekranı veya işlev eklenmedi. Ödev oluşturma, detay, öğrenci teslimi, öğretmen liste/detay ekranları kapsamdadır.

## Değişiklikler

- Adlandırılmış sayfa bölgeleri; mevcut loading/error/status mesajları; form etiketleri korunarak okunabilir genişlik ve input/textarea düzeni.
- Teslim tablosuna caption, sütun scope ve klavyeyle odaklanabilir yatay kaydırma bölgesi; öğrenci kimliğiyle açıklanan Aç bağlantıları.
- Uzun teslim metni/dosya adları için satır kırma; mobilde form ve filtre düzeni. Gerçek 375px testinin bulduğu menü taşması yalnız ASG sayfalarını seçen :has(.asg-page) kuralıyla düzeltildi; diğer modüllerin görünümü değiştirilmedi.
- Kaydet/gönder ayrımı, kilit/tarih yetkileri, 409 metin/draft koruması ve gerçek ClamAV yükleme akışı korundu.

## Gerçek doğrulama ve kanıtlar

Başlangıç main6c52f23, son test tabanı d8190fc. Gece gelen İrem AUTH yetenek adları/PLAN Development-Test fake kapısı ve WBS5 düzeltmeleri incelendi; main fast-forward edildi, imaj yeniden derlendi. Üretimde gerçek ADV olmadan PLAN için getirilen kapı korunur. Test ortamı Development'tır; production tuning veya üretim PLAN kabulü iddiası yoktur.

[validation.json](validation.json) gerçek koşuların sayısını ve kapsamını; [screenshots.json](screenshots.json)32 görüntünün SHA256 değerlerini içerir. Önce imajı6c52f23, sonra imajı güncel main+bu arayüz kaynaklarıdır. Aradaki ekip main değişiklikleri ASG/UI kaynaklarını değiştirmedi.

| Ekran | Önce | Sonra |
| --- | --- | --- |
| Mobil ders ödevleri | [375px](evidence/before-list-375.png) | [375px](evidence/after-list-375.png) |
| Mobil öğrenci teslimi | [375px](evidence/before-submit-375.png) | [375px](evidence/after-submit-375.png) |
| Masaüstü oluşturma | [1280px](evidence/before-create-1280.png) | [1280px](evidence/after-create-1280.png) |
| Öğretmen teslim listesi | [375px](evidence/before-submissions-375.png) | [375px](evidence/after-submissions-375.png) |

Tüm16 önce ve16 sonra görüntü sentetik öğretmen/öğrenci hesaplarıyla gerçek Chromium'da alındı; örnek görüntüler görsel olarak incelendi. İlk sonra koşusunda mobil taşma nedeniyle8 başarısızlık oldu; düzeltme sonrası16/16 geçti. Son güncel imajda mevcut9 gerçek ASG/FILE E2E ile yeni16 düzen/klavye/etiket/taşma kontrolü birlikte25/25 geçti. Bunlar K11/SUS veya K12 erişilebilirlik ölçümü değildir; o ölçümler İrem'e aittir.

.NET ilk koşusunda Docker Desktop Ryuk geri bağlantısı erişilemedi; TESTCONTAINERS_HOST_OVERRIDE=host.docker.internal ile altyapı koşulu düzeltildi. Ardından62/63 entegrasyon geçti; kalan test literal <h1> arıyordu. Test, başlık niteliğine izin veren h1 regex'ine güncellendi; yetki ve XSS kodlama iddiaları korundu ve etkilenen test geçti. Son main nedeniyle ilgili .NET testleri tekrar çalıştırılıp sonuçları validation.json'a yazıldı. Mevcut xUnit2031 uyarısı bu değişiklikten bağımsızdır.

Ham Playwright trace, oturum içerebilen HTML raporları, rastgele test parolaları ve tam runtime logları coverage/night-asg-private altında yerel/ignored tutulur; PR'a alınmaz. DB/dosya kopyası orijinal kapalı WBS6 kaynağından bağımsız oluşturuldu. Kalıcı kaynak DB veya gerçek kullanıcı verisi değiştirilmedi.

## Yeniden üretim

Önce gerçek ClamAV hazır olmalı ve yalnız izole, sentetik DB kopyası kullanılmalıdır. Mevcut tests/e2e/run-isolated.sh yardımcısı gerçek geçici Identity katılımcılarını hazırlar; E2E_BASE_URL ve E2E_AUTH_CONNECTION izole kopyayı göstermelidir. Yeni ekran paketi ayrıca açık bir ignored ASG_LAYOUT_FIXTURE dosyası ister; verilmezse mevcut genel E2E komutunda bu16 opt-in kontrol atlanır. Bu oturumda bu değişken verilerek hepsi gerçekten çalıştırıldı.

```bash
# tests/e2e içinde; gerçek servisler ve fixture bootstrap hazırken
E2E_BASE_URL=http://isolated-app:8080 \
ASG_LAYOUT_FIXTURE=/private/layout-fixture.json \
ASG_LAYOUT_PHASE=after ASG_LAYOUT_EVIDENCE=/evidence \
npx playwright test --reporter=line
```

Önce görüntüleri için aynı sentetik fixture üzerinde baseline imajı ve ASG_LAYOUT_PHASE=before kullanılır. E2E_ADMIN_FIXTURE mevcut9 işlevsel test için özel dosyada sağlanır; içeriği loglanmaz veya commit edilmez. .NET ilgili altkümesi AssignmentServiceTests, AsgConfigurationTests, FileBlazorTests, PlanAdvFakesConfigurationTests; entegrasyon AssignmentApiTests/Revision, AsgEnvironment/CrsMerge/Real ve FileBlazorHostingTests. Kaynak değiştiğinde etkilenen testler yeniden değerlendirilir.

## YZ kaydı

**Model ve sürüm:** Codex oturumu; kesin alt sürüm görünür değil.
**Kullanılan adımlar:** kod okuma, markup/CSS düzenleme, gerçek tarayıcı/test hazırlığı, hata düzeltme ve dokümantasyon.
**Verilen bağlam:** kullanıcının gece oturumu kapsamı; mevcut app.css/ASG ekranları; ASG/FILE testleri ve ekip main farkları.
**Yapılan iş:** mevcut ekran uyumu, mobil/klavye doğrulaması,32 görüntü, izlenebilirlik ve kanıt.
**Yapılan düzeltmeler:** gerçek mobil taşma ASG kapsamlı CSS ile giderildi; eski literal başlık beklentisi semantik olarak güncellendi; Docker Desktop test bağlantısı düzeltildi.
**Harcanan süre:** İnsan: ölçülmedi; YZ aktif çalışma: ölçülmedi.
**İnsan incelemesi:** henüz yapılmadı.
**Kanıt:** bu paket ve gerçek test sonuçları. WBS4 #105 ve Seray'ın aktarım işi değiştirilmedi; K11/K12 sonucu üretilmedi.


## Son main ve ek ekran durum doğrulaması

Main011f1f6 ile ekip GRD başlığı, ADV/CRS servisleri ve Seray'ın migration iskeleti korundu; migration aracı çalıştırılmadı. İlk76/63/25/2 test ve32 görüntü kanıtı korunur. [Son .NET sonucu](validation-latest.json) güncel kaynakta ilgili ASG/GRD altkümesini ve iki yeni anlamlı render testini içerir: boş/hatalı/dolu ders listesi ve rol eylemleri; dosyalı/metinli teslimin sahibi/öğretmen görünümü ve onay sonrası salt okunur ekran. Yeni API veya iş kuralı eklenmedi.

İlk ortak Sonar akışında coverage importu olmadığından0% kapı hatası görüldü. Sinem #112 ile gerçek OpenCover üretimi/importu eklendi; rapor73,2% gösterdi. Eşik düşürülmedi veya üretim kodu dışlanmadı; eksik ekran durumları için gerçek entegrasyon testleri eklendi. Son GitHub kalite kapısı sonucu PR'da izlenir. Yeni entegrasyonun V2 scanner'ı kontrollü test double'dır; gerçek ClamAV kanıtı Chromium uçtan uca koşusundan ayrıdır. YZ/insan aktif eforu ölçülmedi.


Son main doğrulamasında124 birim ve65 entegrasyon testi geçti. Gerçek Chromium tekrarında22/25 geçti; üç dosya senaryosu503 aldı. Unix PONG tek başına yeterli değildi: ClamAV imza yenilemesinde1GiB sınırında öldü (gerçek cgroup oom_kill=1); TCP PING/INSTREAM bağlantısı reddedildi. Yalnız yerel izole scanner2GiB yapıldı; TCP PONG, stream:OK, temiz dosya/EICAR ve üç gerçek dosya senaryosu3/3 doğrulandı. Son kaynakta25 benzersiz tarayıcı vakası böylece doğrulandı; ilk hatalar özel log/JSONlarda korunur. Scanner yük ölçümünden önce durdurulduğu için bu hazırlık düzeltmesi K10 kaynaklarına eklenmez. Üretim/ortak compose veya iş kuralı değiştirilmedi.

Sinem'in coverage import düzeltmesi ve ek ekran durumu testleri sonrası faea297 head'inin tüm GitHub kontrolleri, SonarCloud kalite kapısı dahil başarılıdır. Eşik/exclusion ile kapı aşılmadı. Sonuçlar validation-latest.json'dadır. Aktif efor ölçülmedi.
