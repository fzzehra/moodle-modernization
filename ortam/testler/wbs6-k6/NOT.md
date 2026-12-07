# WBS-6 K6 SonarCloud bulgu/KLOC ölçümü (Sinem, 07.12.2026)

- **Ölçüt (WBS-1 §6):** K6 statik güvenlik. Eşik: yüksek/kritik bulgu 0 **ve** bulgu / 1.000 satır ≤ eski.
- **Yöntem ([quality/README](../../../quality/README.md#çıktılar)):** Bulgular SonarCloud'un `SECURITY` software quality etkisi taşıyan açık bulgularıdır (`resolved=false`). Kritik/yüksek eşiği `BLOCKER` ve `HIGH`'tır. Kullanımdan kalkan `VULNERABILITY` tipi yalnızca çapraz kontrol içindir. Security hotspot'lar sayılmaz, ayrı raporlanır. Payda ncloc'tur. Bulgu/KLOC = bulgu / (ncloc / 1.000).
- **Kaynak:** GitHub Actions'ta koşan resmî SonarCloud analizlerinin rapor artifact'ları. Analizler yeniden koşulmadı; değerler artifact'lardan okunup elle yeniden hesaplandı.
  - **Yeni sistem:** [SonarCloud koşusu](https://github.com/fzzehra/moodle-modernization/actions/runs/47848665082) (`main` push). Commit `042239401644063e7b48b825bb85d8fc85134ab0`, analiz `5117758b-5bea-4def-9571-40200667222f`, 07.12.2026 15:05 UTC. Artifact `sonar-report-modern-push-47848665082-1`.
  - **Eski Moodle:** [SonarCloud (eski Moodle) #3](https://github.com/fzzehra/moodle-modernization/actions/runs/47568898196). Moodle `cfe123f26fc7071981fe949cb16cd5a08a8234f1`, analiz `cc38ea97-6d5f-4e66-b241-1b0821dd0f0e`, 05.12.2026 21:04 UTC. Artifact `sonar-report-legacy-47568898196-1`. K13/K14 ölçümünde kullanılan analizle aynıdır.
- **Resmî ölçüm koşulları:** İki analizde de `official: true` ve `problems: []` görülür. Analiz commit'i beklenen revizyonla eşleşir. Taranan dosyalar beklenen listeyle birebir aynıdır: yeni 229, eski 514; eksik ve fazla dosya 0.
- **Kanıt dosyaları:**
  - `evidence/yeni/` ve `evidence/eski/` klasörlerinde `report.json`, `report.md`, `sonar-analysis.json`, `sonar-measures.json` ve `sonar-hotspots.json` var.
  - `k6-security-issues.json`, artifact'taki `sonar-security-issues.json` dosyasının özetidir. Commit yazarlarının e-posta adresleri depoya girmesin diye `author` alanı çıkarıldı. Dosya, `VULNERABILITY` çapraz kontrolünün bulgu anahtarlarını da içerir.

## Sonuç

| Ölçü | Yeni (`0422394`) | Eski (`cfe123f`) |
| --- | ---: | ---: |
| Güvenlik bulgusu (`SECURITY`) | 5 | 44 |
| Önem dağılımı | MEDIUM 5 | HIGH 32, MEDIUM 11, LOW 1 |
| Yüksek/kritik (`BLOCKER`, `HIGH`) | **0** | 32 |
| Çapraz kontrol: `VULNERABILITY` tipi | 5 (BLOCKER/CRITICAL 0); anahtarlar aynı | 44 (CRITICAL 32); anahtarlar aynı |
| Security hotspot | 0 | 0 |
| ncloc | 10.298 (cs 10.032, js 266) | 87.212 (php 79.976, js 7.236) |
| **Bulgu / 1.000 satır** | **0,4855** | **0,5045** |

- **Doğrulama:** 5 / 10,298 = 0,4855 ve 44 / 87,212 = 0,5045. Değerler betiğin `report.json` çıktısıyla aynı.
- **Bulguların kuralları, yeni sistem:** 3 adet `csharpsquid:S2068` (sabit parola). Bulgular `AuthDatabaseConfiguration.cs`, `FilesDatabaseConfiguration.cs` ve `GrdDatabaseConfiguration.cs` içindeki yerel geliştirme yedek bağlantı dizesindedir. Ayrıca 1 adet `S2077` (`MigrationHelpers.ResetSequenceAsync`, biçimlendirilmiş SQL) ve 1 adet `S5693` (`FileManager.razor`, istek boyutu sınırı) var.
- **Bulguların kuralları, eski sistem:** 32 adet `php:S4790` (zayıf özet algoritması), 8 adet `S2245` (sözde rastgele sayı üreteci), 3 adet `S5122` (geniş CORS) ve 1 adet `S2092` (secure bayraksız çerez).
- **Önceki analiz:** `08d1743` analizinde aynı 5 bulgu ve ncloc 10.272 vardı (0,4868 / 1.000 satır). Sonuç iki revizyonda da aynı yöndedir.

## Karşılaştırılabilirlik

- **Aynı olanlar:**
  - Araç SonarCloud'dur. Yöntem aynı `scope.py` ile uygulandı ve aynı sınıflandırma kullanıldı.
  - Kalite profili iki projede de yerleşik "Sonar way core"dur.
  - Etkin kural sayıları iki dışa aktarmada da aynıdır: cs 175, php 97, js 257. 07.12.2026'daki herkese açık SonarCloud kural sorgusu da aynı sayıları verdi.
  - Kapsam, yeni sistemde karşılığı olan işlevlerle sınırlıdır: `modern.scope` ve `legacy.scope` Kapsam A.
- **Diller farklı:**
  - Eski bulguların tümü PHP'dedir; yenininkilerin tümü C#/Razor'dadır.
  - Profilde `SECURITY` etkili etkin kural sayısı C# için 69, PHP için 53, JavaScript için 109'dur.
  - Kural kümeleri dile özgüdür. Bu nedenle yoğunluk, aynı kural setinin sonucu değil, aynı yöntemin iki dile uygulanmasıdır.
- **Hotspot:** Profilde security hotspot kuralı etkin değildir; sorgu 0 döndü. Bu nedenle iki sistemde de hotspot 0'dır. Hotspot düzeyindeki riskler iki tarafta da ölçülmedi.
- **Bulgu niteliği:** Bulguların çoğu "burada güvenli olduğundan emin olun" biçimindeki inceleme gerektiren kurallardır. Hiçbir bulgu elle sınıflandırılmadı; false positive ayıklaması yapılmadı. Eşik ham araç sayısıyla değerlendirildi.
- **Fark küçük:** Yeni sistem eski yoğunluğun %3,8 altındadır. Aynı kod büyüklüğünde tek bir ek bulgu sonucu tersine çevirir: 6 / 10,298 = 0,5826. Sonuç bulgu sayısındaki küçük değişimlere duyarlıdır.
- **Kapsam asimetrisi (belirleyici):**
  - `modern.scope` dosyası `src/**` altındaki tüm üretim kodunu alır; yalnızca `Fakes/**` ve seed kodu dışlanır. Bu nedenle yeni taramada eski sistemde karşılığı olmayan ADV, PLAN ve WBS-4 aktarım aracı da vardır.
  - `legacy.scope` (Kapsam A) ise yalnızca AUTH, CRS, ASG, GRD ve FILE karşılıklarını içerir.
  - K15'teki sınıflama ([modul_dagilimi.py](../wbs6-k15/modul_dagilimi.py), dosya adına göre ve yaklaşık) Sonar dosya ölçülerine aynen uygulandı. Bu dosyalar 53 dosya ve 2.550 ncloc tutar; bunun 905 ncloc'u aktarım aracıdır. Bu dosyalardaki tek bulgu `MigrationHelpers.cs` içindeki `S2077`'dir.
  - **Karşılığı olan işlevlerle:** 4 bulgu / 7,748 = **0,5163** / 1.000 satır. Bu değer eskinin 0,5045 değerinden büyüktür.
  - Bu kapsamda eşiği sağlamak için en fazla 3 bulgu olmalıydı (0,5045 × 7,748 = 3,91).
  - Sonuç olarak yoğunluk koşulu resmî kapsamda sağlanır (0,4855), karşılığı olan işlevler kapsamında sağlanmaz (0,5163). Hangi kapsamın K6 kararına esas olacağı belgelenmiş değil.
  - Bu yeniden hesap, resmî analizin dosya bazlı ölçülerinden yapılmış bir duyarlılık hesabıdır; ayrı bir SonarCloud analizi değildir.

## Karar

- **Yüksek/kritik 0 koşulu: karşılandı.** SonarCloud'da yüksek/kritik bulgu 0'dır; CodeQL C# sonucu da 0'dır. Eskide 32 yüksek bulgu vardır.
- **Bulgu/KLOC ≤ eski koşulu: karara bağlanmadı.**
  - Resmî kapsamda sağlanır: 0,4855 ≤ 0,5045.
  - Eskide karşılığı olan işlevlerle sınırlandırılınca sağlanmaz: 0,5163 > 0,5045.
  - İki sonuç da küçük farka dayanır.
  - Karar için ekibin esas kapsamı belirlemesi gerekir. Kapsam değişikliği ekip onayı gerektirir ([quality/README](../../../quality/README.md)).
  - Alternatif olarak bulgular azaltılabilir. Üç `S2068` bulgusu, ADV ve CRS'de #114 ve #116 ile kaldırılan türden sabit yerel geliştirme parolasıdır.
- **Kalite kapısı:** Kalite kapısı sonucu K6 kararına esas alınmadı.

## Erişim sınırlılığı

- Eski Moodle projesi herkese açıktır. Anonim API sorgusunda çözümlenmiş (`resolved=true`) bulgu sayısı 0 döndü; gizlenmiş bulgu yok.
- Yeni sistem projesi anonim erişime kapalıdır ("Project doesn't exist"). Bu nedenle SonarCloud arayüzünde elle "false positive" veya "accepted" olarak işaretlenmiş bulgu olup olmadığı doğrulanamadı. Bu tür bulgular `resolved=false` filtresi nedeniyle sayıya girmez.
- Kod içinde bastırma yok: `NOSONAR`, `SuppressMessage` ve `sonar.issue.ignore` aramaları boş döndü. İş akışında yalnızca kapsam `sonar.exclusions` değeri var.
- Doğrulamak için yeni projede `resolved=true` ve `impactSoftwareQualities=SECURITY` filtreleriyle bulgu araması yapılmalı. Bu arama token veya SonarCloud oturumu gerektirir.
