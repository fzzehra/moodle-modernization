using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.Seeding;
using Moodle.Infrastructure.Assignments;
using Moodle.Infrastructure.Courses;
using Moodle.Infrastructure.Persistence;

namespace Moodle.IntegrationTests;

public sealed class AsgSeedRegressionTests(V2Fixture fixture) : IClassFixture<V2Fixture>
{
    private static AsgSampleSeedContributor Contributor(IServiceProvider services, bool enabled)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["ASG_SEED_SAMPLE"] = enabled.ToString() }).Build();
        return ActivatorUtilities.CreateInstance<AsgSampleSeedContributor>(services, config);
    }

    private static SeedDataset Data(string name, string email, string course) => new(
        [], [new SeedUser(name, "Test", "Learner", email, null)], [], [],
        [new SeedAssignment("one", "Seed draft", "First", course, 7, true),
         new SeedAssignment("two", "Seed final", "Second", course, 7, false)], [],
        [new SeedSubmission("Seed draft", name, "Draft body"),
         new SeedSubmission("Seed final", name, "Final body")], []);

    [Fact]
    public async Task Repeated_seed_preserves_section_ownership_and_distinct_submission_states()
    {
        const string name = "sample-learner-07";
        var user = await AuthPostgresFixture.SeedUserAsync(fixture, name, name);
        var data = Data(name, user.Email!, "V2");
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var run = fixture.Services.CreateScope();
            await Contributor(run.ServiceProvider, true).SeedAsync(data);
        }

        using var scope = fixture.Services.CreateScope();
        var courses = scope.ServiceProvider.GetRequiredService<CrsDbContext>();
        var db = scope.ServiceProvider.GetRequiredService<MoodleDbContext>();
        var section = await courses.Sections.SingleAsync(s => s.CourseId == fixture.CourseId && s.Name == "Bölüm 7");
        var assignments = await db.Assignments.Where(a => a.CourseId == fixture.CourseId).ToListAsync();
        Assert.Equal(2, assignments.Count);
        Assert.All(assignments, a => Assert.Equal(section.Id, a.SectionId));
        foreach (var expected in data.Assignments)
        {
            var assignment = Assert.Single(assignments, a => a.Title == expected.Name);
            Assert.Equal(expected.Intro, assignment.Instructions);
            Assert.Equal(expected.SubmissionDrafts, assignment.RequiresConfirmation);
            var submission = await db.Submissions.SingleAsync(s => s.AssignmentId == assignment.Id);
            Assert.Equal(user.Id, submission.LearnerId);
            Assert.Equal(data.Submissions.Single(s => s.AssignmentName == expected.Name).OnlineText, submission.Text);
            Assert.Equal(expected.SubmissionDrafts ? "draft" : "submitted", submission.Status);
            Assert.Equal(!expected.SubmissionDrafts, submission.SubmittedAt.HasValue);
        }
    }

    [Fact]
    public async Task Disabled_seed_is_inert_and_enabled_seed_rejects_unverified_identity_before_creating_section()
    {
        using var scope = fixture.Services.CreateScope();
        var services = scope.ServiceProvider;
        var courses = services.GetRequiredService<CrsDbContext>();
        var db = services.GetRequiredService<MoodleDbContext>();
        var sectionsBefore = await courses.Sections.CountAsync();
        var assignmentsBefore = await db.Assignments.CountAsync();
        const string name = "seed-mismatch-07";
        await AuthPostgresFixture.SeedUserAsync(fixture, name, name);
        var data = Data(name, "different@example.com", "V2");
        await Contributor(services, false).SeedAsync(data);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Contributor(services, true).SeedAsync(data));
        var wrongPassword = Data("v2-student", "v2-student@example.com", "V2");
        await Assert.ThrowsAsync<InvalidOperationException>(() => Contributor(services, true).SeedAsync(wrongPassword));
        Assert.Equal(sectionsBefore, await courses.Sections.CountAsync());
        Assert.Equal(assignmentsBefore, await db.Assignments.CountAsync());
    }
}
