"""K15: cloc dosya bazlı çıktısını (quality/scripts/scope.py cloc → cloc-by-file.json) modüllere dağıtır.

Kullanım: python -I ortam/testler/wbs6-k15/modul_dagilimi.py <cloc-by-file.json> modern|legacy
Eski Moodle'da modül, quality/scope/legacy.scope'taki bölüm başlıklarına göre yoldan belirlenir. Yeni sistemde
yol ve dosya adındaki anahtar sözcüğe göre belirlenir; ADV, PLAN ve WBS-4 aktarım aracı eski sistemde karşılığı
olmadığı için ayrı satırdır. Yeni sistem sınıflaması yaklaşıktır (dosya adına göre).
"""
import json,sys,re,collections
d=json.load(open(sys.argv[1])); kind=sys.argv[2]
c=collections.Counter(); n=collections.Counter()
def mod(p):
    l=p.lower()
    if kind=='legacy':
        if re.search(r'public/(login|auth/manual|lib/accesslib|lib/sessionlib|lib/classes/session)',l): return 'AUTH'
        if re.search(r'public/(course|enrol)|enrollib',l): return 'CRS'
        if 'mod/assign' in l: return 'ASG'
        if 'grade' in l: return 'GRD'
        return 'FILE'
    if re.search(r'/advising/|/adv[a-z]|/planning/|/plan/|plan[a-z]*\.razor|plan-api|advisorplan|/migration/|moodle\.migration/',l): return 'Yeni(ADV/PLAN/aktarim)'
    for k,v in [('cours','CRS'),('crs','CRS'),('enrol','CRS'),('assign','ASG'),('asg','ASG'),('grad','GRD'),('grd','GRD'),('file','FILE'),('auth','AUTH'),('identity','AUTH'),('login','AUTH'),('user','AUTH'),('role','AUTH')]:
        if k in l: return v
    return 'Ortak'
for p,v in d.items():
    if p in('header','SUM'):continue
    m=mod(p); c[m]+=v['code']; n[m]+=1
for m in sorted(c): print(m,n[m],c[m])
print('TOPLAM',sum(n.values()),sum(c.values()))
