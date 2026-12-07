namespace Moodle.Domain.Advising;

/// <summary>Kayıt talebinin durumu (WBS-2 §3.3.1; docs/ADV-Ortak-Sozlesmeler-v3.md §4).</summary>
public enum EnrolmentRequestStatus { Pending = 1, Approved = 2, Rejected = 3, AutoApproved = 4, CourseDeleted = 5 }

/// <summary>Tamamlanan dersin kaynağı: öğretmen/yönetici işareti ya da Moodle <c>course_completions</c> aktarımı.</summary>
public enum CompletionSource { Manual = 1, MoodleImport = 2 }
