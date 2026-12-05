# WBS-5 karşılaştırmalı test çatısı

Aynı senaryoyu eski Moodle'da ve yeni sistemde çalıştırır, her denemeyi aynı alanlarla kaydeder ve sonucu [WBS-5 sonuç tablosu](../../../docs/WBS-5-karsilastirmali-test.md#1-yöntem) biçiminde yan yana yazar. Yöntem [WBS-5 GRD karşılaştırmasıyla](../../../docs/wbs5-grd-karsilastirma.md) uyumludur: HTTP kodlarının birebir aynı olması beklenmez, kullanıcı açısından sonuç (çıktı, veri değişikliği, erişim kararı) karşılaştırılır. Kayıt alanları [K4 kanıtındaki](../legacy-comparison/evidence/k4-moodle-missing.json) alan adlarıyla aynıdır.

Yalnızca Python 3.10+ standart kütüphanesi kullanılır.

## Ön koşullar

- **Eski sistem:** [ortam kurulumu](../../README.md) ve ortak örnek veri, `http://localhost:8000`.
- **Yeni sistem:** örnek veriyle çalışır durumda, `http://localhost:8080`:

  ```bash
  SEED_SAMPLE_DATA=true docker compose -f docker/docker-compose.yml up -d --build
  ```

  Windows'ta `55432` portu ayrılmışsa veritabanı başlamaz. Bu durumda ortak dosyayı değiştirmeden, depo dışında `services: { modern-db: { ports: !reset [] } }` içeren bir ek dosyayı ikinci `-f` ile verin; uygulama veritabanına iç ağdan bağlanır.
- **Docker CLI:** ortam bilgisi (revizyon, debug ayarı, imaj kimliği) konteynerlerden okunur. Konteyner adları `MOODLE_WEB_CONTAINER`, `MOODLE_DB_CONTAINER`, `MODERN_CONTAINER`; adresler `MOODLE_URL`, `MODERN_URL` ile değiştirilebilir.

## Kimlik bilgileri

Parolaları depo dışında, yalnızca sizin okuyabildiğiniz bir JSON dosyasında tutun. Sistem başına ayrı eşleme kullanılır, çünkü iki sistemin parolaları farklı olabilir:

```json
{"moodle": {"ogretmen1": "…", "ogrenci1": "…"}, "yeni": {"ogretmen1": "…", "ogrenci1": "…"}}
```

```bash
export KARSILASTIRMA_CREDENTIALS="$(cat "$HOME/.config/karsilastirma/credentials.json")"
```

`"moodle"` anahtarı yoksa [ASG/GRD testlerindeki](../asg-grd/README.md) `ASG_GRD_CREDENTIALS` düz eşlemesi kullanılır. Parola, çerez ve belirteçler hiçbir çıktıya yazılmaz. Parolası tanımlı olmayan kullanıcı gerektiren senaryo "Bekliyor" sonucu verir.

## Çalıştırma

Depo kökünden:

```bash
python -I ortam/testler/karsilastirma/calistir.py                 # tüm senaryolar
python -I ortam/testler/karsilastirma/calistir.py T-AUTH-02 --cikti "$HOME/moodle-lab/karsilastirma-runs"
python -I -m unittest discover -s ortam/testler/karsilastirma -t ortam/testler/karsilastirma   # çatının kendi testleri
```

- `--cikti`: ham çıktının üst dizini; deponun içi reddedilir. Varsayılan `~/moodle-lab/karsilastirma-runs`, o yoksa sistemin geçici dizini. Her koşu kendi `run.*` dizinine `kayit.json` ve `tablo.md` yazar.
- `--derlendi`: yeni sistem imajını aynı koşuda `--build` ile derlediğinizi beyan eder. Verilmezse ortam bloğunda "imaj kaynağı doğrulanmadı" yazar; çünkü deponun HEAD'i çalışan imajın kaynağını kanıtlamaz.
- Çıkış kodu: K sınıfında "Aynı", D sınıfında "Düzeldi" çıkmayan senaryo varsa 1.

## Eski sisteme dokunma kuralları

