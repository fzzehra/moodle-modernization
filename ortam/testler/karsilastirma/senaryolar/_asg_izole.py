"""T-ASG-01 ve T-ASG-04'ün ortak yazma-güvenliği: ikisi de Moodle'a yazar (teslim kaydetmek; ödev kesim
tarihini değiştirmek). Çatının kuralına göre ("Eski sisteme dokunma kuralları", README.md) bu tür
senaryolar paylaşılan canlı Moodle'da değil, izole bir veritabanı kopyasında çalıştırılır. Bu modül
yanlışlıkla canlı `moodle` veritabanına yazmayı önleyen bir koruma ve izole kopyaya özgü SQL okuma/yazma
yardımcılarını içerir. `calistir.py`'nin `SENARYOLAR` sözlüğüne eklenmez; bu iki senaryo yalnızca
`izole_kopya_calistir.py` ile, `ASG_IZOLE_DB` ortam değişkeni ayarlıyken çalıştırılabilir.
"""
from __future__ import annotations

import os
import subprocess

from karsilastirma import MOODLE_DB_CONTAINER, Bekliyor

IZOLE_DB_ORTAM_DEGISKENI = 'ASG_IZOLE_DB'


def izole_db_adi() -> str:
    """Yalnızca ASG_IZOLE_DB ile açıkça onaylanmış izole kopyanın adını döndürür.

    Onay yoksa Bekliyor fırlatır: senaryo doğrudan `calistir.py` ile veya ASG_IZOLE_DB ayarlanmadan
    çalıştırılırsa canlı Moodle veritabanına yazmaz, yalnızca "Bekliyor" sonucu verir.
    """
    ad = os.environ.get(IZOLE_DB_ORTAM_DEGISKENI)
    if not ad or ad == 'moodle':
        raise Bekliyor(
            f'{IZOLE_DB_ORTAM_DEGISKENI} izole kopya adıyla ayarlanmadan bu senaryo çalıştırılamaz '
            '(yazma gerektirir; canlı "moodle" veritabanına izin verilmez).')
    return ad


def _psql_izole(sql: str) -> list[str]:
    """`-d <ad>` doğrudan verilir: karsilastirma._psql'nin aksine konteynerin kendi POSTGRES_DB ortam
    değişkenine (burada her zaman "moodle") bağlı kalınmaz — aksi halde izole kopya yerine sessizce
    canlı veritabanı okunur/yazılırdı."""
    ad = izole_db_adi()
    cikti = subprocess.run(
        ['docker', 'exec', '-i', MOODLE_DB_CONTAINER, 'psql', '-X', '-v', 'ON_ERROR_STOP=1', '-Aqt',
         '-U', 'moodle', '-d', ad],
        input=sql, capture_output=True, text=True, encoding='utf-8', timeout=60)
    if cikti.returncode != 0:
        raise RuntimeError(f'psql (izole {ad}) başarısız: {cikti.stderr.strip()[:300]}')
    return [s for s in cikti.stdout.splitlines() if s.strip()]


def izole_sql(sql: str) -> list[str]:
    """İzole kopyada salt okunur sorgu (BEGIN READ ONLY ... COMMIT)."""
    return _psql_izole(f'BEGIN READ ONLY;\n{sql.rstrip().rstrip(";")};\nCOMMIT;\n')


def izole_sql_yaz(sql: str) -> list[str]:
    """İzole kopyada yazma sorgusu. Yalnızca bu dosyadaki iki senaryo (T-ASG-01, T-ASG-04) kullanır;
    hedef veritabanı adı her çağrıda izole_db_adi() ile yeniden doğrulanır."""
    return _psql_izole(sql)
