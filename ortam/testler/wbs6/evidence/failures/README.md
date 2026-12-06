# Ölçüm dışı hazırlık ve geçersiz koşular

Bu dizindeki dosyalar nihai karşılaştırma ve verification.json sayılarına katılmaz. Ham kanıt korunur; başarısız hazırlık başarılı performans testi sayılmaz.

- Kök dizindeki başarısız pilotlar: yeni uygulamanın yeniden seed sırasında ClamAV gerektirmesi/bağlantı reddi, Moodle görünür olmayan katalog/ders DOM seçicileri, yeni ödev başlığının HTML entity farkı. Ayrıntılar ana raporda.
- `invalid-grade-selector/`: Moodle `.column-grade` hücresindeki menü metni (`Actions`) not yok işaretine ekleniyordu. `public/grade/report/user/classes/report/user.php` içindeki `.ps-1` menü sarmalayıcısı ayıklandı. Etkilenen eski not raporu 5 VU serisi ve 50 VU hazırlığı arşivlendi; her iki yükün beş tekrarı yeniden alındı.
- `invalid-course-selector/`: yeni ders detayında SENG101 hem kısa ad hem kimlik numarası alanındadır (`src/Moodle.Web/Pages/CourseDetails.razor:18–20`). Playwright strict-mode hatası ürün hatası değildir. Seçici `.crs-details dd` içindeki ilk tam eşleşmeye daraltıldı. Etkilenen pilot/ısınma/5 ve 50 VU koşuları arşivlendi; düzeltilmiş 1 VU pilotu %0 hata verdi, iki yük serisi yeniden ölçüldü.

Ölçüm koordinatörünün seçici düzeltmesi için durdurulduğu son eksik koşularda summary/execution dosyaları bulunmayabilir. Bu eksiklik gizlenmez. Runtime ölçümlerindeki gerçek zaman aşımı ve içerik hataları ise ana evidence dizininde bırakılır ve hata oranına katılır. Pilot çağrıları artık içerik hatasında da durur; ölçüm koşularında returncode=0 yalnız aracın veri toplamasının tamamlandığı anlamına gelir.

02.12.2026 oturumunda otomatik onay incelemesi kullanım sınırı nedeniyle düzeltme pilotunu başlatamadı. Bu girişim hiç çalışmadı; ürün başarısızlığı veya başarılı test sayılmadı. Kullanıcının 03.12.2026 devam talimatından sonra pilot ve kalan yeni sistem koşuları sürdürüldü. Günler arasındaki ortam/host yükü değişimi istatistiksel sınırlılıktır.
