using Moodle.Infrastructure.Fakes;

namespace Moodle.UnitTests;

/// <summary>
/// YZ destekli (Claude Code): ADV altıncı ortak sözleşmesi, <c>IAdvisorAssignmentQuery.GetAdviseeIdsAsync</c>, sahte gerçeklemede.
/// Örnek veri: danışman 5 → öğrenciler 6 ve 7 (tümü etkin). Gerçek gerçekleme PostgreSQL'de
/// <c>AdvServicesPostgresTests.Advisee_query_returns_only_students_of_active_assignments_in_ascending_order</c> ile sınanır.
/// </summary>
public sealed class AdvisorAssignmentQueryFakeTests
{
    private readonly FakeAdvisorAssignmentQuery _query = new();

    [Fact]
    public async Task Fake_returns_the_sample_advisees_in_ascending_order()
    {
        Assert.Equal([6, 7], await _query.GetAdviseeIdsAsync(5));
    }

    [Theory]
    [InlineData(6)]      // öğrenci danışman değildir
    [InlineData(999)]    // bilinmeyen kullanıcı
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Fake_returns_an_empty_list_when_there_is_no_active_assignment(int advisorId)
    {
        Assert.Empty(await _query.GetAdviseeIdsAsync(advisorId));
    }

    [Fact]
    public async Task Fake_keeps_find_active_advisor_behaviour_and_both_methods_agree()
    {
        Assert.Equal(5, await _query.FindActiveAdvisorIdAsync(6));
        Assert.Equal(5, await _query.FindActiveAdvisorIdAsync(7));
        Assert.Null(await _query.FindActiveAdvisorIdAsync(5));
        Assert.Null(await _query.FindActiveAdvisorIdAsync(0));

        foreach (var student in await _query.GetAdviseeIdsAsync(5))
            Assert.Equal(5, await _query.FindActiveAdvisorIdAsync(student));
    }
}
