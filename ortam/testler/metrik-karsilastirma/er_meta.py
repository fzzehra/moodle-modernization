"""SchemaSpy için mantıksal bağ (schemameta) dosyaları üretir.

eski: python -I er_meta.py eski <moodle-kökü> <tablo-listesi> <çıktı.xml> [--secili]
      Bağlar install.xml dosyalarındaki tek alanlı yabancı anahtar bildirimleridir. Tablo listesi, kurulu
      veritabanındaki tablo adlarıdır (m_ öneki olmadan, satır başına bir ad).
yeni: python -I er_meta.py yeni <çıktı.xml>
      Bağlar modüller arası kimlik alanlarıdır; veritabanında FK kısıtı yoktur. Alan adlarından elle eşlendi.
"""
import subprocess
import sys
import xml.etree.ElementTree as ET
from pathlib import Path
from xml.sax.saxutils import quoteattr as q

SECILI = """user role role_assignments role_capabilities capabilities context sessions
course course_categories course_sections course_modules modules enrol user_enrolments course_completions
assign assign_submission assign_grades assign_plugin_config assign_user_flags
assignsubmission_onlinetext assignsubmission_file
grade_items grade_categories grade_grades files files_reference repository_instances""".split()

KULLANICI = {
    "Submissions": ["LearnerId"], "SubmissionRules": ["LearnerId"],
    "adv_advisor_assignments": ["AdvisorUserId", "StudentUserId"], "adv_completed_courses": ["StudentUserId"],
    "adv_enrolment_requests": ["StudentUserId", "DecidedByUserId"], "auth_security_events": ["UserId"],
    "crs_enrolments": ["UserId", "EnrolledBy"], "domain_events": ["ActorUserId"], "file_draft": ["OwnerUserId"], "file_entry": ["OwnerUserId"],
    "grd_assignment_grades": ["LearnerId", "GraderId"], "grd_grades": ["LearnerId"],
    "ntf_notifications": ["RecipientUserId", "SenderUserId"],
}
DERS = {
    "Assignments": ["CourseId"], "adv_completed_courses": ["CourseId"], "adv_course_capacities": ["CourseId"],
    "adv_enrolment_requests": ["CourseId"], "adv_prerequisite_rules": ["CourseId", "RequiredCourseId"],
    "grd_categories": ["CourseId"], "grd_items": ["CourseId"],
    "ntf_notifications": ["CourseId"],
}


def eski_baglar(kok, tablolar):
    baglar = []
    dosyalar = subprocess.run(["git", "ls-files", "*db/install.xml"], cwd=kok, capture_output=True, text=True,
                              check=True).stdout.split()
    for dosya in dosyalar:
        for tablo in ET.parse(Path(kok) / dosya).getroot().iter("TABLE"):
            for a in tablo.iter("KEY"):
                if "foreign" in a.get("TYPE") and "," not in a.get("FIELDS"):
                    baglar.append((tablo.get("NAME"), a.get("FIELDS").strip(), a.get("REFTABLE"), a.get("REFFIELDS")))
    # install.xml'de anahtar olarak bildirilmeyen tek ek bağ (WBS-1 §4.2.2).
    baglar.append(("course", "category", "course_categories", "id"))
    return sorted({(f"m_{t}", a, f"m_{h}", k) for t, a, h, k in baglar if t in tablolar and h in tablolar})


def yeni_baglar():
    baglar = [(t, a, "AspNetUsers", "Id") for t, alanlar in KULLANICI.items() for a in alanlar]
    baglar += [(t, a, "crs_courses", "Id") for t, alanlar in DERS.items() for a in alanlar]
    baglar += [("Assignments", "SectionId", "crs_sections", "Id"),
               ("grd_items", "AssignmentId", "Assignments", "Id"),
               ("grd_assignment_grades", "AssignmentId", "Assignments", "Id"),
               ("ntf_notifications", "SourceEventId", "domain_events", "Id")]
    return sorted(baglar)


def yaz(yol, baglar):
    satirlar = ['<schemaMeta xmlns="http://schemaspy.org/xsd/6/schemameta" '
                'xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xsi:schemaLocation="'
                'http://schemaspy.org/xsd/6/schemameta https://schemaspy.org/xsd/6/schemameta.xsd"><tables>']
    for tablo in sorted({b[0] for b in baglar}):
        alanlar = {}
        for _, a, h, k in (b for b in baglar if b[0] == tablo):
            alanlar.setdefault(a, (h, k))
        satirlar.append(f"<table name={q(tablo)}>" + "".join(
            f"<column name={q(a)}><foreignKey table={q(h)} column={q(k)}/></column>"
            for a, (h, k) in alanlar.items()) + "</table>")
    satirlar.append("</tables></schemaMeta>")
    Path(yol).write_text("\n".join(satirlar) + "\n", encoding="utf-8")
    print(f"{yol}: {sum(s.count('<foreignKey') for s in satirlar)} bağ")


if sys.argv[1] == "eski":
    mevcut = set(Path(sys.argv[3]).read_text(encoding="utf-8").split())
    yaz(sys.argv[4], eski_baglar(sys.argv[2], mevcut & set(SECILI) if "--secili" in sys.argv else mevcut))
else:
    yaz(sys.argv[2], yeni_baglar())
