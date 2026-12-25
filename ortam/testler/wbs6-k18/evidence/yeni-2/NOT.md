# K18 yeni sistem ölçümü — UI geçişi sonrası tekrar (25.12.2026, depo HEAD `adfb21e`)

**Amaç:** 05.12.2026'daki ilk K18 ölçümü ([`../yeni/NOT.md`](../yeni/NOT.md), Fatma Zehra) UI geçişinden önceydi. UI geçişi (MudBlazor, bento tema, Fraunces fontu, ders illüstrasyonları, hareketli arka plan, mevsim efektleri, maskot) main'e girdikten sonra imaj boyutunun veya açılış süresinin değişip değişmediğini görmek için aynı yöntemle tekrar ölçüldü.

- Komut: `sh ortam/testler/wbs6-k18/olcum.sh ortam/testler/wbs6-k18/evidence/yeni-2` (çıkış 0). Betik değiştirilmedi.
- Bu makinede `timeout` komutu (GNU coreutils) kurulu olmadığından betiğin kendisi çalışmıyordu; `coreutils` kuruldu ve yalnız bu komut için `PATH`'e `timeout` → `gtimeout` kısayolu eklendi. Depodaki betik dosyasına dokunulmadı.
- Temel imajlar bu makinede yerelde yoktu; ilk deneme (atıldı, bkz. aşağıdaki not) imaj indirme süresini de ölçüme kattığı için geçersizdi. Bu ölçüm, imajlar yerelde önbelleğe alındıktan **sonra**, temiz (`docker compose down -v --rmi local`) bir durumdan yapıldı — 05.12 ölçümüyle aynı önkoşul (çekme süresi hariç).
- Açılış ve giriş denemesi ölçütleri 05.12 ile birebir aynı yöntemle alındı (bkz. `olcum.sh`).

## Sonuçlar (karşılaştırma)

| Ölçüt | 05.12.2026 (UI öncesi) | 25.12.2026 (UI sonrası) |
| --- | --- | --- |
| `build --no-cache` | 75,8 sn | 50,2 sn |
| Soğuk açılış, health 200 | 25,3 sn | 15,9 sn |
| Soğuk açılış, `/login` 200 | 26,4 sn | 16,3 sn |
| Sıcak açılış (3 tekrar) | 11,6 / 11,7 / 11,6 sn | 9,3 / 8,6 / 8,4 sn |
| ClamAV sağlıklı (3. sıcak başlangıçtan) | +15,4 sn | +14,6 sn |
| Uygulama imajı (sıkıştırılmış) | 104,0 MB | 101,3 MB |
| Var olmayan kullanıcıyla giriş | 401 `invalid_credentials` | 401 `invalid_credentials` |

**Değerlendirme.** UI geçişi (MudBlazor, yeni fontlar, illüstrasyonlar, animasyonlar, maskot) imaj boyutunu büyütmedi (101,3 MB'a karşı 104,0 MB — fark ölçüm gürültüsü sınırında) ve açılış süresini kötüleştirmedi; bu ölçümde tüm süreler öncekinden daha kısa çıktı. Bunun nedeni muhtemelen UI varlıklarının (Blazor Server render ettiği için istemci tarafında büyük bir JS paketi yok, yalnız font/illüstrasyon/CSS gibi statik dosyalar) imaj boyutuna anlamlı katkı yapmaması; sürelerdeki genel iyileşme ise muhtemelen makine/ortam farkıdır, UI'a atfedilmez. **K18'in "Karşılandı" sonucu değişmedi; UI geçişinin dağıtılabilirliğe olumsuz etkisi yoktur.**

**Sınırlılıklar (05.12 ile aynı):** tek makine, soğuk açılış 1 kez, sıcak 3 kez, yerel imaj önbelleği (çekme süresi hariç). Ek olarak: bu koşudan önce Docker Desktop'ın disk alanı sorunu nedeniyle bir kez yeniden başlatılması gerekti (bkz. oturum notları); bu, ölçülen sürelere yansımadı çünkü ölçüm temiz/sağlıklı bir Docker durumunda alındı.
