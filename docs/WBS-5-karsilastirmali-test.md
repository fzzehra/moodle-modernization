# WBS-5 Eski ve Yeni Sistemin Karşılaştırmalı Testi

Bu iş paketi eski Moodle'a (5.3.1, `cfe123f26fc7071981fe949cb16cd5a08a8234f1`) ve yeni sisteme aynı girdileri verir: normal kullanım, sınır değer, hatalı girdi ve yetkisiz işlem. Çıktı, veri değişikliği ve erişim kararı karşılaştırılır. Yeni işlevler (ADV, PLAN) kabul kriterleriyle test edilir. Kapsam ve sahipler WBS-4–7 iş bölümüne (01.12.2026) göredir. Bağımsız doğrulama için herkes başkasının yazdığı modülü test eder.

Herkes yalnızca kendi bölümünü düzenler. Test kimlikleri (T-AUTH-01 gibi) [WBS-1](WBS-1-analiz.md) test senaryolarından gelir ve değiştirilmez. Sonuçlar [izlenebilirlik.md](izlenebilirlik.md) içinde ilgili satırın "Yeni sonuç" sütununa da işlenir; K1–K3 oranları bu belgedeki sonuçlardan hesaplanır ([WBS-1 §6](WBS-1-analiz.md)).

## 1. Yöntem

Yöntem, [WBS-5 GRD karşılaştırmasında](wbs5-grd-karsilastirma.md) kullanılan yapıyı izler.

- **Revizyon ve ortam:** Her bölüm Moodle revizyonunu, yeni sistemin 40 karakterlik commit'ini, ortamı (izole veritabanı, Docker imajı vb.) ve ortak başlangıç verisini yazar. Eski Moodle veritabanına yalnızca okumak için bağlanılır; yazma gerektiren senaryolar izole kopyada çalıştırılır.
- **Senaryo türleri:** normal kullanım, sınır değer, hatalı girdi, yetkisiz işlem.
- **Karşılaştırılanlar:** çıktı (sayfa/yanıt içeriği), veri değişikliği (tablo durumu), erişim kararı (izin veya ret). HTTP kodlarının ve tablo yapılarının birebir aynı olması beklenmez; kullanıcı açısından sonuç karşılaştırılır.
- **Kanıt türleri:**
  - **Tarihsel:** daha önce kaydedilmiş koşu; yeni koşu sayılmaz.
  - **Yeni koşu:** bu karşılaştırma için çalıştırılan koşu; tarih ve revizyonla yazılır.
  - **Kaynak testi:** testin depoda bulunması; başarılı koşu kanıtı sayılmaz.
- **Durum:** Aynı (K sınıfında beklenen), Düzeldi (D sınıfında beklenen: eskide kalır, yenide geçer), Fark (bilinçli sadeleştirme ya da hata; açıklanır), Bekliyor.
- **Ortak çatı:** [Karşılaştırmalı test çatısı](../ortam/testler/karsilastirma/README.md) aynı senaryoyu iki sistemde çalıştırır, her denemeyi aynı alanlarla kaydeder ve aşağıdaki tablo satırını üretir. Örnek: [T-AUTH-02 kanıtı](../ortam/testler/karsilastirma/evidence/t-auth-02/tablo.md).

Her modül bölümündeki sonuç tablosu:

| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |

## 2. AUTH karşılaştırmalı testleri (Fatma Zehra)

T-AUTH-\*.

### 2.1 Revizyon ve ortam

_Doldurulacak._

### 2.2 Sonuçlar

| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |

### 2.3 Bulgular

_Doldurulacak._

## 3. CRS karşılaştırmalı testleri (Seray)

T-CRS-\*. Tek kayıt yöntemi sadeleştirmesinden doğan farklar bulgu olarak yazılır.

### 3.1 Revizyon ve ortam

_Doldurulacak._

### 3.2 Sonuçlar

| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |

### 3.3 Bulgular

_Doldurulacak._

## 4. ASG karşılaştırmalı testleri (İrem)

T-ASG-\*.

### 4.1 Revizyon ve ortam

_Doldurulacak._

### 4.2 Sonuçlar

| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |

### 4.3 Bulgular

_Doldurulacak._

## 5. GRD karşılaştırmalı testleri (Sinem)

T-GRD-\* ve GRD-FR-04. Ayrıntılı kayıt: [WBS-5 GRD eski–yeni karşılaştırması](wbs5-grd-karsilastirma.md).

### 5.1 Özet

_Doldurulacak._

## 6. FILE karşılaştırmalı testleri (Aslı Ceren)

T-FILE-\*.

### 6.1 Revizyon ve ortam

_Doldurulacak._

### 6.2 Sonuçlar

| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |

### 6.3 Bulgular

_Doldurulacak._

## 7. ADV kabul testleri (Sinem: ADV 1 · Fatma Zehra: ADV 2)

Yeni işlev; kabul kriterleri [WBS-1 §4.3](WBS-1-analiz.md) bölümündedir. ADV'nin K sınıfı gereksinimleri için Moodle self-enrolment ile karşılaştırmalı testler de bu bölümde yer alır.

| Gereksinim | Kabul kriteri | Senaryo | Sonuç ve kanıt | Durum |
| --- | --- | --- | --- | --- |

## 8. PLAN kabul testleri (İrem)

Yeni işlev; kabul kriterleri [WBS-1 §5](WBS-1-analiz.md) bölümündedir.

| Gereksinim | Kabul kriteri | Senaryo | Sonuç ve kanıt | Durum |
| --- | --- | --- | --- | --- |

## 9. Özet: K1–K3 (Fatma Zehra)

Oranlar yalnızca "Yeni koşu" sonuçlarından hesaplanır; tarihsel ve kaynak testi kanıtları ayrı gösterilir.

| Ölçüt | Kapsam | Geçen / toplam | Oran | Eşik (WBS-1 §6) | Not |
| --- | --- | --- | --- | --- | --- |
| K1 Davranışın korunması | K sınıfı gereksinimler | | | %100 | |
| K2 Hataların düzeltilmesi | D sınıfı gereksinimler | | | %100 | |
| K3 Hatalı girdiye dayanıklılık | 5xx yanıt ve yığın izi gösteren sayfa sayısı | | | 0 | |
