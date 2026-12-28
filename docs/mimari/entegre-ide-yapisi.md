# Entegre IDE yapısı: YZ destekli geliştirme ortamı (İrem)

**Dayanak:** main `adfb21e`. [WBS-2 §4.1–§4.4](../WBS-2-tasarim.md#4-yapay-zekâ-destekli-geliştirme-süreci) hangi adımda hangi modelin kullanıldığını ve kontrol noktalarını tanımlar; bu belge o sürecin üstüne, **aracın kendisinin** nasıl çalıştığını gösterir — yani YZ'nin geliştirme ortamına nasıl "entegre" olduğunu.

## 1. "Entegre" ne demek, neden önemli?

İki farklı kullanım şekli var:

- **Ayrık (entegre değil):** YZ'ye soru sorulur, kod önerisi sohbet penceresinde metin olarak gelir, insan onu elle kopyalayıp projeye yapıştırır, kendisi derler, kendisi test çalıştırır, kendisi commit atar. YZ'nin gördüğü şey insanın yapıştırdığı parçalardır; gerçek depo durumunu bilmez.
- **Entegre (bu projede kullanılan):** YZ ajanı (Claude Code) aynı dosya sistemine, aynı kabuğa (bash) ve aynı git deposuna doğrudan erişir. Kodu kendisi okur, kendisi değiştirir, derlemeyi ve testi kendisi çalıştırır, sonucu kendisi görür ve düzeltir; insan sonucu commit/PR aşamasında inceler.

Fark şu: entegre modelde YZ'nin ürettiği her şey **aynı ortamda, anında doğrulanabilir** (derler mi, test geçer mi) — ayrık modelde bu doğrulama insanın elle yapmasına kalır. WBS-2 §4.2'deki uzman kontrol noktaları bu yüzden "YZ çıktısını incele" değil, "YZ'nin zaten çalıştırdığı derleme/test sonucunu ve kod farkını incele" anlamına gelir.

## 2. Yapı diyagramı

```mermaid
flowchart TB
  dev(["<b>Geliştirici (insan)</b><br/>[Modül sahibi]"]):::kisi
  agent["<b>YZ ajanı</b><br/>[Claude Code, terminal/IDE eklentisi]<br/>Sonnet/Opus ailesi (WBS-2 §4.1)"]:::sistem
  subgraph tools["Araç erişimi [aynı süreç/host]"]
    fs["<b>Dosya sistemi</b><br/>Read / Edit / Write<br/>kod, test, doküman"]:::kont
    sh["<b>Kabuk</b><br/>bash: dotnet build/test,<br/>stryker, cloc, axe, k6"]:::kont
    git["<b>Git / GitHub CLI</b><br/>commit, branch, PR"]:::kont
    mem["<b>Bellek ve beceriler</b><br/>proje kuralları, WBS şablonları,<br/>tekrar eden görev betikleri"]:::kont
  end
  repo[("<b>Depo</b><br/>src/, tests/, docs/,<br/>scripts/, quality/")]:::bil
  ci["<b>GitHub Actions CI</b><br/>derleme, birim/entegrasyon test,<br/>CodeQL, SonarCloud, E2E"]:::dis
  main[("<b>main</b>")]:::sistem

  dev -->|"görev tanımlar,<br/>PR'ı inceler"| agent
  agent --> fs
  agent --> sh
  agent --> git
  agent --> mem
  fs <--> repo
  sh <--> repo
  git -->|"PR açar"| repo
  repo --> ci
  ci -->|"zorunlu kontrol geçerse"| main
  ci -.->|"başarısızsa geri bildirim"| agent

  classDef kisi fill:#08427b,stroke:#052e56,color:#fff
  classDef sistem fill:#1168bd,stroke:#0b4884,color:#fff
  classDef kont fill:#438dd5,stroke:#2e6295,color:#fff
  classDef bil fill:#85bbf0,stroke:#5d82a8,color:#000
  classDef dis fill:#8a8a8a,stroke:#6b6b6b,color:#fff
```

**Okunuşu:** YZ ajanı tek bir "kara kutu kod üreteci" değil; dosya sistemi, kabuk ve git'e doğrudan erişen bir ajan. Derleme/test hatası aldığında bunu kendisi görür ve düzeltir (kesikli geri bildirim oku); insan devreye yalnız görev tanımında ve PR incelemesinde girer (WBS-2 §4.2 kontrol noktaları).

## 3. Döngünün adımları

| Adım | YZ ajanının yaptığı | İnsanın doğruladığı |
| --- | --- | --- |
| 1. Bağlamı oku | İlgili dosyaları, testleri, WBS/sözleşme belgelerini kendisi tarar (`grep`, `find`, dosya okuma) | Doğru dosyaların tarandığını (kapsam) |
| 2. Değişikliği uygula | Kodu/dokümanı doğrudan depoda değiştirir | Diff'in gereksinimle eşleştiğini |
| 3. Yerinde doğrula | `dotnet build`, `dotnet test`, `stryker`, `cloc`, `axe` vb. araçları aynı kabukta çalıştırır, çıktıyı okur | Çalıştırılan komutun ve sonucun doğru yorumlandığını |
| 4. Düzelt (gerekirse) | Hata/başarısız test görürse kendisi tekrar dener | Tekrar sayısının makul olduğunu (re-work, K17) |
| 5. Commit / PR | Git ile commit atar, PR açar | PR açıklaması ve kapsamını |
| 6. CI kapısı | — | GitHub Actions'ın zorunlu kontrolleri (derleme, test, CodeQL, Sonar, E2E) geçmeden `main`'e girmez |

6. adım insan onayından bağımsız, otomatik bir kapıdır — bu yüzden YZ'nin "iddia ettiği" değil, **CI'ın doğruladığı** sonuç main'e girer (WBS-2 §4.2: "Hiçbir YZ çıktısı... ilgili kontrol noktasından geçmeden main'e eklenmez").

## 4. Neden dilden ve ölçekten bağımsız

Yukarıdaki döngüde dile özgü olan tek şey 3. adımdaki komutlar (`dotnet` yerine `mvn`, `npm test`, `pytest` olabilir). Döngünün kendisi — **oku → değiştir → aynı ortamda çalıştırıp doğrula → gerekirse düzelt → commit → CI kapısı** — hedef dilden bağımsızdır: ajan hangi dilde kabuk komutu çalıştırabiliyorsa o dilde aynı şekilde işler. Ölçek büyüdükçe değişen şey döngünün kendisi değil, 6. adımdaki CI kapısının kapsamı (daha fazla modül, daha fazla test) ve WBS-2 §4.4'teki gibi efor/hata ölçümünün modül sayısına yayılmasıdır. Bu, white paper'daki "başka dilde olsaydı?" ve "büyük sistemlere uygulanır mı?" sorularının teknik dayanağıdır: yöntem bir dile değil, bu araç-entegrasyon döngüsüne bağlıdır.

## 5. Bu projede somut örnekler

| Araç erişimi | Örnek |
| --- | --- |
| Kabuk → ölçüm betiği | `python scripts/measure.py AUTH --mode both` (Stryker + Coverlet, [mutation-coverage.md](../mutation-coverage.md)) |
| Kabuk → statik analiz | `python quality/scripts/scope.py cloc ...` (K15) |
| Dosya sistemi → mimari kural | [ArchitectureTests.cs](../../tests/Moodle.UnitTests/ArchitectureTests.cs) katman ihlalini derleme zamanında değil testte yakalar (K13) |
| Git/GitHub CLI → PR kapısı | Her modülün PR'ı CI zorunlu kontrollerinden geçmeden `main`'e girmez (WBS-2 §4.2) |
| Bellek/beceri → tekrar eden görev | NTF olayı gibi aynı kalıptaki beş olay, her modül sahibi için aynı ortak sözleşmeye (`docs/NTF-Ortak-Olay-Sozlesmesi.md`) göre ajan tarafından aynı şekilde bağlanır |

**NTF'ye not:** NTF modülü bu belgenin dayandığı sürümden sonra `main`'e girdi. Modüllerin NTF'yi doğrudan değil yalnız olay üzerinden tanıdığını [ArchitectureTests.cs](../../tests/Moodle.UnitTests/ArchitectureTests.cs) içindeki `Diger_moduller_Notifications_ad_alanini_dogrudan_kullanmaz` testi denetler.
