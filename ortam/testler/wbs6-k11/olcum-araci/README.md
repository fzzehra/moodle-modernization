# K11 ölçüm aracı

[protokol.md](../protokol.md)'ye göre yapılan insan katılımcı oturumlarında görev süresini ve tıklama sayısını
otomatik kaydeder. Araç görev yapmaz: yalnızca temiz (çerezsiz) bir Chromium penceresi açar ve sistemin başlangıç
adresini yükler. Giriş dahil her adımı katılımcı kendisi yapar.

## Kurulum

```powershell
Set-Location "$env:TEMP\moodle-wbs6-k11-olcum-kaniti\ortam\testler\wbs6-k11\olcum-araci"
$env:PLAYWRIGHT_SKIP_BROWSER_DOWNLOAD = "1"   # makinedeki Playwright Chromium'u (1194) kullanılır
npm install
npm test                                      # aracın kendi testi; Moodle'a bağlanmaz
```

## Oturum

Her katılımcı iki oturum yapar, biri her sistem için. Sıra gruba göre belirlenir: A grubu önce eski, B grubu önce
yeni sistemi kullanır.

```powershell
node olc.mjs --katilimci Sinem-01 --grup B --sistem yeni --url <yeni sistem adresi>
node olc.mjs --katilimci Sinem-01 --grup B --sistem eski --url http://localhost:8000
```

1. Terminal sıradaki görevin metnini ve başarı ölçütünü gösterir. Kolaylaştırıcı metni katılımcıya okur.
2. Okuma bitince tarayıcıda **F8**'e (ya da terminalde Enter'a) basılır; süre başlar.
3. Katılımcı "bitirdim" deyince kolaylaştırıcı ölçütü kontrol eder ve **F9** (tamamlandı; terminalde `e`) ya da **F10**
   (tamamlanamadı; terminalde `h`) tuşuna basar. 120 sn dolarsa görev kendiliğinden "tamamlanamadı" olarak biter.
4. Terminal süreyi, tıklama sayısını ve son sayfayı gösterir. Kolaylaştırıcı isteğe bağlı bir not girer.
5. T5'ten sonra katılımcı o sistem için [SUS formunu](../sus-anketi.md) doldurur. Kolaylaştırıcı 10 yanıtı terminale
   girer; araç puanı standart formülle hesaplar. Form doldurulmadıysa boş bırakılır, değer uydurulmaz.

F8, F9 ve F10 tuşları tıklama sayılmaz ve sayfaya iletilmez. Çıkmak için terminalde `q` girilir; yarım oturum
`yarida-kesildi` durumuyla saklanır.

## Ölçüm kuralları

- **Süre:** F8 ile F9/F10 (ya da 120 sn sınırı) arası, milisaniye çözünürlükte; araçtaki monoton saatle ölçülür.
- **Tıklama** = işaretçi + klavyeyle alan + geri/ileri:
  - **İşaretçi:** sayfada fare tıklaması ya da dokunma (`pointerdown`). Fare yan düğmeleri burada sayılmaz, çünkü
    yol açtıkları gezinme ayrıca sayılır.
  - **Klavyeyle alan:** Tab ile girilip yazılan her metin alanı için 1. Tıklanarak girilen alan için ayrıca sayılmaz.
    Karakterler ve Enter sayılmaz (protokol: "metin kutusuna yazı girme tek bir alana girme olarak sayılır").
  - **Geri/ileri:** tarayıcının geri ya da ileri gezinmesi başına 1.
- **Uyarılar:** etkileşimsiz gezinme (adres çubuğu olabilir) ve sayfa yenileme sayılmaz; görev kaydına uyarı olarak
  yazılır.
- **Tamamlanma:** başarı ölçütüne kolaylaştırıcı karar verir. Kayıttaki son sayfa adresi bu kararın kanıtıdır.

## Kayıtlar

Varsayılan klasör `%USERPROFILE%\moodle-lab-k11\oturumlar`'dır (`--cikti` ile değiştirilir). Her oturum için iki
dosya oluşur:
- `<katılımcı>_<sistem>_<zaman>.json`: oturum özeti; her görevden sonra güncellenir.
- `.jsonl`: ham olay günlüğü.

Kayıtlarda yazılan metin ve parola değerleri, görev metinleri ve `sesskey` değerleri bulunmaz. Kayıtlar Git dışında
tutulur. Sonuç CSV'lerine ve `olcum-kaniti.json`'a aktarım ayrı bir adımdır.

Tarayıcının üstünde "otomatik test yazılımı tarafından kontrol ediliyor" uyarısı görünür. Bu uyarı, pencerenin
Playwright ile açılmasından kaynaklanır; araç sayfada hiçbir işlem yapmaz.
