"""Run with python scripts/feature_matrix.py to rebuild the offline dashboard."""
import argparse
import csv
import os
from html import escape
from pathlib import Path, PurePosixPath
from urllib.parse import quote, unquote, urlsplit

DOCS = Path(__file__).resolve().parents[1] / "docs"
TEMPLATE = "ozellik-eslestirme-matrisi.csv"
OUTPUT = "ozellik-eslestirme-paneli.html"


def evidence(value, blob=None):
    """Allow web URLs and repository files, never executable URL schemes."""
    value = value.strip()
    if not value or "\\" in value or any(ord(c) < 32 for c in value):
        return "—"
    try:
        url = urlsplit(value)
        if url.scheme:
            if url.scheme.lower() not in ("https", "http") or not url.hostname:
                return "—"
        else:
            path = unquote(url.path)
            if (url.netloc or not path or path.startswith("/") or ":" in path
                    or "\\" in path or "\x00" in path):
                return "—"
            target = (DOCS / PurePosixPath(path)).resolve()
            if not target.is_relative_to(DOCS.parent) or not target.is_file():
                return "Kanıt bulunamadı"
            if blob:
                repo_path = quote(target.relative_to(DOCS.parent).as_posix())
                value = f"{blob}/{repo_path}" + url._replace(path="").geturl()
    except (ValueError, OSError):
        return "—"
    return f'<a href="{escape(value)}" target="_blank" rel="noopener noreferrer">Kanıt ↗</a>'


def read_csv(path):
    try:
        with path.open(encoding="utf-8-sig", newline="") as stream:
            reader = csv.reader(stream, strict=True)
            for row in reader:
                yield reader.line_num, row
    except (csv.Error, UnicodeError) as error:
        raise ValueError(f"{path.name} satır {max(1, reader.line_num)}: CSV okunamadı ({error})") from error


def rows():
    _, header = next(read_csv(DOCS / TEMPLATE), (0, []))
    if len(header) != 11:
        raise ValueError(f"{TEMPLATE}: şablonda 11 sütun bekleniyor")
    for path in sorted(DOCS.glob("ozellik-eslestirme-*.csv")):
        if path.name == TEMPLATE:
            continue
        reader = read_csv(path)
        if next(reader, (0, []))[1] != header:
            raise ValueError(f"{path.name} satır 1: başlıklar {TEMPLATE} ile eşleşmiyor")
        for line, row in reader:
            if not row:
                continue
            if len(row) != len(header):
                raise ValueError(f"{path.name} satır {line}: 11 sütun bekleniyor, {len(row)} bulundu")
            for i in (0, 1, 7, 8):
                if not row[i].strip():
                    raise ValueError(f"{path.name} satır {line}: {header[i]} boş olamaz")
            yield [cell.strip() for cell in row]


def ci_reports(repo):
    run_id = os.getenv("GITHUB_RUN_ID", "")
    if not run_id.isascii() or not run_id.isdecimal() or urlsplit(repo).scheme != "https":
        return "", ""
    run = f"{repo}/actions/runs/{run_id}"

    def link(url, label):
        return f'<a href="{escape(url)}" target="_blank" rel="noopener noreferrer">{label} ↗</a>'

    links = [link(run, f"CI koşusu #{run_id}")]
    for key, label in (("ALLURE", "Allure"), ("PLAYWRIGHT", "Playwright")):
        artifact = os.getenv(f"{key}_ARTIFACT_ID", "")
        if artifact.isascii() and artifact.isdecimal():
            links.append(link(f"{run}/artifacts/{artifact}", f"{label} raporunu indir"))
    panel = f"""<article aria-label="CI raporları">
<nav>{" · ".join(links)}</nav>
<small>Rapor arşivini çıkarıp Allure için index.html, Playwright için report/index.html dosyasını açın.
İlgili testi tablodaki ad veya senaryo koduyla arayın. Her satır bu koşuda çalışmış olmayabilir.</small>
<small>İndirme için GitHub oturumu ve depo okuma izni gerekir. Saklama süresi dolan veya silinen
arşivlere erişilemez. Yüklenmeyen raporlar için koşu ayrıntılarına bakın.</small>
</article>"""
    return panel, link(run, "CI koşusu")


