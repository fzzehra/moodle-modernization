# SUS (System Usability Scale) anketi — Türkçe

Bu form, [protokol.md](protokol.md)'deki 5 görevi bir sistemde bitiren her katılımcı tarafından **o sistem için** doldurulur. Katılımcı iki sistemi de test ettiyse, **iki ayrı form** doldurur (biri eski, biri yeni sistem için) — hangi sistem için doldurduğunu üstte işaretleyin.

Her ifadeye, **az önce kullandığınız sistemle ilgili ilk tepkinizi** düşünerek, 1-5 arası bir puan verin. Doğru/yanlış cevap yoktur.

**Katılımcı:** ______________   **Sistem:** ☐ Eski (Moodle)  ☐ Yeni   **Tarih:** ______________   **Sıra:** ☐ İlk denediğim sistem ☐ İkinci denediğim sistem

1 = Kesinlikle katılmıyorum · 2 = Katılmıyorum · 3 = Ne katılıyorum ne katılmıyorum · 4 = Katılıyorum · 5 = Kesinlikle katılıyorum

| # | İfade | 1 | 2 | 3 | 4 | 5 |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | Bu sistemi sık sık kullanmak isterim. | | | | | |
| 2 | Bu sistemi gereksiz yere karmaşık buldum. | | | | | |
| 3 | Bu sistemi kullanmak kolaydı. | | | | | |
| 4 | Bu sistemi kullanabilmek için teknik bir kişinin desteğine ihtiyacım olacağını düşünüyorum. | | | | | |
| 5 | Bu sistemdeki farklı işlevlerin iyi bütünleştirildiğini düşünüyorum. | | | | | |
| 6 | Bu sistemde tutarsızlık olduğunu düşündüm. | | | | | |
| 7 | Çoğu insanın bu sistemi kullanmayı çok çabuk öğreneceğini düşünüyorum. | | | | | |
| 8 | Bu sistemi kullanmayı çok hantal (kullanışsız) buldum. | | | | | |
| 9 | Bu sistemi kullanırken kendimden çok eminim. | | | | | |
| 10 | Bu sistemi kullanmaya başlamadan önce çok fazla şey öğrenmem gerekti. | | | | | |

## Puanlama (facilitator/analiz aşamasında doldurulur, katılımcı doldurmaz)

Standart SUS puanlama formülü:

- **Tek numaralı sorular (1, 3, 5, 7, 9):** katkı = (verilen puan − 1)
- **Çift numaralı sorular (2, 4, 6, 8, 10):** katkı = (5 − verilen puan)
- **Toplam** = 10 maddenin katkılarının toplamı × 2,5 → bu bir katılımcının bir sistem için SUS puanıdır (**0-100 arası**).

Örnek: biri 4,2,5,2,4,2,5,2,4,2 puan verdiyse: tek maddeler (4-1)+(5-1)+(4-1)+(5-1)+(4-1)=3+4+3+4+3=17; çift maddeler (5-2)+(5-2)+(5-2)+(5-2)+(5-2)=3×5=15; toplam (17+15)×2,5=80.

- **Eşik (WBS-1 §6):** Sistem başına katılımcılar arası **ortalama SUS ≥ 68** (sektör ortalaması kabul edilen değer). Ham puanlar ve hesaplanan toplam [sus-sonuc-sablonu.csv](sus-sonuc-sablonu.csv)'a girilir (`sus_q1`…`sus_q10` katılımcının verdiği 1-5 puan, `sus_toplam` yukarıdaki formülle hesaplanan 0-100 puan).
