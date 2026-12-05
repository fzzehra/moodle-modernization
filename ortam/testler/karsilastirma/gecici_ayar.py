"""Yerel test Moodle'ında geçici ön koşul kurar, tek senaryoyu koşar ve finally içinde geri alıp okuyarak doğrular.

    python -I ortam/testler/karsilastirma/gecici_ayar.py site-ayari lockoutthreshold 3 --senaryo T-AUTH-06
    python -I ortam/testler/karsilastirma/gecici_ayar.py config-debug --senaryo T-AUTH-10

site-ayari: Moodle `admin` hesabıyla web arayüzünden en küçük kaydetme isteği (`admin/settings.php`,
`action=save-settings`, yalnızca hedef `s__<ad>` alanı). Tüm m_config önce ve sonra salt okunur karşılaştırılır.
config-debug: config.php bayt kipinde okunur, tam yedeği depo dışında tutulur, yalnızca `$CFG->debug` ve
`$CFG->debugdisplay` satırları 0 yapılır; koşudan sonra özgün baytlar geri yazılır ve bayt bayt karşılaştırılır.
Moodle veritabanına doğrudan yazılmaz. Ayrıntı: README "Eski sisteme dokunma kuralları".
"""
from __future__ import annotations

import argparse
import importlib
import json
import os
import re
import subprocess
import sys
from pathlib import Path
from urllib.parse import urlencode
from urllib.request import Request

sys.path.insert(0, str(Path(__file__).resolve().parent))  # -I bayrağı betik klasörünü sys.path'e eklemez.

import karsilastirma as k  # noqa: E402
from calistir import SENARYOLAR  # noqa: E402

CONFIG_PHP = '/var/www/html/config.php'
AYAR_BOLUMU = {'lockoutthreshold': 'sitepolicies'}  # izin verilen ayarlar ve admin/settings.php bölümleri
_AD = re.compile(r'^[a-z0-9_]+$')
_DEBUG = re.compile(rb'^([ \t]*\$CFG->debug[ \t]*=)[^;\r\n]*;[^\r\n]*', re.M)
_DEBUGDISPLAY = re.compile(rb'^([ \t]*\$CFG->debugdisplay[ \t]*=)[^;\r\n]*;[^\r\n]*', re.M)
_ORTAM = {**os.environ, 'MSYS_NO_PATHCONV': '1'}


def yedek_dizini() -> Path:
    """Depo ve webroot dışı, yalnızca kullanıcının okuyabildiği yedek dizini."""
    dizin = Path.home() / 'moodle-lab' / 'yedek'
    dizin.mkdir(parents=True, exist_ok=True)
    if k.REPO in dizin.resolve().parents:
        raise SystemExit('Yedek dizini depo içinde olamaz')
    return dizin


def _gizli_yaz(yol: Path, veri: bytes) -> None:
    yol.write_bytes(veri)
    os.chmod(yol, 0o600)


# ---------------------------------------------------------------- site ayarı

def m_config() -> dict[str, str]:
    """Tüm m_config, değerler onaltılık (çok satırlı değerler bozulmasın). Yalnızca bellekte tutulur."""
    satir = k.moodle_sql("SELECT name || chr(9) || encode(convert_to(coalesce(value, ''), 'UTF8'), 'hex') "
                         'FROM m_config ORDER BY name')
    return dict(s.split('\t', 1) if '\t' in s else (s, '') for s in satir)


def m_config_farki(once: dict[str, str], sonra: dict[str, str]) -> list[str]:
    return sorted(ad for ad in once.keys() | sonra.keys() if once.get(ad) != sonra.get(ad))


def _deger(anlik: dict[str, str], ad: str) -> str | None:
    return bytes.fromhex(anlik[ad]).decode('utf-8') if ad in anlik else None


def ayar_gonder(admin: k.MoodleIstemci, ad: str, deger: str) -> int:
    """admin/settings.php'ye yalnızca hedef ayarı içeren kaydetme isteği (settings.php:57, adminlib.php:917)."""
    bolum = AYAR_BOLUMU[ad]
    sayfa = f'/admin/settings.php?section={bolum}'
    veri = urlencode({'section': bolum, 'action': 'save-settings', 'sesskey': admin.sesskey(sayfa),
                      'return': '', f's__{ad}': deger}).encode()
    return admin._ac(Request(k.MOODLE_URL + '/admin/settings.php', data=veri), takip=True).kod


