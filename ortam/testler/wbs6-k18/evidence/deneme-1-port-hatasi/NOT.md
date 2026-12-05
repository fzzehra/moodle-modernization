# K18 deneme 1 (05.12.2026): başarısız, ölçüm sayılmadı

`docker compose up` modern-db için `127.0.0.1:55432` portunu bağlayamadı
(`up-soguk.log`: "bind: An attempt was made to access a socket in a way forbidden by its access permissions").
55432 portu Windows'un dışlanmış port aralığına (55355–55454; `dislanan-portlar.txt`) düşmüştü,
WinNAT yeniden başlatılarak çözüldü (kullanıcı, yönetici PowerShell'de).
modern-db ve modern başlamadı; ClamAV sağlıklıydı, neden ClamAV değildi.
Betiğin ilk sürümü `up` hatasını yakalamadığı için beklemeler zaman aşımına kadar sürdü;
betik bundan sonra her adımda hata verip çıkacak ve her bekleme 10 dk ile sınırlı olacak şekilde düzeltildi.
`build_no_cache_sn: 99.8` bu denemenin önbelleksiz derleme süresidir; ölçüm tekrarlandığı için kullanılmadı.
