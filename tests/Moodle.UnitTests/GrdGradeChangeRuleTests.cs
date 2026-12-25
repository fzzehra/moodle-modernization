using Moodle.Application.Events;
using Moodle.Application.Grading;

namespace Moodle.UnitTests;

/// <summary>YZ destekli (Claude Code): GRD-FR-01 not olayı kuralı (ortak olay sözleşmesi §4).</summary>
public sealed class GrdGradeChangeRuleTests
{
    private static GradeChange? Determine(int? oldScore, string? oldFeedback, int? newScore, string? newFeedback,
        bool hidden = false, bool latestAttempt = true) =>
        GradeChangeRule.Determine(oldScore, oldFeedback, newScore, newFeedback, hidden, latestAttempt);

    [Theory]
    [InlineData(null, null, 70, null)]
    [InlineData(null, null, 0, null)]
    [InlineData(null, null, 70, "yorum")]
    [InlineData(null, "eski", 70, "yeni")]
    [InlineData(null, "eski", 70, null)]
    public void GRD_FR_01_first_score_of_the_attempt_is_first_grade(
        int? oldScore, string? oldFeedback, int? newScore, string? newFeedback) =>
        Assert.Equal(GradeChange.FirstGrade, Determine(oldScore, oldFeedback, newScore, newFeedback));

    [Theory]
    [InlineData(70, null, 80, null)]
    [InlineData(0, null, 100, null)]
    [InlineData(70, null, 0, null)]
    [InlineData(70, null, null, null)]
    [InlineData(0, null, null, null)]
    [InlineData(70, "eski", 80, "yeni")]
    [InlineData(70, "eski", 80, null)]
    [InlineData(70, "eski", null, null)]
    public void GRD_FR_01_changed_or_removed_score_is_grade_updated_even_if_feedback_changes(
        int? oldScore, string? oldFeedback, int? newScore, string? newFeedback) =>
        Assert.Equal(GradeChange.GradeUpdated, Determine(oldScore, oldFeedback, newScore, newFeedback));

    [Theory]
    [InlineData(70, null, 70, "yorum")]
    [InlineData(70, "eski", 70, "yeni")]
    [InlineData(70, "eski", 70, "Eski")]
    [InlineData(70, "   ", 70, "yorum")]
    [InlineData(null, null, null, "yorum")]
    [InlineData(null, "eski", null, "yeni")]
    public void GRD_FR_01_written_or_changed_feedback_with_same_score_is_feedback_only(
        int? oldScore, string? oldFeedback, int? newScore, string? newFeedback) =>
        Assert.Equal(GradeChange.FeedbackOnly, Determine(oldScore, oldFeedback, newScore, newFeedback));

    [Theory]
    [InlineData(70, "yorum", 70, "yorum")]
    [InlineData(70, null, 70, null)]
    [InlineData(null, null, null, null)]
    [InlineData(70, "yorum", 70, null)]
    [InlineData(70, "yorum", 70, "")]
    [InlineData(70, "yorum", 70, " \n\t ")]
    [InlineData(null, "yorum", null, null)]
    [InlineData(70, null, 70, "")]
    [InlineData(70, "", 70, "  ")]
    [InlineData(70, "  ", 70, null)]
    public void GRD_FR_01_no_change_or_only_removed_feedback_publishes_nothing(
        int? oldScore, string? oldFeedback, int? newScore, string? newFeedback) =>
        Assert.Null(Determine(oldScore, oldFeedback, newScore, newFeedback));

    [Fact]
    public void GRD_FR_01_score_scale_from_the_database_is_not_a_change() =>
        Assert.Null(GradeChangeRule.Determine(70.00000m, null, 70m, null, hidden: false, latestAttempt: true));

    [Theory]
    [InlineData(null, null, 70, null)]
    [InlineData(70, null, 80, null)]
    [InlineData(70, null, 70, "yorum")]
    public void GRD_FR_01_hidden_grade_or_older_attempt_publishes_nothing(
        int? oldScore, string? oldFeedback, int? newScore, string? newFeedback)
    {
        Assert.Null(Determine(oldScore, oldFeedback, newScore, newFeedback, hidden: true));
        Assert.Null(Determine(oldScore, oldFeedback, newScore, newFeedback, latestAttempt: false));
    }
}
