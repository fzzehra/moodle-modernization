using System.Data.Common;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moodle.Application.Events;
using Moodle.Domain.Grading;
using Moodle.Infrastructure.Events;
using Npgsql;
using static Moodle.IntegrationTests.GrdApiTestSupport;

namespace Moodle.IntegrationTests;

/// <summary>
/// YZ destekli (Claude Code): puan kaydının yayınladığı <see cref="AssignmentGraded"/> olayı (GRD-FR-01,
/// ortak olay sözleşmesi §4 ve §8), gerçek PostgreSQL üzerinde.
/// </summary>
public sealed class GrdGradedEventTests(GrdApiFixture fixture) : IClassFixture<GrdApiFixture>
{
    private sealed record EventRow(int ActorUserId, int Version, string Payload);

    private async Task<List<EventRow>> RowsAsync(int assignmentId)
    {
        await using var db = fixture.Database.CreateContext();
        return await db.Database.SqlQuery<EventRow>($"""
            SELECT "ActorUserId", "Version", "Payload"::text AS "Payload" FROM domain_events
            WHERE "Kind" = 'grd.assignment.graded' AND "Payload"->>'AssignmentId' = {assignmentId.ToString()}
            ORDER BY "Id"
            """).ToListAsync();
    }

    private async Task<GradeChange[]> ChangesAsync(int assignmentId) =>
        (await RowsAsync(assignmentId))
            .Select(x => ((AssignmentGraded)DomainEventTypes.Deserialize("grd.assignment.graded", x.Version, x.Payload)).Change)
            .ToArray();

    private static async Task SaveAsync(HttpClient client, int assignmentId, decimal? score, int version,
        string? feedback = null, int attempt = 0) =>
        await ReadJsonAsync(await PutGradeAsync(client, GradePath(assignmentId, attempt: attempt), score, version, feedback));

    private async Task ChangeLedgerAsync(int assignmentId, Action<GradeItem, LearnerGrade> change)
    {
        await using var db = fixture.Database.CreateContext();
        var item = await db.Items.SingleAsync(x => x.AssignmentId == assignmentId);
        var ledger = await db.LearnerGrades.SingleAsync(x => x.ItemId == item.Id && x.LearnerId == 3);
        change(item, ledger);
        await db.SaveChangesAsync();
    }

    private async Task<(decimal? Score, int Version)?> StoredAsync(int assignmentId)
    {
        await using var db = fixture.Database.CreateContext();
        var row = await db.AssignmentGrades.AsNoTracking().SingleOrDefaultAsync(x => x.AssignmentId == assignmentId);
        return row is null ? null : (row.Score, row.Version);
    }

    [Fact]
    public async Task GRD_FR_01_each_change_is_published_with_the_contract_fields_only()
    {
        var assignmentId = GrdApiFixture.NextAssignmentId();
        using var client = fixture.CreateFactory().CreateClient();

        await SaveAsync(client, assignmentId, 70m, 0, "gizli kalmalı");
        await SaveAsync(client, assignmentId, 80m, 1, "gizli kalmalı");
        await SaveAsync(client, assignmentId, 80m, 2, "yeni yorum");
        await SaveAsync(client, assignmentId, null, 3, "yeni yorum");

        var rows = await RowsAsync(assignmentId);
        Assert.Equal(
            new[] { GradeChange.FirstGrade, GradeChange.GradeUpdated, GradeChange.FeedbackOnly, GradeChange.GradeUpdated }
                .Select(change => new AssignmentGraded(
                    GrdApiFixture.CourseId, assignmentId, 3, change, GrdApiFixture.GraderId)),
            rows.Select(x => (AssignmentGraded)DomainEventTypes.Deserialize("grd.assignment.graded", x.Version, x.Payload)));
        Assert.All(rows, row =>
        {
            Assert.Equal(GrdApiFixture.GraderId, row.ActorUserId);
            using var json = JsonDocument.Parse(row.Payload);
            Assert.Equal(
                ["ActorUserId", "AssignmentId", "Change", "CourseId", "LearnerId"],
                json.RootElement.EnumerateObject().Select(x => x.Name).Order(StringComparer.Ordinal));
        });
    }

    [Fact]
    public async Task GRD_FR_01_unchanged_save_and_removed_feedback_publish_nothing()
    {
        var assignmentId = GrdApiFixture.NextAssignmentId();
        using var client = fixture.CreateFactory().CreateClient();
        await SaveAsync(client, assignmentId, 70m, 0, "yorum");

        await SaveAsync(client, assignmentId, 70m, 1, "yorum");
        await SaveAsync(client, assignmentId, 70m, 2, "  ");
        await SaveAsync(client, assignmentId, 70m, 3);
        await SaveAsync(client, assignmentId, 70m, 4, "");

        Assert.Equal([GradeChange.FirstGrade], await ChangesAsync(assignmentId));
        Assert.Equal((70m, 5), await StoredAsync(assignmentId));
    }

