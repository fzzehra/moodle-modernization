using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moodle.Application.Abstractions;
using Moodle.Application.Seeding;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Advising;
using Moodle.Infrastructure.Auth;
using Moodle.Infrastructure.Courses;
using Moodle.Web.Plan;

namespace Moodle.IntegrationTests;

public sealed class AdvSampleSeedTests(AuthPostgresFixture auth) : IClassFixture<AuthPostgresFixture>
{
    [Fact]
    public async Task Demo_advisor_can_open_only_assigned_plans_after_repeated_seed()
    {
        await using var db = auth.CreateContext();
        var connection = db.Database.GetConnectionString()!;
        using var factory = auth.CreateFactory("Testing").WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<CrsDbContext>();
                services.RemoveAll<DbContextOptions<CrsDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<CrsDbContext>>();
                services.AddDbContext<CrsDbContext>(o => o.UseNpgsql(connection));
                services.UseAdvDatabase(connection);
            }));
        using var scope = factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var crs = services.GetRequiredService<CrsDbContext>();
        var adv = services.GetRequiredService<AdvDbContext>();
        await crs.Database.MigrateAsync();
        await adv.Database.MigrateAsync();
        var data = SampleDataset.Create();
        var seeds = services.GetServices<ISeedContributor>().ToList();
        await seeds.OfType<AuthSeedContributor>().Single().SeedAsync(data);
        await seeds.OfType<CrsSeedContributor>().Single().SeedAsync(data);
        var seed = seeds.OfType<AdvSampleSeedContributor>().Single();
        var advisor = data.UserId("danisman1");
        var first = data.UserId("ogrenci1");
        var second = data.UserId("ogrenci2");
        var query = services.GetRequiredService<IAdvisorAssignmentQuery>();
        Assert.Empty(await query.GetAdviseeIdsAsync(advisor));

        using var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { username = "danisman1", password = "danisman1" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var plans = new PlanApiClient(client);
        async Task Forbidden(int student)
        {
            var error = await Assert.ThrowsAsync<PlanApiException>(() => plans.PlanForAsync(student));
            Assert.Equal(HttpStatusCode.Forbidden, error.Status);
            Assert.Equal("forbidden", error.Code);
        }

        await Forbidden(first);
        await seed.SeedAsync(data);
        await seed.SeedAsync(data);
        Assert.Equal(2, await adv.AdvisorAssignments.CountAsync());
        Assert.Equal(new[] { first, second }, await query.GetAdviseeIdsAsync(advisor));
        Assert.NotEmpty((await plans.PlanForAsync(first)).Recommended);
        Assert.NotEmpty((await plans.PlanForAsync(second)).Recommended);
        var third = data.UserId("ogrenci3");
        await Forbidden(third);

        // Requests belong to this test only. Assigning an advisor must not create requests.
        Assert.Empty(await adv.EnrolmentRequests.ToListAsync());
        var course = await crs.Courses.SingleAsync(c => c.ShortName == "SENG101");
        foreach (var studentId in new[] { first, third })
            adv.EnrolmentRequests.Add(new()
            {
                CourseId = course.Id, StudentUserId = studentId, Status = EnrolmentRequestStatus.Pending,
                RequiresAdvisorApproval = true, CreatedAt = DateTimeOffset.UtcNow, Version = 1
            });
        await adv.SaveChangesAsync();
        const string pending = "/api/v1/enrollment-requests?status=pending";
        var list = await client.GetFromJsonAsync<JsonElement[]>(pending);
        Assert.Equal(first, Assert.Single(list!).GetProperty("studentUserId").GetInt32());

        var assignment = await adv.AdvisorAssignments.SingleAsync(a => a.StudentUserId == first);
        assignment.Active = false;
        await adv.SaveChangesAsync();
        await seed.SeedAsync(data);
        Assert.Equal(new[] { second }, await query.GetAdviseeIdsAsync(advisor));
        await Forbidden(first);

        Assert.Empty((await client.GetFromJsonAsync<JsonElement[]>(pending))!);
        var teachers = services.GetRequiredService<ICourseTeacherQuery>();
        Assert.Equal(new[] { data.UserId("ogretmen1"), data.UserId("asistan1") },
            await teachers.ListActiveTeacherIdsAsync(course.Id));
    }
}
