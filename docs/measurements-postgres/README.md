# PostgreSQL bağlantı deneyleri

26.12.2026, `2394487`, Docker Desktop 29.9.3, PostgreSQL 17, Testcontainers 4.17.0, Coverlet 10.1.1. Önceki [üç koşuda](../asg-file-coverage-f1f0caf.md) da kolektör açıktı. Bağlantı reddi (10) ile akışın beklenmedik sonlanması (20 ve 10) farklı istisnalardır.

## Yerel bulgular

- WSL, SDK 10.0.405, üç mantıksal işlemci, gerçek ClamAV. `python3 scripts/measure.py ASG --mode coverage --layer Infrastructure --suite Integration` ile 933 geçti, 9 başarısız, 0 atlandı. Dokuz SubmissionScopeTests vakasının ortak AsgFixture kurulumunda EventsTestDatabase.MigrateAsync sırasında aynı uçta NpgsqlException ve SocketException (Connection refused) görüldü. Dokuz bağımsız iş kuralı hatası çıkarılamaz.
- [92 kaynak örneğinde](observations.json) en az 2.198.072 KiB kullanılabilir bellek vardı ancak takas alanı bir noktada doldu. CPU ve bellek PSI some avg10 tepeleri %15,46 ve %7,82. Bu metrikler bekleme baskısıdır. PostgreSQL konteynerlerinde OOM olayı saptanmadı. Yaşam döngüsü kaydında 102 başlatma ve 102 kaldırma görüldü. PostgreSQL geçici başlatma sürecinin kapanışını PID 1 hazır mesajı izledi. Kayıtlar her sorunlu bağlantıyı bir konteynerin kapanışına bağlamıyor.
- Bağımsız deneyde 20 yeni PostgreSQL örneğinin her birinde Testcontainers StartAsync sonrasında aynı bağlantı dizesiyle havuz kapalı, açık, kapalı sırasıyla NpgsqlConnection açılıp pg_stat_activity içindeki client backend sayısı okundu. Her bağlantı dispose edildi, örnekler arasında test işleminin havuzları temizlendi. 60/60 açılış başarılı. Sayılar her örnekte 1, 1, 2 oldu. Son sorguda havuzda duran bağlantı da sayılır. Bu küçük deney uzun koşuda sızıntıyı dışlamaz.
- Docker SDK 10.0.404, host.docker.internal ve aynı üç işlemciyle SubmissionScopeTests ve VirusScannerTests 12/12 geçti. Tam pakette ASG aktarımında fiziksel açılışta Npgsql TimeoutException görüldü. Yığında UnpooledDataSource bulundu. Bu hata için havuz tükenmesi zorunlu açıklama değildir. Eşzamanlı ölçüm yükü ve SDK farkı nedeniyle ortamlar tek değişkenli deney sayılmaz. Docker köprü ağ geçidi ve host ağında 127.0.0.1 denemeleri Ryuk bağlantısı kuramadı.

## Tekrar koşulu

[İsteğe bağlı Linux kontrolü](../../.github/workflows/integration-postgres.yml) birbirinden bağımsız iki Ubuntu runner üzerinde varsayılan Docker ağıyla tüm Integration paketini çalıştırır. Gerçek ClamAV, sıfır atlama, sıfır başarısızlık ve Coverlet çıktısı gerekir. Tekrar için Actions üzerinden Integration with PostgreSQL and ClamAV iş akışını başlatın. Ölçüm katmanı rapor seçimini sınırlar, test filtresi uygulanmaz. İş akışı değiştiğinde PR üzerinde de koşar. Bağlantı zaman aşımı ve ürün kodu değiştirilmedi.
