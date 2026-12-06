# Ceren son görev ve kalite denetimi

[Görevlerin tamamı](../../../docs/asli-ceren-gorev-denetimi.md),[gerçek9HTTP/FILE test kaydı](quality-validation.json),[kaynak kapasitesi](performance-capacity-review.json),[teslim denetimi](delivery-validation.json).

```sh
python3 -B ortam/testler/asli-ceren-son-denetim/verify.py
dotnet test tests/Moodle.IntegrationTests -c Release --filter 'FullyQualifiedName~FileCrossProcessTests|FullyQualifiedName~ErrorBodyTests'
dotnet build tests/Moodle.E2eFixtures -c Release
```

Docker/PostgreSQL ve .NET10 gerekir. Kaynak hashleri son9/9gerçek koşunun koduna bağlıdır; Namespace/IPtal-token değişikliği UI özelliği eklemez. E2Ehelperbuild0warning/0error;tarayıcı ölçümü gibi sayılmadı. Test TRX/özel loglar ignored coverage'da korunur. Önceki layout kaydı ayrı özel kopyadır. Diğer ekip bölümleri bayt eşit kontrol edilir;başka bölümlerdeki2eski TestResults bağlantısı JSONda ayrı raporlanır,değiştirilmez. Sonar global eşik/exclusion/suppress değişmedi.

50VU yeni koşu yok:aynı8CPUhostta son6CPUkalibrasyonu yetersizdi;geçersiz tekrarla kabul aranmadı. 1209694 sonuçları yeni main ölçümü olarak sunulmaz. WBS4'ün gerçek tam kaynak kabulü #105'te açık;bu kalite teslimi onu kapatmaz. İnsan/aktifYZ eforu ölçülmedi.