def site_ayari(ad: str, deger: str, kos) -> tuple[dict, object]:
    if ad not in AYAR_BOLUMU or not _AD.match(ad):
        raise SystemExit(f'Desteklenmeyen ayar: {ad}')
    kayit: dict = {'tür': 'site ayarı', 'ad': ad, 'geçici': deger, 'yöntem': 'admin web arayüzü, admin/settings.php '
                   f'section={AYAR_BOLUMU[ad]}, yalnızca s__{ad}', 'zaman_utc': {'başlangıç': k.simdi()}}
    ilk = m_config()
    ozgun = _deger(ilk, ad)
    kayit['önce'] = ozgun
    if ozgun is None:
        raise SystemExit(f'm_config içinde {ad} yok')
    admin = k.Baglam(k.kimlik_bilgileri()).moodle('admin')
    sonuc = None
    try:
        kayit['kaydetme_http'] = ayar_gonder(admin, ad, deger)
        ara = m_config()
        kayit['değişiklik_sonrası'] = _deger(ara, ad)
        diger = [a for a in m_config_farki(ilk, ara) if a != ad]
        kayit['diğer_fark_adları'] = diger
        if diger:
            yol = yedek_dizini() / f'm_config-onceki-{k.simdi().replace(":", "")}.json'
            _gizli_yaz(yol, json.dumps({a: _deger(ilk, a) for a in diger}, ensure_ascii=False).encode('utf-8'))
            raise RuntimeError(f'Hedef dışı ayar değişti: {diger}; eski değerler depo dışı yedekte')
        if kayit['değişiklik_sonrası'] != deger:
            raise RuntimeError(f'{ad} kaydedilmedi: {kayit["değişiklik_sonrası"]!r}')
        kayit['zaman_utc']['senaryo'] = k.simdi()
        sonuc = kos()
    finally:
        kayit['geri_alma_http'] = ayar_gonder(admin, ad, ozgun)
        son = m_config()
        kayit['sonra'] = _deger(son, ad)
        kayit['geri_alma_farkı'] = m_config_farki(ilk, son)
        kayit['geri_alındı'] = not kayit['geri_alma_farkı']
        kayit['zaman_utc']['bitiş'] = k.simdi()
        if not kayit['geri_alındı']:
            print(json.dumps(kayit, ensure_ascii=False, indent=1))
            raise RuntimeError(f'm_config özgün hâline dönmedi: {kayit["geri_alma_farkı"]}')
    return kayit, sonuc


# ---------------------------------------------------------------- config.php debug

def debug_kapat(icerik: bytes) -> bytes:
    """Yalnızca $CFG->debug ve $CFG->debugdisplay satırlarını `= 0;` yapar; satır sonları ve diğer baytlar korunur."""
    for desen in (_DEBUG, _DEBUGDISPLAY):
        if len(desen.findall(icerik)) != 1:
            raise ValueError(f'config.php içinde tek bir {desen.pattern!r} satırı bekleniyordu')
        icerik = desen.sub(rb'\1 0;', icerik)
    return icerik


def debug_satirlari(icerik: bytes) -> list[str]:
    return [m.group(0).decode('utf-8').strip() for d in (_DEBUG, _DEBUGDISPLAY) for m in d.finditer(icerik)]


def config_oku() -> bytes:
    cikti = subprocess.run(['docker', 'exec', k.MOODLE_WEB_CONTAINER, 'cat', CONFIG_PHP],
                           capture_output=True, timeout=60, env=_ORTAM)
    if cikti.returncode != 0 or not cikti.stdout:
        raise RuntimeError('config.php okunamadı')
    return cikti.stdout