    [Theory]
    [InlineData("item")]
    [InlineData("item-until")]
    [InlineData("learner-grade")]
    [InlineData("learner-grade-until")]
    public async Task GRD_FR_01_hidden_grade_is_saved_without_an_event_and_nothing_is_published_retroactively(string hidden)
    {
        var assignmentId = GrdApiFixture.NextAssignmentId();
        using var client = fixture.CreateFactory().CreateClient();
        await SaveAsync(client, assignmentId, 70m, 0);
        var until = DateTimeOffset.UtcNow.AddDays(1);
        await ChangeLedgerAsync(assignmentId, (item, grade) =>
        {
            item.Hidden = hidden == "item";
            item.HiddenUntil = hidden == "item-until" ? until : null;
            grade.Hidden = hidden == "learner-grade";
            grade.HiddenUntil = hidden == "learner-grade-until" ? until : null;
        });

        await SaveAsync(client, assignmentId, 80m, 1, "yorum");
        Assert.Equal([GradeChange.FirstGrade], await ChangesAsync(assignmentId));
        Assert.Equal((80m, 2), await StoredAsync(assignmentId));

        await ChangeLedgerAsync(assignmentId, (item, grade) =>
        {
            item.Hidden = grade.Hidden = false;
            item.HiddenUntil = grade.HiddenUntil = DateTimeOffset.UtcNow.AddDays(-1);
        });
        Assert.Equal([GradeChange.FirstGrade], await ChangesAsync(assignmentId));

        // Süresi geçen gizlilik yayını engellemez.
        await SaveAsync(client, assignmentId, 90m, 2, "yorum");
        Assert.Equal([GradeChange.FirstGrade, GradeChange.GradeUpdated], await ChangesAsync(assignmentId));
    }

    [Fact]
    public async Task GRD_FR_01_correcting_an_older_attempt_publishes_nothing()
    {
        var assignmentId = GrdApiFixture.NextAssignmentId();
        using var client = fixture.CreateFactory().CreateClient();
        await SaveAsync(client, assignmentId, 60m, 0, attempt: 0);
        await SaveAsync(client, assignmentId, 70m, 0, attempt: 1);

        await SaveAsync(client, assignmentId, 65m, 1, "düzeltme", attempt: 0);
        await SaveAsync(client, assignmentId, 50m, 0, attempt: 2);

        // Yeni denemenin ilk puanı FirstGrade'dir; eski denemenin düzeltmesi olay üretmez.
        Assert.Equal(
            [GradeChange.FirstGrade, GradeChange.FirstGrade, GradeChange.FirstGrade],
            await ChangesAsync(assignmentId));
    }

    [Theory]
    [InlineData("version", HttpStatusCode.Conflict)]
    [InlineData("locked", HttpStatusCode.Conflict)]
    [InlineData("overridden", HttpStatusCode.Conflict)]
    [InlineData("out-of-range", HttpStatusCode.UnprocessableEntity)]
    public async Task GRD_FR_01_rejected_save_publishes_nothing(string reason, HttpStatusCode status)
    {
        var assignmentId = GrdApiFixture.NextAssignmentId();
        using var client = fixture.CreateFactory().CreateClient();
        await SaveAsync(client, assignmentId, 70m, 0);
        if (reason == "locked")
            await ChangeLedgerAsync(assignmentId, (_, grade) => grade.Locked = true);
        if (reason == "overridden")
            await ChangeLedgerAsync(assignmentId, (_, grade) => grade.Overridden = true);

        using var response = await PutGradeAsync(client, GradePath(assignmentId),
            reason == "out-of-range" ? 101m : 80m, reason == "version" ? 0 : 1, "yorum");

        await AssertErrorAsync(response, status);
        Assert.Equal([GradeChange.FirstGrade], await ChangesAsync(assignmentId));
        Assert.Equal((70m, 1), await StoredAsync(assignmentId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GRD_FR_01_failed_publish_leaves_neither_the_grade_nor_the_event(bool failAfterWrite)
    {
        var assignmentId = GrdApiFixture.NextAssignmentId();
        var publisher = new FailingPublisher(failAfterWrite);
        using var factory = fixture.CreateFactory().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDomainEventPublisher>();
            services.AddSingleton<IDomainEventPublisher>(publisher);
        }));
        using var client = factory.CreateClient();

        using var response = await PutGradeAsync(client, GradePath(assignmentId), 70m, 0);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(1, publisher.Calls);
        // Olay gerçekten yazıldıysa geri alınmadan önce aynı transaction içinde görünüyordu.
        Assert.Equal(failAfterWrite ? 1 : 0, publisher.RowsSeenInTransaction);
        Assert.Empty(await RowsAsync(assignmentId));
        Assert.Null(await StoredAsync(assignmentId));
        await using var db = fixture.Database.CreateContext();
        Assert.False(await db.Items.AnyAsync(x => x.AssignmentId == assignmentId));
    }

    /// <summary>Yazmadan ya da gerçek yayıncıyla yazdıktan sonra hata verir.</summary>
    private sealed class FailingPublisher(bool failAfterWrite) : IDomainEventPublisher
    {
        public int Calls { get; private set; }
        public long RowsSeenInTransaction { get; private set; }

        public async Task PublishAsync(DomainEvent domainEvent, DbTransaction transaction, CancellationToken ct = default)
        {
            Calls++;
            if (failAfterWrite)
            {
                await using var events = EventsTestDatabase.CreateContext(transaction.Connection!.ConnectionString);
                await new DomainEventPublisher(events, TimeProvider.System).PublishAsync(domainEvent, transaction, ct);
                await using var count = new NpgsqlCommand(
                    """SELECT count(*) FROM domain_events WHERE "Payload"->>'AssignmentId' = $1""",
                    (NpgsqlConnection)transaction.Connection, (NpgsqlTransaction)transaction);
                count.Parameters.AddWithValue(((AssignmentGraded)domainEvent).AssignmentId.ToString());
                RowsSeenInTransaction = (long)(await count.ExecuteScalarAsync(ct))!;
            }
            throw new InvalidOperationException("Olay yazılamadı.");
        }
    }
}
