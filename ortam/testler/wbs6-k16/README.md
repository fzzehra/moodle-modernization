# WBS-6 K16: proje geneli satır sayısı ve COCOMO II

`python ortam/testler/wbs6-k16/sloc_cocomo.py <revizyon>` verilen revizyonun `src/` ve `tests/` dosyalarını
(çalışma ağacından değil, git'ten) WBS-3 §3 kurallarıyla sayar ve COCOMO II Post-Architecture baştan yazma tahmini verir
(PM = 2,94 × KSLOC^E × EAF, E = 0,91 + 0,01 × ΣSF; bütün faktörler Nominal: ΣSF = 18,97, EAF = 1,0;
152 saat/kişi-ay; yalnız `src`). Testler:
`python -I -m unittest discover -s ortam/testler/wbs6-k16 -t ortam/testler/wbs6-k16`.
Kanıt: `evidence/sloc-47a4105.json` (WBS-3 ile karşılaştırma), `evidence/sloc-558a2ff.json` (ölçülen main).