- Eski sistemde veri yazan istek gönderilmez: senaryolar yalnızca GET, giriş formu ve çıkış bağlantısı kullanır. Giriş ve çıkış Moodle'ın kendi oturum ve günlük kayıtlarını yazar; bu, uygulamanın kendi davranışıdır.
- **Tek istisna, kullanıcı durumu senaryolarıdır** (T-AUTH-04 askıya alma, T-AUTH-09 zorunlu parola değişikliği). Yalnızca `ogrenci10` değişir; değişikliği örnek verinin manager kullanıcısı `yonetici1` Moodle web arayüzüyle yapar (`MoodleIstemci.durum_degistir`, `form_gonder`) ve `finally` içinde geri alır. Önce ve sonra durum salt okunur SELECT ile okunur; geri alma doğrulanamazsa koşu `RuntimeError` ile kırmızı biter. Site ayarı, admin hesabı ve başka kullanıcılar değişmez; parola değiştirilmez.
- Site ayarı gerektiren ön koşullar (T-AUTH-06 `lockoutthreshold`, T-AUTH-10 `config.php` debug) değiştirilmez; Moodle tarafı "Bekliyor" kalır, okunan ayar kayda yazılır. Başka veri değiştiren bir eski sistem senaryosu gerekiyorsa [ASG/GRD işlevsel testindeki](../asg-grd/README.md) gibi izole bir veritabanı kopyasında çalıştırılmalıdır (`MOODLE_URL` ile kopyanın adresi verilir).
- **Puan yazan GRD senaryoları** (T-GRD-01, T-GRD-02, T-GRD-04) yalnızca izole bir Moodle kopyasında çalışır. Kopyanın adresi `MOODLE_URL`, konteynerleri `MOODLE_WEB_CONTAINER` ve `MOODLE_DB_CONTAINER` ile verilir ve `MOODLE_IZOLE_KOPYA=1` beyan edilir. Paylaşılan kurulum (`:8000`, `moodle-docker-*`) reddedilir ve web konteynerinin `MOODLE_URL` portunu yayınladığı doğrulanır; aksi halde senaryo "Bekliyor" verir. Değişiklikleri `ogretmen1` Moodle arayüzüyle yapar: puan formu, not defterinde not düzenleme (kilit, elle değiştirme, gizli) ve kalem düzenleme (gizli). Önce ve sonra durum salt okunur SELECT ile okunur, `finally` içinde özgün değerler geri yazılır. Moodle boş puanla kaydedilen formda değerlendirme satırını boş puanla tutar; geri alma, puanı ve not defteri değerini karşılaştırır. Yeni sistemde kilit, elle değiştirme ve gizleme için arayüz yoktur: bu bayraklar `yeni_sql` ile test veritabanında kurulup kapatılır, puanlar API ile yazılıp özgün değere döndürülür. Yeni sistemde ilk puan kaydı not kalemini oluşturur; kalem geri almadan sonra boş notlarla kalır.
- Moodle veritabanına doğrudan yalnızca `BEGIN READ ONLY` işlem içinde SELECT ile bağlanılır (`moodle_sql`, debug ayarı). Veritabanı kullanıcı adı ve parolası konteynerin kendi ortamından alınır, çıktıya yazılmaz.
- Yeni sistemde askıya alma, zorunlu parola ve kilit açma için arayüz yoktur. Bu bayraklar yeni sistemin kendi Docker test veritabanında (`yeni_sql`, `MODERN_DB_CONTAINER`, varsayılan `docker-modern-db-1`) kurulur ve önce okunan özgün değere geri yazılır. Bir ret başarısız olur ve veri değişirse senaryo özgün değeri geri yazar; ikisi de `tür: "geri alma"` kaydı olarak eklenir.

### Geri alma başarısız olursa (elle)

- Moodle askısı: `yonetici1` ile *Site administration › Users › Browse list of users* sayfasında `ogrenci10` için "Activate" (ya da `admin/user.php?unsuspend=<id>&sesskey=…`).
- Moodle zorunlu parola: `yonetici1` ile `user/editadvanced.php?id=<id>` formunda "Force password change" kutusunu kaldırıp kaydedin.
- GRD izole kopya: `ogretmen1` ile *Not defteri › Notu düzenle* (`grade/edit/tree/grade.php?courseid=2&itemid=<kalem>&userid=<id>`) formunda kilit, elle değiştirme ve gizli kutularını kaldırın; kalem gizliyse `grade/edit/tree/item.php?courseid=2&id=<kalem>` formunda "Hidden" kutusunu kaldırın; puanı ödevin değerlendirme formunda özgün değere yazın. Kopya geçici olduğundan silinip yeniden kopyalanması da yeterlidir.
- Yeni sistem: `docker exec -i docker-modern-db-1 psql -U moodle -d moodle_modern` içinde `UPDATE "AspNetUsers" SET "Suspended"=false, "RequirePasswordChange"=false, "AccessFailedCount"=0, "LockoutEnd"=NULL WHERE "UserName"='ogrenci10';`

## Kayıt ve karar

