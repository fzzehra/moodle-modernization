using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Advising;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Moodle.IntegrationTests;

public sealed class AdvCourseDeletionMigrationTests
{
    [Fact]
    public async Task Upgrade_preserves_legacy_decisions_and_requires_a_deletion_marker_for_status_five()
    {
        await using var postgres = new PostgreSqlBuilder("postgres:17").Build();
        await postgres.StartAsync();
        await using var adv = new AdvDbContext(new DbContextOptionsBuilder<AdvDbContext>()
            .UseNpgsql(postgres.GetConnectionString()).Options);
        var migrator = adv.GetService<IMigrator>();
        await migrator.MigrateAsync("20261205210659_InitialAdv");
        await adv.Database.ExecuteSqlRawAsync("""
            INSERT INTO adv_enrolment_requests
                ("CourseId", "StudentUserId", "Status", "RequiresAdvisorApproval",
                 "DecidedByUserId", "DecidedAt", "Reason", "CreatedAt", "Version")
            VALUES
                (1, 11, 1, TRUE, NULL, NULL, NULL, '2026-01-01T00:00:00Z', 3),
                (1, 12, 3, TRUE, 99, '2026-01-02T00:00:00Z', 'historical reason', '2026-01-01T00:00:00Z', 7);
            """);

        await migrator.MigrateAsync();
        Assert.False(adv.Database.HasPendingModelChanges());
        var requests = await adv.EnrolmentRequests.AsNoTracking().OrderBy(x => x.StudentUserId).ToListAsync();
        Assert.Equal(EnrolmentRequestStatus.Pending, requests[0].Status);
        Assert.Equal(EnrolmentRequestStatus.Rejected, requests[1].Status);
        Assert.Equal(99, requests[1].DecidedByUserId);
        Assert.Equal(new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero), requests[1].DecidedAt);
        Assert.Equal("historical reason", requests[1].Reason);
        Assert.Equal(7, requests[1].Version);
        Assert.All(requests, request => Assert.Null(request.CourseDeletedAt));

        var error = await Assert.ThrowsAsync<PostgresException>(() => adv.Database.ExecuteSqlRawAsync("""
            UPDATE adv_enrolment_requests SET "Status" = 5 WHERE "StudentUserId" = 11;
            """));
        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);

        await adv.Database.ExecuteSqlRawAsync("""
            UPDATE adv_enrolment_requests
            SET "Status" = 5, "CourseDeletedAt" = '2026-01-03T00:00:00Z' WHERE "StudentUserId" = 11;
            """);
        var deleted = await adv.EnrolmentRequests.AsNoTracking().SingleAsync(request => request.StudentUserId == 11);
        Assert.Equal(EnrolmentRequestStatus.CourseDeleted, deleted.Status);
        Assert.Null(deleted.DecidedAt);
        Assert.Null(deleted.DecidedByUserId);
        Assert.Null(deleted.Reason);

        var downgrade = await Assert.ThrowsAsync<PostgresException>(
            () => migrator.MigrateAsync("20261205210659_InitialAdv"));
        Assert.Contains("course deletion history exists", downgrade.MessageText);
        Assert.True(await adv.EnrolmentRequests.AnyAsync(request => request.Status == EnrolmentRequestStatus.CourseDeleted));
    }
}
