using Moodle.Application.Events;

namespace Moodle.Application.Grading;

/// <summary>
/// YZ destekli (Claude Code): bir puan kaydının öğrenciye duyurulup duyurulmayacağı (GRD-FR-01,
/// docs/NTF-Ortak-Olay-Sozlesmesi.md §4 "GRD kuralları").
/// </summary>
public static class GradeChangeRule
{
    /// <summary>
    /// <c>null</c> = olay yayınlanmaz. Puan kuralı geri bildirim kuralından önce gelir; geri bildirimde
    /// null, boş metin ve yalnız boşluk aynıdır.
    /// </summary>
    /// <param name="oldScore">Bu denemenin kayıttan önceki puanı.</param>
    /// <param name="oldFeedback">Bu denemenin kayıttan önceki geri bildirimi.</param>
    /// <param name="hidden">Not kalemi ya da öğrenci notu gizli.</param>
    /// <param name="latestAttempt">Kayıt deftere aktarılıyor; eski bir deneme düzeltilmiyor.</param>
    public static GradeChange? Determine(
        decimal? oldScore, string? oldFeedback, decimal? newScore, string? newFeedback,
        bool hidden, bool latestAttempt)
    {
        if (hidden || !latestAttempt)
            return null;

        if (oldScore != newScore)
            return oldScore is null ? GradeChange.FirstGrade : GradeChange.GradeUpdated;

        // Yalnız silinen geri bildirim duyurulmaz.
        return !string.IsNullOrWhiteSpace(newFeedback) &&
               !string.Equals(oldFeedback, newFeedback, StringComparison.Ordinal)
            ? GradeChange.FeedbackOnly
            : null;
    }
}