def render(row, blob=None, run_link=""):
    module, code, old, new, test, before, after, kind, status, reason = map(escape, row[:10])
    return f"""<tr>
<td><b>{code}</b><small>{module}</small><span class="tag">{kind}</span></td>
<td><div>{old}</div><small>{before}</small></td>
<td><div>{new}</div><small>{after}</small></td>
<td><strong>{status}</strong><div>{test}</div>{evidence(row[10], blob)}{(" · " + run_link) if run_link else ""}</td>
<td>{reason}</td>
</tr>"""


PAGE = """<!doctype html>
<html lang="tr"><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>Özellik eşleştirme · Moodle</title>
<style>
*{box-sizing:border-box}body{margin:0;background:#f4f6f8;color:#162d3b;font:15px/1.48 system-ui,sans-serif}
main,header>div{width:min(96%,1480px);margin:auto;padding:22px 12px}
header{background:#102d3b;color:white;border-bottom:4px solid #41ceb3}
header>div,form,.charts,.totals{display:flex;align-items:center;gap:16px;flex-wrap:wrap}
header>div{justify-content:space-between;padding-block:28px}
h1,h2,p{margin:0}h1{font-size:clamp(23px,3vw,34px);letter-spacing:-.03em}
header p{color:#85e4d1;font-size:12px;letter-spacing:.14em;font-weight:700}
.totals{gap:28px;color:#c7d8df}.totals b{display:block;color:white;font-size:32px;line-height:1.2}
form{align-items:end;gap:12px}label{flex:1;min-width:155px;font-size:13px;font-weight:600}
label:first-child{flex:2;min-width:min(100%,280px)}
input,select,button{background:white;color:inherit;border:1px solid #becbd2;border-radius:7px;
width:100%;height:42px;margin-top:5px;padding:0 10px;font:14px system-ui}
button{cursor:pointer;width:auto;background:#146759;color:white;border:none;padding:0 18px}
button:hover{background:#104b43}.charts{margin:20px 0;align-items:stretch}
article,.table{background:white;border:1px solid #dbe3e7;border-radius:12px}
article{flex:1;min-width:min(100%,380px);padding:16px 20px}
h2{font-size:16px;margin-bottom:10px}.bar{display:grid;grid-template-columns:155px 1fr 32px;align-items:center;
gap:8px;font-size:13px;min-height:25px;overflow-wrap:anywhere}
.bar b{text-align:right}.track{background:#edf1f4;border-radius:8px;overflow:hidden}
i{display:block;height:8px;background:var(--tone,#297c91)}
.table{overflow:auto;max-height:72vh}table{border-collapse:separate;border-spacing:0;width:100%;
min-width:1040px;table-layout:fixed;text-align:left;font-size:14px;overflow-wrap:anywhere}
th,td{vertical-align:top;padding:15px 16px;border-bottom:1px solid #e4eaed}
th{position:sticky;top:0;background:#e6edf1;font-size:13px;z-index:1}
th:first-child{width:17%}th:nth-child(2),th:nth-child(3){width:20%}th:nth-child(4){width:21%}
tr:hover td{background:#f4faf9}td:nth-child(3){background:#f5fbf9}
small,.tag{display:block;margin-top:7px;font-size:12px;color:#526475}
.tag{display:inline-block;border-radius:5px;padding:3px 6px;background:#ecf0f4;color:#254459}
strong{display:block;color:var(--tone,#116756);margin-bottom:6px}
a{display:inline-block;color:#156294;margin-top:8px;font-weight:600}
#empty{padding:24px;text-align:center}footer{color:#526475;font-size:13px;margin:12px 0}
</style>
<header><div><section><p>MOODLE · MODERNİZASYON</p><h1>Özellik eşleştirme</h1>__COMMIT__</section>
<div class="totals" aria-live="polite"><div><b id="requirements"></b>gereksinim</div>
<div><b id="scenarios"></b>senaryo</div></div></div></header>
<main>__REPORTS__
<form id="filters">
<label>Ara<input id="search" type="search" placeholder="Gereksinim ID, işlev veya test adı"></label>
<label>Modül<select id="module"></select></label>
<label>Sınıflandırma<select id="kind"></select></label>
<label>Doğrulama durumu<select id="status"></select></label>
<button type="reset">Filtreleri temizle</button>
</form>
<div class="charts">
<article><h2>Sınıflandırma · senaryo</h2><div id="classes"></div></article>
<article><h2>Doğrulama durumu · senaryo</h2><div id="states"></div></article>
</div>
<div class="table" tabindex="0" aria-label="Senaryo karşılaştırması">
<table><thead><tr><th>Gereksinim</th><th>Eski Moodle</th><th>Yeni sistem</th>
<th>Doğrulama ve kanıt</th><th>Fark ve gerekçesi</th></tr></thead>
<tbody>__ROWS__</tbody></table>
<p id="empty" hidden>Filtrelerle eşleşen senaryo yok.</p></div>
<footer>Her satır bir senaryodur. Gereksinimler modül ve ID’ye göre tekil sayılır.
İşlevlerin altında ilgili sistemin test sonucu yer alır.</footer>
</main>
<script>
const byId = id => document.getElementById(id);
const normalize = s => s.toLocaleLowerCase('tr').replaceAll('ı','i').normalize('NFC');
const colors = new Map([['açık','#bc3544'],['kısmi','#a65b00'],['kapsam dışı','#59677a'],
  ['doğrulandı','#117666'],['fark doğrulandı','#7254ac'],['yeni sistem doğrulandı','#265ca3']]);
const records = Array.from(document.querySelectorAll('tbody tr'), row => {
  const text = selector => row.querySelector(selector).textContent;
  const status = text('strong');
  row.style.setProperty('--tone',colors.get(status) || '#16647b');
  return {row, module:text('small'), code:text('b'), kind:text('.tag'), status,
    search:normalize([text('b'), ...Array.from(row.querySelectorAll('td div'), x=>x.textContent)].join(' '))};
});
const fields = ['module','kind','status'];
const options = {};
for (const key of fields) {
  options[key] = [...new Set(records.map(r=>r[key]))].sort((a,b)=>a.localeCompare(b,'tr'));
  byId(key).add(new Option('Tümü',''));
  for (const value of options[key]) byId(key).add(new Option(value,value));
}
function chart(id,key,visible) {
  const panel = byId(id);
  panel.replaceChildren();
  const counts = new Map();
  for (const r of visible) counts.set(r[key], (counts.get(r[key]) || 0)+1);
  for (const value of options[key]) {
    const n = counts.get(value) || 0;
    const line = document.createElement('div');
    line.className = 'bar';
    const label = document.createElement('span');
    label.textContent = value;
    const track = document.createElement('div');
    track.className = 'track';
    const fill = document.createElement('i');
    fill.style.width = (100*n / (visible.length || 1))+'%';
    fill.style.backgroundColor = colors.get(value) || '#297c91';
    track.append(fill);
    const count = document.createElement('b');
    count.textContent = n;
    line.append(label,track,count);
    panel.append(line);
  }
}
function update() {
  const query = normalize(byId('search').value.trim());
  const visible = records.filter(r => {
    r.row.hidden = !r.search.includes(query) || fields.some(k=>byId(k).value && r[k]!==byId(k).value);
    return !r.row.hidden;
  });
  byId('requirements').textContent = new Set(visible.map(r=>JSON.stringify([r.module,r.code]))).size;
  byId('scenarios').textContent = visible.length;
  byId('empty').hidden = visible.length > 0;
  chart('classes','kind',visible);
  chart('states','status',visible);
  document.querySelector('.table').scrollTop = 0;
}
byId('filters').addEventListener('input',update);
byId('filters').addEventListener('reset',event=>{
  event.preventDefault();
  for (const key of [...fields,'search']) byId(key).value = '';
  update();
});
byId('filters').addEventListener('submit',e=>e.preventDefault());
update();
</script></html>
"""


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--github", action="store_true", help="Pin evidence to the GitHub Actions checkout")
    args = parser.parse_args()
    blob = None
    commit = ""
    reports = run_link = ""
    if args.github:
        sha = os.environ["GITHUB_SHA"]
        repo = f"{os.environ['GITHUB_SERVER_URL']}/{os.environ['GITHUB_REPOSITORY']}"
        blob = f"{repo}/blob/{sha}"
        reports, run_link = ci_reports(repo)
        commit = f'<div style="overflow-wrap:anywhere">Commit <code>{escape(sha)}</code></div>'
    try:
        content = "\n".join(render(row, blob, run_link) for row in rows())
    except (ValueError, OSError) as error:
        parser.error(str(error))
    if not content:
        parser.error("Modül CSV dosyalarında senaryo bulunamadı")
    output = DOCS / OUTPUT
    page = PAGE.replace("__REPORTS__", reports)
    output.write_text(page.replace("__COMMIT__", commit).replace("__ROWS__", content), encoding="utf-8")
    print(output)


if __name__ == "__main__":
    main()
