# WBS-6 K6 nihai SonarCloud ölçümü

**Yeni analiz:** `d734aee025233a761f770f4038b2e44eb3eb25ff`, main push, 07.12.2026 20:11:52 UTC. Analiz kimliği `2cb0ab9c-1d8d-40be-9a10-2433b8dfc3b7`. Artifact SHA-256 özeti `a8247cfc96f10274c6bfeaf4d2bd5f436861ceeb05b14dbfef6660cc8ec89f8a` GitHub API ile eşleşti. `official: true`, `problems: []` ve beklenen revizyon eşleşiyor. Beklenen ve taranan 234 dosya birebir aynı. [Başarılı koşu](https://github.com/fzzehra/moodle-modernization/actions/runs/47907352149) · [Artifact](https://github.com/fzzehra/moodle-modernization/actions/runs/47907352149/artifacts/16097284527) · [Analiz kaydı](evidence/nihai-d734aee/sonar-analysis.json)

**Eski karşılaştırma:** Önceki resmî Moodle Kapsam A ölçümü, `cfe123f26fc7071981fe949cb16cd5a08a8234f1`. AUTH, CRS, ASG, GRD ve FILE karşılıklarını kapsar. [Eski rapor](evidence/eski/report.md) · [#141 ölçümü](NOT.md)

## Yöntem ve dosya kapsamı

#141'deki yöntem uygulandı. `resolved=false` ile alınan ve `SECURITY` etkisi taşıyan açık bulgular sayıldı. Yüksek/kritik, bu etkinin `BLOCKER` veya `HIGH` önemidir. `VULNERABILITY` tipi çapraz kontroldür ve yeni analizde aynı iki anahtarı döndürdü. Hotspot sayısı iki sistemde de 0'dır. Yoğunluk bulgu sayısı × 1.000 / SonarCloud `ncloc` olarak hesaplandı.

Eşdeğer kapsam, #141'deki [K15 yol sınıflandırıcısıyla](../wbs6-k15/modul_dagilimi.py) belirlendi. ADV, PLAN ve WBS-4 aktarım aracı, hem bulgu sayısından hem `ncloc` toplamından çıkarıldı. AUTH, CRS, ASG, GRD, FILE ve ortak altyapı dahil edildi. Hariç grubunun dökümünde önce aktarım dizini (`/migration/`, `Moodle.Migration/`), sonra PLAN yolu veya adı, ardından ADV esas alındı. Bulgular, `component` alanındaki dosya yoluyla eşleştirildi. Dosya bazlı `ncloc` toplamı olan 10.563, proje ölçüsüyle eşleşti. Tarama kapsamı ve kalite eşikleri korundu. [Dosya bazlı sınıflandırma](evidence/nihai-d734aee/file-scope.csv)

| Grup | Dosya | ncloc | Eşdeğer kapsam |
| --- | ---: | ---: | --- |
| AUTH | 18 | 651 | Dahil |
| CRS | 50 | 2503 | Dahil |
| ASG | 18 | 689 | Dahil |
| GRD | 25 | 1223 | Dahil |
| FILE | 39 | 1997 | Dahil |
| Ortak | 27 | 776 | Dahil |
| ADV | 28 | 1327 | Hariç |
| PLAN | 13 | 426 | Hariç |
| Aktarım | 16 | 971 | Hariç |

| Kapsam | Dosya | Açık güvenlik bulgusu | Yüksek/kritik | ncloc | Bulgu/KLOC |
| --- | ---: | ---: | ---: | ---: | ---: |
| Eski Moodle Kapsam A | 514 | 44 | 32 | 87.212 | 0,5045 |
| Modern eşdeğer kapsam | 177 | 1 | 0 | 7.839 | **0,1276** |
| Modern resmî taramanın tamamı | 234 | 2 | 0 | 10.563 | 0,1893 |

**K6 karşılandı.** Eşdeğer kapsamda yüksek/kritik 0 ve 0,1276 ≤ 0,5045. FILE `S5693` (`FileManager.razor:119`) eşdeğer kapsamda sayıldı. Aktarım aracı `S2077` (`MigrationHelpers.cs:26`) resmî toplamda sayıldı. İki bulgu da `MEDIUM`. [Bulgu dökümü](evidence/nihai-d734aee/k6-security-issues.json)

## S2068 doğrulaması

Ölçülen revizyon AUTH #143, FILE #145 ve GRD #146 düzeltmelerini içeriyor. Üç dosya tarama kapsamında ve sabit parola geri dönüşleri kaynakta kaldırılmış. Önceki üç anahtar açık güvenlik ve çapraz kontrol listelerinde yok.

| Düzeltme | Önceki bulgu anahtarı | Yeni analiz |
| --- | --- | --- |
| AUTH #143 | `AaI8uoI3LrHhANOcXV7N` | Açık listede yok |
| FILE #145 | `AaI8uoIcLrHhANOcXV7M` | Açık listede yok |
| GRD #146 | `AaI8uoJQLrHhANOcXV7O` | Açık listede yok |

Anonim SonarCloud API erişimi yeni proje için 404 döndü. Açık listeden çıkış doğrulandı. SonarCloud'daki kapatma nedeni ayrıca görülemedi. Sınıflama dosya düzeyinde ve yaklaşık. PHP, C# ve JavaScript kural kümeleri dile özgüdür. Kalite kapısı sonucu K6 hesabına dahil edilmedi.
