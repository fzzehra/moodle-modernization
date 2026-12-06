# WBS-6 K15 kod büyüklüğü ölçümü (Seray, 06.12.2026)

- **Revizyonlar:** yeni sistem `fd142c75130894e16f28dfcce469616854a6b2aa`; eski Moodle `cfe123f26fc7071981fe949cb16cd5a08a8234f1` (github.com/moodle/moodle, sığ çekim).
- **Araç:** cloc 1.98, [quality/scripts/scope.py](../../../quality/scripts/scope.py) (`--by-file --skip-uniqueness`). Kapsam [modern.scope](../../../quality/scope/modern.scope) ve [legacy.scope](../../../quality/scope/legacy.scope) (Kapsam A) değiştirilmeden kullanıldı.
- **Komut:**
  ```bash
  python -I quality/scripts/scope.py list --scope quality/scope/modern.scope --root . --out yeni.txt
  python -I quality/scripts/scope.py cloc --list yeni.txt --root . --out-dir yeni
  python -I quality/scripts/scope.py list --scope quality/scope/legacy.scope --root <moodle> --out eski.txt
  python -I quality/scripts/scope.py cloc --list eski.txt --root <moodle> --out-dir eski
  python -I ortam/testler/wbs6-k15/modul_dagilimi.py yeni/cloc-by-file.json modern
  python -I ortam/testler/wbs6-k15/modul_dagilimi.py eski/cloc-by-file.json legacy
  ```
- **Çıktılar:** [yeni özet](evidence/yeni-cloc-summary.json), [eski özet](evidence/eski-cloc-summary.json), [modül dağılımı](evidence/modul-dagilimi.txt), dosya listeleri ([yeni](evidence/yeni-dosyalar.txt), [eski](evidence/eski-dosyalar.txt)).
