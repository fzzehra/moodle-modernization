# C4 diyagramları: eski Moodle ve yeni sistem (Seray)

**Dayanak:** yeni sistem main `b54788c` (26.12.2026; NTF bildirim modülü dahil, PR #226, #235), Moodle 5.3.1 `cfe123f2`. Diyagramlar kaynak kod okunarak çizildi; yalnız proje kapsamındaki modüller gösterilir.

**Renkler:** koyu mavi kişi, mavi sistem ve konteyner, açık mavi bileşen, gri dış sistem, yeşil Moodle'da karşılığı olmayan parça. Kesikli ok, isteğe yanıt olarak değil sonradan (eşzamansız) iletilen olay ve sinyaldir.

## 1. Bağlam: sistemi kim kullanıyor, neye bağlı?

### Eski
```mermaid
flowchart TB
  ogr(["<b>Öğrenci</b><br/>[Kişi]"]):::kisi
  ogt(["<b>Öğretmen</b><br/>[Kişi]"]):::kisi
  yon(["<b>Yönetici</b><br/>[Kişi]"]):::kisi
  m["<b>Moodle 5.3.1</b><br/>[Yazılım sistemi: PHP]<br/>Ders, kayıt, ödev, not, dosya ve bildirim"]:::sistem
  smtp["<b>E-posta sunucusu</b><br/>[Dış sistem]"]:::dis
  av["<b>Virüs tarayıcı</b><br/>[Dış sistem, isteğe bağlı]"]:::dis
  ogr -->|"Ödev teslim eder, notunu görür<br/>[HTTP]"| m
  ogt -->|"Ders ve ödev yönetir, not verir<br/>[HTTP]"| m
  yon -->|"Kullanıcı, rol ve ayar yönetir<br/>[HTTP]"| m
  m -->|"Bildirim e-postası<br/>[SMTP]"| smtp
  m -->|"Yüklenen dosyayı taratır"| av
  classDef kisi fill:#08427b,stroke:#052e56,color:#fff
  classDef sistem fill:#1168bd,stroke:#0b4884,color:#fff
  classDef kont fill:#438dd5,stroke:#2e6295,color:#fff
  classDef bil fill:#85bbf0,stroke:#5d82a8,color:#000
  classDef dis fill:#8a8a8a,stroke:#6b6b6b,color:#fff
  classDef yeni fill:#2e7d32,stroke:#1b5e20,color:#fff
```

### Yeni
```mermaid
flowchart TB
  ogr(["<b>Öğrenci</b><br/>[Kişi]"]):::kisi
  ogt(["<b>Öğretmen</b><br/>[Kişi]"]):::kisi
  dan(["<b>Danışman</b><br/>[Kişi, yeni]"]):::yeni
  yon(["<b>Yönetici</b><br/>[Kişi]"]):::kisi
  n["<b>Yeni sistem</b><br/>[Yazılım sistemi: C# / .NET 10]<br/>Ders, kayıt, ödev, not, dosya,<br/>danışmanlık, ders planı<br/>ve anlık bildirim"]:::sistem
  av["<b>ClamAV</b><br/>[Dış sistem: virüs tarayıcı]"]:::dis
  old["<b>Moodle 5.3.1</b><br/>[Dış sistem: eski sistem]<br/>Yalnız geçiş döneminde"]:::dis
  ogr -->|"Ödev teslim eder, notunu görür,<br/>ders kaydı ister [HTTP]"| n
  ogt -->|"Ders ve ödev yönetir, not verir<br/>[HTTP]"| n
  dan -->|"Kayıt taleplerini onaylar<br/>veya reddeder [HTTP]"| n
  yon -->|"Ders, kayıt ve dosya ayarı yönetir<br/>[HTTP]"| n
  n -->|"Yüklenen dosyayı taratır<br/>[TCP 3310]"| av
  old -->|"Veri tek yönlü aktarılır<br/>[aktarım aracı]"| n
  classDef kisi fill:#08427b,stroke:#052e56,color:#fff
  classDef sistem fill:#1168bd,stroke:#0b4884,color:#fff
  classDef kont fill:#438dd5,stroke:#2e6295,color:#fff
  classDef bil fill:#85bbf0,stroke:#5d82a8,color:#000
  classDef dis fill:#8a8a8a,stroke:#6b6b6b,color:#fff
  classDef yeni fill:#2e7d32,stroke:#1b5e20,color:#fff
```

**Ne değişti:** Danışman yeni bir roldür. Yeni sistem e-posta göndermez. Geçiş döneminde Moodle verisi tek yönlü aktarılır.

## 2. Konteyner: hangi parçalar çalışıyor?

### Eski
```mermaid
flowchart LR
  k(["<b>Kullanıcılar</b><br/>[Öğrenci, öğretmen, yönetici]"]):::kisi
  subgraph S["Moodle 5.3.1 [Yazılım sistemi]"]
    web["<b>Web uygulaması</b><br/>[Konteyner: PHP 8.3 + Apache]<br/>Sayfa, iş kuralı ve SQL aynı kodda;<br/>eklentiler aynı süreçte çalışır"]:::kont
    js["<b>Tarayıcı kodu</b><br/>[Konteyner: JavaScript, AMD modülleri]<br/>Sayfa içi etkileşim, bildirim penceresi"]:::kont
    cron["<b>Cron</b><br/>[Konteyner: PHP CLI, admin/cli/cron.php]<br/>Zamanlanmış ve anlık görevler"]:::kont
    db[("<b>Veritabanı</b><br/>[Konteyner: PostgreSQL 17]<br/>Bütün modüller tek şemada")]:::kont
    fs[("<b>moodledata</b><br/>[Konteyner: dosya sistemi]<br/>filedir, SHA-1 içerik adresli")]:::kont
  end
  smtp["<b>E-posta sunucusu</b><br/>[Dış sistem]"]:::dis
  av["<b>Virüs tarayıcı</b><br/>[Dış sistem, isteğe bağlı]"]:::dis
  k -->|"HTTP"| web
  k --> js
  js -->|"AJAX [HTTP + JSON]"| web
  web -->|"moodle_database [SQL]"| db
  web -->|"File API"| fs
  cron -->|"moodle_database [SQL]"| db
  cron -->|"File API"| fs
  web -->|"SMTP"| smtp
  cron -->|"SMTP"| smtp
  web -->|"antivirus/manager"| av
  classDef kisi fill:#08427b,stroke:#052e56,color:#fff
  classDef sistem fill:#1168bd,stroke:#0b4884,color:#fff
  classDef kont fill:#438dd5,stroke:#2e6295,color:#fff
  classDef bil fill:#85bbf0,stroke:#5d82a8,color:#000
  classDef dis fill:#8a8a8a,stroke:#6b6b6b,color:#fff
  classDef yeni fill:#2e7d32,stroke:#1b5e20,color:#fff
```

### Yeni
```mermaid
flowchart LR
  k(["<b>Kullanıcılar</b><br/>[Öğrenci, öğretmen, danışman, yönetici]"]):::kisi
  subgraph S["Yeni sistem [Yazılım sistemi]"]
    js["<b>Tarayıcı kodu</b><br/>[Konteyner: JavaScript modülleri]<br/>API çağrılarını oturum çereziyle yapar;<br/>bildirim zilini günceller"]:::kont
    app["<b>moodle-modern</b><br/>[Konteyner: ASP.NET Core / .NET 10, tek süreç]<br/>Blazor arayüzü, REST API, iş kuralları,<br/>SignalR bildirim hub'ı,<br/>5 arka plan görevi"]:::kont
    db[("<b>modern-db</b><br/>[Konteyner: PostgreSQL 17]<br/>Tek veritabanı, modül başına DbContext")]:::kont
    fs[("<b>modern-files</b><br/>[Konteyner: Docker birimi]<br/>SHA-256 içerik adresli")]:::kont
    mig["<b>Aktarım aracı</b><br/>[Konteyner: .NET konsol, Moodle.Migration]<br/>Bir kez çalışır, tekrar çalıştırılabilir"]:::kont
  end
  av["<b>ClamAV</b><br/>[Dış sistem]"]:::dis
  old[("<b>Moodle veritabanı ve filedir</b><br/>[Dış sistem]")]:::dis
  k --> js
  k -->|"HTTP + Blazor devresi"| app
  js -->|"/api/v1 [HTTP + JSON]"| app
  app -.->|"'yeni bildirim var' sinyali<br/>[SignalR /hubs/notifications]"| js
  app -->|"EF Core [SQL]"| db
  app -->|"IFileStore"| fs
  app -->|"IVirusScanner [TCP 3310]"| av
  mig -->|"okur"| old
  mig -->|"yazar"| db
  mig -->|"yazar"| fs
  mig -->|"tarar"| av
  classDef kisi fill:#08427b,stroke:#052e56,color:#fff
  classDef sistem fill:#1168bd,stroke:#0b4884,color:#fff
  classDef kont fill:#438dd5,stroke:#2e6295,color:#fff
  classDef bil fill:#85bbf0,stroke:#5d82a8,color:#000
  classDef dis fill:#8a8a8a,stroke:#6b6b6b,color:#fff
  classDef yeni fill:#2e7d32,stroke:#1b5e20,color:#fff
```

**Ne değişti:** Moodle'da zamanlanmış işler ayrı bir cron süreciyle yürür; yeni sistemde uygulamanın içindeki arka plan görevleriyle (ders silme, ders olayları, dosya temizliği, ortak olaylar, bildirim temizliği). Moodle okunmamış bildirim sayısını sayfa yüklenince okur; yeni sistem ayrıca SignalR ile anlık sinyal gönderir ve zil kendini yeniler.

Çizilmeyenler: geçiş dönemindeki Caddy ters vekili ([docker/proxy](../../docker/proxy/README.md)) ve oturum anahtarlarını tutan `modern-dp-keys` birimi. NTF ayrı bir konteyner değildir, `moodle-modern` sürecinin içinde çalışır; bileşen diyagramında gösterilir.

## 3. Bileşen: modüller birbirine nasıl bağlı?

### Eski
```mermaid
flowchart TB
  subgraph W["Web uygulaması + cron [Konteynerler: PHP 8.3]"]
    auth["<b>Kimlik ve yetki</b><br/>login/, auth/, lib/accesslib.php"]:::bil
    crs["<b>Ders</b><br/>course/"]:::bil
    enr["<b>Kayıt</b><br/>enrol/, lib/enrollib.php"]:::bil
    asg["<b>Ödev</b><br/>mod/assign"]:::bil
    grd["<b>Not defteri</b><br/>lib/gradelib.php, lib/grade/, grade/report/"]:::bil
    fil["<b>Dosya</b><br/>lib/filestorage/, lib/filelib.php, repository/"]:::bil
    msg["<b>Bildirim</b><br/>message_send(), message/output/popup"]:::bil
    evt["<b>Olay yöneticisi</b><br/>core/event/manager"]:::bil
    dml["<b>Veri erişimi</b><br/>global DB nesnesi (lib/dml)"]:::bil
  end
  db[("<b>Veritabanı</b><br/>[PostgreSQL 17]")]:::kont
  fs[("<b>moodledata</b>")]:::kont
  asg -->|"has_capability()"| auth
  fil -->|"has_capability()"| auth
  enr -->|"role_assign()"| auth
  crs -->|"grade_item sınıfı"| grd
  asg -->|"grade_update()"| grd
  asg -->|"get_file_storage()"| fil
  fil -->|"assign_pluginfile()"| asg
  asg -->|"message_send()"| msg
  enr -->|"trigger()"| evt
  grd -->|"trigger()"| evt
  auth & crs & enr & asg & grd & fil & msg --> dml
  dml --> db
  fil --> fs
  classDef kisi fill:#08427b,stroke:#052e56,color:#fff
  classDef sistem fill:#1168bd,stroke:#0b4884,color:#fff
  classDef kont fill:#438dd5,stroke:#2e6295,color:#fff
  classDef bil fill:#85bbf0,stroke:#5d82a8,color:#000
  classDef dis fill:#8a8a8a,stroke:#6b6b6b,color:#fff
  classDef yeni fill:#2e7d32,stroke:#1b5e20,color:#fff
```

### Yeni
```mermaid
flowchart TB
  subgraph A["moodle-modern [Konteyner: ASP.NET Core / .NET 10]"]
    web["<b>Moodle.Web</b><br/>Blazor sayfaları; diğer katmanlara başvurusu yok"]:::bil
    api["<b>Moodle.Api</b><br/>Minimal API /api/v1, hata gövdesi, CSRF"]:::bil
    plan["<b>PLAN</b><br/>Ders önerisi"]:::yeni
    adv["<b>ADV</b><br/>Ön şart, kontenjan, danışman onayı"]:::yeni
    asg["<b>ASG</b><br/>Ödev ve teslim"]:::bil
    grd["<b>GRD</b><br/>Not defteri"]:::bil
    crs["<b>CRS</b><br/>Ders ve kayıt, course.deleted dağıtıcısı"]:::bil
    fil["<b>FILE</b><br/>Dosya, kota, çöp kutusu, temizlik görevi"]:::bil
    auth["<b>AUTH</b><br/>Identity, IAccessPolicy, ICurrentUser"]:::bil
    evt["<b>Ortak olay altyapısı</b><br/>domain_events + arka plan görevi"]:::bil
    ntf["<b>NTF</b><br/>ntf_notifications, API, SignalR,<br/>7/30 gün temizlik"]:::bil
  end
  db[("<b>modern-db</b><br/>[PostgreSQL 17]")]:::kont
  fs[("<b>modern-files</b>")]:::kont
  av["<b>ClamAV</b>"]:::dis
  web -->|"HTTP + JSON"| api
  api --> plan & adv & asg & grd & crs & fil & auth & ntf
  plan -->|"IPrerequisiteQuery, ICapacityQuery"| adv
  plan -->|"ICourseCatalogQuery"| crs
  adv -->|"ICourseEnrolmentCommand"| crs
  asg -->|"IGradeItemProvisioner"| grd
  grd -->|"IAssignmentQuery"| asg
  asg -->|"ICourseDirectory, IEnrolmentQuery"| crs
  grd -->|"ICourseDirectory, IEnrolmentQuery"| crs
  asg -->|"IFileStore, IVirusScanner"| fil
  fil -->|"ICourseDirectory, IEnrolmentQuery"| crs
  auth -->|"IEnrolmentQuery"| crs
  asg & grd & adv -.->|"olay yayınlar"| evt
  evt -.->|"IDomainEventHandler"| ntf
  ntf -->|"ICourseDirectory, ICourseTeacherQuery"| crs
  ntf -->|"IAssignmentQuery"| asg
  ntf -->|"IAdvisorAssignmentQuery"| adv
  ntf -.->|"sinyal [SignalR]"| web
  A -->|"EF Core"| db
  fil --> fs
  fil --> av
  classDef kisi fill:#08427b,stroke:#052e56,color:#fff
  classDef sistem fill:#1168bd,stroke:#0b4884,color:#fff
  classDef kont fill:#438dd5,stroke:#2e6295,color:#fff
  classDef bil fill:#85bbf0,stroke:#5d82a8,color:#000
  classDef dis fill:#8a8a8a,stroke:#6b6b6b,color:#fff
  classDef yeni fill:#2e7d32,stroke:#1b5e20,color:#fff
```

**Ne değişti:** Moodle'da modüller birbirinin fonksiyonlarını doğrudan çağırır ve hepsi aynı genel veritabanı nesnesini kullanır. Yeni sistemde bağlantılar çoğunlukla `Moodle.Application` içindeki arayüzlerle kurulur.

Okurken bilinmesi gerekenler:

- Beş ortak olay vardır: ASG ödev oluşturma ve teslimi, GRD notu, ADV kayıt talebini ve kararını yayınlar (PR #238, #234, #228). NTF alıcıyı, metni ve bağlantıyı kendisi belirler; modüller NTF'yi doğrudan çağırmaz.
- `ntf → Moodle.Web` oku tarayıcıdaki zili (`notifications.js`) gösterir; sinyal içerik taşımaz, zil içeriği API'den okur.
- Bütün modüller AUTH'u (`ICurrentUser`, `IAccessPolicy`) kullanır; kalabalık olmasın diye çizilmedi.
- CRS, `course.deleted` olayını `ICrsEventExtension` ile ASG, GRD, FILE, ADV ve NTF'ye dağıtır. Ders silme ve kontenjan için de ADV'nin `ICourseDeletionGuard` ve `IStudentCapacityGate` arayüzlerini çağırır.
- **Arayüz kuralının istisnaları:** Bazı sınıflar başka modülün `DbContext`'ini doğrudan kullanır: ADV → CRS ve AUTH (ör. `AdvEnrolmentRequestService`, `AdvCompletionManagementService`), ASG → FILE (`AssignmentStore`, `AsgCourseDeletedExtension`), GRD → AUTH (`GrdUserNameQuery`) ve GRD → ASG (`GrdCourseDeletedExtension`). Bu kullanımlar `ArchitectureTests` içinde adlandırılmış istisna listesindedir; tam liste ve denetimin sınırı için [final-rapor §7.1](../final-rapor.md#71-sınırlılıklar).
