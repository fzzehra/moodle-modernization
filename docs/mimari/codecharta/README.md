# CodeCharta 3D kod haritası (Seray)

İki sistem aynı araçla ve [`quality/scope`](../../../quality/README.md) kapsamıyla ölçüldü. Her bina bir dosyadır.

| Görsel | Ölçü |
| --- | --- |
| Taban alanı | `rloc`: kod satırı |
| Yükseklik | `complexity`: dosyanın toplam karmaşıklığı |
| Renk | `max_complexity_per_function`: dosyadaki en karmaşık fonksiyon |

## Açma

Haritalar 24.12.2026'da ve yeni hâliyle 26.12.2026'da CodeCharta 2.12.0 (`npm` paketi `codecharta-visualization`, yerel sunucu) ile açılıp denendi. Web Studio'da denenmedi; orada iki `.cc.json` dosyası birlikte yüklenir: https://maibornwolff.github.io/codecharta/visualization/app/index.html

**Görünüm ayarı:** Alan `rloc`, yükseklik `complexity`, renk `max_complexity_per_function` seçilir. COLOR yanındaki dişliden eşikler 15 ve 50 yapılır (yeşil ≤ 15 civarı, sarı orta, kırmızı 50 üstü). 15 ve 50 sunum için seçildi; proje ölçütü değildir.

## Sonuç (yeni `5054f4b`, 26.12.2026; Moodle `cfe123f2`, 24.12.2026)

| | Eski Moodle | Yeni sistem |
| --- | ---: | ---: |
| Dosya | 514 | 318 |
| Kod satırı (cloc) | 87.526 | 16.999 |
| Karmaşıklık toplamı | 18.927 | 5.467 (Razor hariç) |
| En karmaşık dosya | `mod/assign/locallib.php`: 1.947 | `AsgMigrationProjection.cs`: 269 |
| En karmaşık fonksiyon | 269 (`lib/filelib.php`) | 71 (`CrsEndpoints.cs`) |

İlk harita (24.12.2026, `fb4260a`) 289 dosya, 15.955 satır ve 5.090 karmaşıklıktı; artış bildirim modülü (NTF) ve ortak olay altyapısını da içerir. En karmaşık dosya ve fonksiyon değişmedi. Moodle haritası 26.12.2026'da yeniden üretildi ve öncekiyle bayt bayt aynı çıktı.

## Sınırlılıklar

- Satır farkı "aynı işlev" karşılaştırması değildir: yeni sistem yalnız seçilen gereksinimleri uygular, Moodle kapsamı ise bu modüllerin bütün dosyalarını içerir (WBS-6 §4.1).
- CodeCharta Razor'ı desteklemez. 55 `.razor` dosyasının satır sayısı cloc'tan eklendi, karmaşıklığı ölçülmedi; bu binalar düz görünür.
- Karmaşıklık CodeCharta'nın kendi hesabıdır, SonarCloud değerleriyle karıştırılmamalı. PHP ve C# farklı dil olduğundan karşılaştırma yaklaşıktır.

## Yeniden üretme

Java 22+, cloc ve `npm i -g codecharta-analysis` gerekir (2.5.0 ile üretildi):

```bash
python3 quality/scripts/codecharta.py --moodle <moodle-dizini>
```

SonarCloud ölçülerini de haritaya eklemek için (token komutta kalmasın diye ortam değişkeninden okunur):

```bash
ccsh sonarimport https://sonarcloud.io <proje-anahtarı> -u "$SONAR_TOKEN" -o sonar.cc.json
```
