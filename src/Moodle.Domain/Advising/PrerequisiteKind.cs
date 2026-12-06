namespace Moodle.Domain.Advising;

/// <summary>
/// ADV ön şart türü (WBS-1 §4.3, WBS-2 §3.3.1; docs/ADV-Ortak-Sozlesmeler-v3.md §4). <c>Hard</c> kayıt talebini
/// engeller, <c>Soft</c> yalnızca uyarı üretir (ADV-FR-01, 03). İlk olarak İrem PLAN için ekledi; şekil sözleşmeyle aynıdır.
/// </summary>
public enum PrerequisiteKind { Hard = 1, Soft = 2 }
