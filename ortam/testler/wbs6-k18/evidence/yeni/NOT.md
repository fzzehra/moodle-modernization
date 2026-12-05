# K18 yeni sistem ölçümü (05.12.2026, 19:29 UTC, depo HEAD 558a2ff)

- Komut: `sh ortam/testler/wbs6-k18/olcum.sh ortam/testler/wbs6-k18/evidence/yeni` (çıkış 0).
  Eşik komutu `docker compose -f docker/docker-compose.yml up --build`; betik yalnız `-p wbs6k18`
  (ayrı birimler) ve `-d` (beklemeden süre ölçmek için) ekler. Compose dosyası değiştirilmedi.
- Temel imajlar (`mcr.microsoft.com/dotnet/*`, `postgres:17`, `clamav/clamav:stable`) yerelde vardı;
  çekme (pull) süresi hiçbir değere dahil değil. Soğuk koşu boş birimlerle ama önbellekteki derlemeyle yapıldı
  (`build --no-cache` hemen önce ayrı ölçüldü).
- Açılış süresi: komutun başından `/api/v1/health` 200'e kadar. Sağlık ucu veritabanını denetlemez, ancak
  migration'lar `app.Run`'dan önce uygulandığı için 200 veritabanının hazır olduğunu gösterir. Ayrıca var olmayan
  kullanıcıyla giriş denemesi Identity tablosuna dokunur: 401 `invalid_credentials` (`giris-yaniti.json`).
- ClamAV'ı uygulama beklemez (`depends_on` yalnız modern-db); ClamAV sağlık süresi ayrıca yazıldı.
- İmaj boyutu: `imajlar.txt` `docker image inspect` (Docker Desktop containerd deposu: sıkıştırılmış içerik
  boyutu), `imajlar-disk.txt` `docker image ls` (diskte açılmış boyut; uygulama imajı ölçümden sonra aynı HEAD ile
  önbellekten yeniden derlendi, imaj kimliği farklı, yaklaşık değer).
- Ön sorun: ilk deneme başarısız (`../deneme-1-port-hatasi/NOT.md`). 55432 portu Windows'un dışlanmış port
  aralığına düşmüştü, WinNAT yeniden başlatılarak çözüldü.
- Ölçümden sonra durdurulan mevcut `docker` projesi yeniden başlatıldı. Bu projede `SEED_SAMPLE_DATA=true` olduğundan
  uygulama ClamAV hazır olmadan örnek dosyayı taratıp çöktü (çıkış 139, "Virüs taraması tamamlanamadı"):
  bilinen başlangıç hatası, Seray'a bildirildi. ClamAV sağlıklı olunca uygulama ayrıca başlatıldı
  (ClamAV bekleme 0 sn, çünkü o sırada zaten sağlıklıydı; health 6 sn). Ölçüm koşusu bundan etkilenmedi:
  orada örnek veri kapalıydı ve uygulama çökmedi.
- Ölçümden sonra main'e PR #96 (`dff5292`) geldi: örnek veri yükleyicisi ClamAV'ı bekler
  (`Seed__ScannerWaitSeconds`). K18 bu revizyonda yeniden ölçülmedi.