def config_yaz(icerik: bytes) -> None:
    """Var olan dosyaya `cat >` ile yazar: inode, sahip ve izinler korunur."""
    cikti = subprocess.run(['docker', 'exec', '-i', k.MOODLE_WEB_CONTAINER, 'sh', '-c', f'cat > {CONFIG_PHP}'],
                           input=icerik, capture_output=True, timeout=60, env=_ORTAM)
    if cikti.returncode != 0:
        raise RuntimeError('config.php yazılamadı')


def config_debug(kos) -> tuple[dict, object]:
    kayit: dict = {'tür': 'config.php', 'yöntem': 'yalnızca $CFG->debug ve $CFG->debugdisplay satırları',
                   'zaman_utc': {'başlangıç': k.simdi()}}
    ozgun = config_oku()
    _gizli_yaz(yedek_dizini() / f'config.php.{k.simdi().replace(":", "")}', ozgun)
    gecici = debug_kapat(ozgun)
    kayit['önce'] = debug_satirlari(ozgun)
    kayit['geçici'] = debug_satirlari(gecici)
    sonuc = None
    try:
        config_yaz(gecici)
        if config_oku() != gecici:
            raise RuntimeError('Geçici config.php doğrulanamadı')
        kayit['geçerli_debug'] = k.moodle_debug()
        kayit['zaman_utc']['senaryo'] = k.simdi()
        sonuc = kos()
    finally:
        config_yaz(ozgun)
        son = config_oku()
        kayit['sonra'] = debug_satirlari(son)
        kayit['geri_alındı'] = son == ozgun  # bayt bayt; özet kayda yazılmaz
        kayit['sonra_geçerli_debug'] = k.moodle_debug()
        kayit['zaman_utc']['bitiş'] = k.simdi()
        if not kayit['geri_alındı']:
            raise RuntimeError('config.php özgün baytlarına dönmedi; depo dışı yedekten geri yükleyin')
    return kayit, sonuc


# ---------------------------------------------------------------- komut

def main() -> int:
    ap = argparse.ArgumentParser()
    alt = ap.add_subparsers(dest='komut', required=True)
    s = alt.add_parser('site-ayari')
    s.add_argument('ad')
    s.add_argument('deger')
    alt.add_parser('config-debug')
    for p in (s, alt.choices['config-debug']):
        p.add_argument('--senaryo', required=True, choices=sorted(SENARYOLAR))
        p.add_argument('--cikti', help='Depo dışındaki çıktı üst dizini')
        p.add_argument('--derlendi', action='store_true')
    arg = ap.parse_args()
    sys.stdout.reconfigure(encoding='utf-8')
    dizin = k.cikti_dizini(arg.cikti)
    senaryo = importlib.import_module(SENARYOLAR[arg.senaryo]).SENARYO

    def kos():
        return k.calistir(senaryo, k.Baglam(k.kimlik_bilgileri()))

    if arg.komut == 'site-ayari':
        kayit, sonuc = site_ayari(arg.ad, arg.deger, kos)
    else:
        kayit, sonuc = config_debug(kos)
        moodle_ret = [g for g in sonuc['moodle'] if g['tür'] == 'ret']
        if any(g.get('yığın_izi') for g in moodle_ret):
            kayit['uyarı'] = 'debug değişikliği etkisiz görünüyor (ret sayfasında yığın izi var); kanıt olarak kullanmayın'
    (dizin / 'kayit.json').write_text(json.dumps({'ortam': k.ortam(arg.derlendi), 'senaryolar': [sonuc]},
                                                 ensure_ascii=False, indent=1), encoding='utf-8')
    (dizin / 'tablo.md').write_text(k.tablo([sonuc]), encoding='utf-8')
    (dizin / 'gecici_ayar.json').write_text(json.dumps(kayit, ensure_ascii=False, indent=1), encoding='utf-8')
    print(f'Çıktı: {dizin}')
    print(json.dumps(kayit, ensure_ascii=False, indent=1))
    print(f"{sonuc['kimlik']}: {sonuc['durum']} (beklenen: {sonuc['beklenen_durum'] or '—'}) {sonuc['açıklama']}")
    return 0 if kayit['geri_alındı'] and 'uyarı' not in kayit else 1


if __name__ == '__main__':
    sys.exit(main())
