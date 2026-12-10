"""Kaynak ve hedef SQL çıktılarını (psql tablo biçimi) bağımsız olarak karşılaştırır: sayı, öğrenci-ders çifti ve tamamlama zamanı."""
import json, re, sys

def rows(path, header_start):
    lines = open(path, encoding='utf-8').read().splitlines()
    i = next(k for k, l in enumerate(lines) if l.strip().startswith(header_start))
    head = [h.strip() for h in lines[i].split('|')]
    out = []
    for l in lines[i + 2:]:
        if not l.strip() or re.match(r'^\(\d+ rows?\)$', l.strip()):
            break
        out.append(dict(zip(head, [c.strip() for c in l.split('|')])))
    return out

kaynak = rows(sys.argv[1], 'id | userid')
hedef = rows(sys.argv[2], 'Id | StudentUserId')
k = {(r['username'], r['shortname']): (int(r['id']), int(r['userid']), int(r['course']), int(r['timecompleted'])) for r in kaynak if int(r['timecompleted'] or 0) > 0}
h = {(r['UserName'], r['ShortName']): (int(r['Id']), int(r['StudentUserId']), int(r['CourseId']), int(r['epoch'])) for r in hedef}
sonuc = {
    'kaynak_tamamlanmis': len(k), 'hedef': len(h),
    'yalniz_kaynakta': sorted(map(list, k.keys() - h.keys())), 'yalniz_hedefte': sorted(map(list, h.keys() - k.keys())),
    'farkli': sorted([list(p) for p in k.keys() & h.keys() if k[p] != h[p]]),
    'cift_esit': sorted([list(p) for p in k.keys() & h.keys() if k[p] == h[p]]),
}
sonuc['sonuc'] = 'AYNI' if not (sonuc['yalniz_kaynakta'] or sonuc['yalniz_hedefte'] or sonuc['farkli']) and len(k) == len(h) else 'FARK'
print(json.dumps(sonuc, ensure_ascii=False, indent=2))
