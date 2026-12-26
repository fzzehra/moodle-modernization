# Metrik tablosu ve ER şemaları: ölçüm kaydı (Seray, eski sistem 24.12.2026, yeni sistem 26.12.2026)

- **Revizyonlar:** yeni `5054f4b`; sınıf, karmaşıklık, tablo ve ER değerleri `b54788c19ab72aef9fe77a57520408304f65aa88` ile aynı (ilk ölçüm 24.12.2026, `fb4260a`); eski Moodle `cfe123f26fc7071981fe949cb16cd5a08a8234f1`.
- **Araçlar:** cloc 1.98, lizard 1.26.2, SchemaSpy 7.0.2, Graphviz 2.43.0, PostgreSQL 17 (Docker), PHP 8.3.6, .NET SDK 10.0.116. Bulutta koşuldu.
- **Veritabanları:** boş `postgres:17` kabında iki ayrı veritabanı. Moodle `admin/cli/install_database.php` ile (`m_` öneki), yeni sistem `Database__Initialize=true` ile Api'nin kendi migration'larından kuruldu. Örnek veri yok, bu yüzden şemalardaki satır sayıları anlamlı değildir.
- **Tablo sayısı:** Moodle `information_schema`'da 499. `install.xml` dosyalarında 501 tablo var; fark, iki test fikstürüdür. Yeni sistemde 38, `__EFMigrationsHistory` hariç 37.

- **k6:** yeni sistemin NTF sonrası p95 ölçümü ayrı kayıttadır: [k6/README.md](k6/README.md).
- **Eski ve yeni sistem, aynı makinede (27.12.2026):** k6, Lighthouse ve ekran görüntüleri: [ayni-makine/README.md](ayni-makine/README.md).
- **Güncel SonarCloud değerleri (`10ae253`):** [sonar/NOT.md](sonar/NOT.md).

## Komutlar

```bash
# Kapsam ve cloc (quality/README.md ile aynı)
python -I quality/scripts/scope.py list --scope quality/scope/modern.scope --root . --out yeni.txt
python -I quality/scripts/scope.py cloc --list yeni.txt --root . --out-dir yeni
python -I quality/scripts/scope.py list --scope quality/scope/legacy.scope --root <moodle> --out eski.txt
python -I quality/scripts/scope.py cloc --list eski.txt --root <moodle> --out-dir eski
cloc --vcs=git --json <moodle>   # bütün depo; yeni sistemde src ve tests ayrı ayrı (git archive çıktısında)

# Karmaşıklık: her deponun kökünde
lizard -l csharp -l javascript --csv -f yeni.txt > yeni-lizard.csv
lizard -l php -l javascript --csv -f eski.txt > eski-lizard.csv
python -I sayim.py <repo> yeni.txt yeni-lizard.csv
python -I sayim.py <moodle> eski.txt eski-lizard.csv
grep '\.php$' eski.txt > eski-php.txt && php sinif.php <moodle> eski-php.txt

# ER: <tablolar>, kurulu Moodle'daki tablo adları (m_ öneksiz)
python -I er_meta.py eski <moodle> <tablolar> meta-eski.xml --secili   # --secili olmadan 499 tablo
python -I er_meta.py yeni meta-yeni.xml
java -jar schemaspy.jar -t pgsql11 -dp postgresql.jar -host 127.0.0.1 -port <port> -db <db> -u <kullanıcı> -p <parola> \
  -s public -imageformat svg [-meta meta.xml] [-i "<seçili tablolar>"] [-I "__EFMigrationsHistory"] -o <çıktı>
python -I svg_gom.py <çıktı>/diagrams/summary/relationships.real.large.svg docs/er/<ad>.svg
```

- **Çıktılar:** [eski sayım](evidence/eski-sayim.json), [yeni sayım](evidence/yeni-sayim.json), [eski cloc](evidence/eski-cloc-summary.json), [yeni cloc](evidence/yeni-cloc-summary.json), [ER görselleri](../../../docs/er/). SchemaSpy'ın gezilebilir HTML siteleri büyük olduğu için depoya konmadı.
- **Bağ sayıları:** eski seçili 38, eski tamamı 623 (tek alanlı bildirimler); yeni fiziksel 19 kısıt, ek mantıksal 31 bağ.
