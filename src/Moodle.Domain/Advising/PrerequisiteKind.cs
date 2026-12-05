namespace Moodle.Domain.Advising;

/// <summary>
/// ADV ön şart türü (WBS-1 §4.3, §5.4). Yalnızca <see cref="Moodle.Application.Abstractions.IPrerequisiteQuery"/>'nin
/// derlenebilmesi için İrem tarafından eklenmiştir (Sinem'in <c>docs/ADV-Ortak-Sozlesmeler-v3.md</c> §4'te
/// önerdiği şekille birebir aynı). Diğer dört ADV varlığı (<c>CourseCapacity</c>, <c>CompletedCourse</c>,
/// <c>EnrolmentRequest</c>, <c>AdvisorAssignment</c>) ve ilgili migration Sinem'in iskelet PR'ının kapsamındadır,
/// burada eklenmemiştir.
/// </summary>
public enum PrerequisiteKind { Hard = 1, Soft = 2 }