- Her deneme bir `Gozlem` kaydıdır: `senaryo, sistem, tür, kullanıcı, işlem, http, yönlendirme, son_http, son_url, mesaj, hata_kodu, önce, sonra, değişmedi, korunan_içerik_döndü, yığın_izi, zaman_utc`.
- Ortam bloğu Moodle revizyonunu ve geçerli debug ayarını (`config.php`'deki değer `m_config`'i geçersiz kılar), yeni sistemin depo HEAD'ini, çalışma ağacı durumunu ve imaj kimliğini kaydeder.
- Durumlar WBS-5 §1 ile aynıdır: **Aynı**, **Düzeldi**, **Fark**, **Bekliyor**. İzin ve ret birlikte ölçülen senaryolar `beklenen_karari(yeni_ret_kodlari)` kullanır: `kabul` türündeki gözlemde izin (Moodle 200 ve korunan içerik, yeni sistem 2xx ve korunan içerik), `ret` türündekinde ret beklenir. Moodle reddi giriş sayfasına, kayıt sayfasına (`/enrol/index.php`) ya da parola sayfasına yönlendirme, başarısız girişte giriş formunda kalma veya izin hatasıdır; yeni sistem reddi senaryonun verdiği hata kodlarıdır (ör. `invalid_credentials`, `account_locked`, `password_change_required`). Moodle tarafı ön koşul yüzünden Bekliyor kalırsa `yeni_degerlendirme` yeni sistemin kabul ölçütünü açıklamaya ekler. Yalnızca yetkisiz işlem ölçen senaryolar ortak `ret_karari` fonksiyonunu kullanır: iki sistem de reddetmeli, korunan içerik dönmemeli, veri değişmemelidir. Yeni sistemde yalnızca `forbidden` ve `not_authenticated` hata kodları ret sayılır; `password_change_required`, `invalid_csrf`, `auth_not_ready` gibi kodlar "Bekliyor" verir.
- Değer senaryoları (`tür: "değer"`, T-GRD-01/02/04) her denemenin önceki ve sonraki değerini, kabul veya reddini ve beklenene uyup uymadığını (`sonra.uydu`) kaydeder; karar `_grd.uyum_karari` ile verilir. Ret biçimi (Moodle form hatası, yeni API 409/422) karara girmez.
- İzinli okuma senaryoları (`tür: "okuma"`, ör. T-GRD-03) gözlenen içeriği `mesaj` ve `sonra` alanlarında özetler; tablo hücresinde `mesaj` gösterilir ve senaryo kendi karar fonksiyonunu verir.
- `yığın_izi` K3 için ayrı kaydedilir, yetki kararına girmez. Yerel moodle-docker kurulumu `config.php`'de DEBUG_DEVELOPER ile çalıştığı için Moodle izin hatalarını yığın iziyle (HTTP 500) gösterebilir.

## Senaryo ekleme

1. `senaryolar/t_auth_02.py` dosyasını kopyalayın (ör. `senaryolar/t_crs_05.py`).
2. `eski(baglam)` ve `yeni(baglam)` fonksiyonları `Gozlem` listesi döndürür. Ön koşul sağlanmazsa `Bekliyor` istisnası fırlatın. Kayıtları kimlik numarasıyla değil adla eşleştirin (kısa ad, kullanıcı adı); iki sistemin kimlikleri farklı olabilir.
3. `SENARYO = Senaryo(...)` içinde test kimliği, gereksinim kimliği, sınıf (K/D/Y), başlangıç ve beklenen sonucu WBS-1'deki test senaryosundan alın; karar için `ret_karari` ya da kendi fonksiyonunuzu verin.
4. `calistir.py` içindeki `SENARYOLAR` sözlüğüne ekleyin.

## Kanıtlar

Ham çıktılar depo dışında kalır. Depoya yalnızca gizli bilgi içermediği kontrol edilmiş `kayit.json` ve `tablo.md`, `evidence/<test-kimliği>/` altına konur. Örnek: [T-AUTH-02](evidence/t-auth-02/tablo.md), [T-GRD-03](evidence/t-grd-03/tablo.md), [T-GRD-05](evidence/t-grd-05/tablo.md).

Kayıtlı senaryolar: T-AUTH-01–10 ([evidence](evidence/)), T-GRD-01–05. T-GRD-01, 02, 03 ve 04 için yeni sistemde `ASG_SEED_SAMPLE=true` gerekir; T-GRD-01, 02 ve 04 Moodle tarafında izole kopya ister. T-GRD-06 tarayıcı kabulüdür, çatıda değildir.
