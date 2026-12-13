using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moodle.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.Advising;
using Moodle.Domain.Advising;
using Moodle.Domain.Courses;
using Moodle.Infrastructure.Advising;
using static Moodle.IntegrationTests.CrsApiTestSupport;

namespace Moodle.IntegrationTests;

/// <summary>
/// YZ destekli (Claude Code): ADV 2 uçları (WBS-2 §3.3.2) — <c>GET /enrollment-requests?status=pending</c> ve
/// <c>POST /enrollment-requests/{id}/decision</c>; üretim DI'sinde gerçek servis, gerçek PostgreSQL.
/// </summary>
public sealed class AdvDecisionEndpointTests(CrsApiFixture fixture) : IClassFixture<CrsApiFixture>
{
    private static int _nextUser = 95_000;
    private static int NextUser() => Interlocked.Increment(ref _nextUser);

    private async Task<(int Course, int Request, int Student)> SeedAsync(int advisor)
    {
        await using var db = fixture.Database.CreateContext();
        var category = new CourseCategory { Name = "ADV2 API " + Guid.NewGuid() };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        var course = new Course { CategoryId = category.Id, FullName = "Danışman onaylı ders", ShortName = "DO-" + Guid.NewGuid().ToString("N")[..12] };
        db.Courses.Add(course);
        await db.SaveChangesAsync();

        var student = NextUser();
        await using var adv = fixture.Database.CreateAdvContext();
        adv.CourseCapacities.Add(new() { CourseId = course.Id, MaxActiveStudents = 10, RequiresAdvisorApproval = true, Version = 1 });
        adv.AdvisorAssignments.Add(new() { AdvisorUserId = advisor, StudentUserId = student, AssignedAt = DateTimeOffset.UtcNow, Active = true });
        var request = new EnrolmentRequest
        {
            CourseId = course.Id, StudentUserId = student, Status = EnrolmentRequestStatus.Pending,
            RequiresAdvisorApproval = true, CreatedAt = DateTimeOffset.UtcNow, Version = 1,
        };
        adv.EnrolmentRequests.Add(request);
        await adv.SaveChangesAsync();
        return (course.Id, request.Id, student);
    }

    /// <summary>Yalnız site yöneticisinin adv.request.decide'ı vardır; danışmanlık ADV atamasından gelir (K4).</summary>
    private HttpClient Client(int userId, bool authenticated = true, bool manager = false) =>
        fixture.CreateFactory(authenticated: authenticated, userId: userId,
            permission: (capability, _) => manager && capability == Moodle.Application.Auth.CapabilityRules.AdvRequestDecide)
            .CreateClient();

    private static async Task AssertCodeAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, json.RootElement.GetProperty("error").GetProperty("code").GetString());
    }

    private static Task<HttpResponseMessage> Decide(HttpClient client, int requestId, string body) =>
        SendAsync(client, "POST", $"/enrollment-requests/{requestId}/decision", body);

    [Fact]
    public async Task ADV_FR_04_advisor_lists_pending_requests_with_course_name_and_approves_one()
    {
        var advisor = NextUser();
        var (course, request, student) = await SeedAsync(advisor);
        using var client = Client(advisor);

        var list = await client.GetAsync("/api/v1/enrollment-requests?status=pending");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        using (var json = JsonDocument.Parse(await list.Content.ReadAsStringAsync()))
        {
            var row = Assert.Single(json.RootElement.EnumerateArray());
            Assert.Equal(request, row.GetProperty("id").GetInt32());
            Assert.Equal("Danışman onaylı ders", row.GetProperty("courseName").GetString());
            Assert.Equal(student, row.GetProperty("studentUserId").GetInt32());
            Assert.Equal((int)EnrolmentRequestStatus.Pending, row.GetProperty("status").GetInt32());
        }

        var decided = await Decide(client, request, """{"decision":"approve","reason":null,"version":1}""");
        Assert.Equal(HttpStatusCode.OK, decided.StatusCode);
        using (var json = JsonDocument.Parse(await decided.Content.ReadAsStringAsync()))
        {
            Assert.Equal((int)EnrolmentRequestStatus.Approved, json.RootElement.GetProperty("status").GetInt32());
            Assert.Equal(advisor, json.RootElement.GetProperty("decidedByUserId").GetInt32());
        }
        await using var db = fixture.Database.CreateContext();
        Assert.Contains(db.Enrolments, e => e.CourseId == course && e.UserId == student && e.EnrolledBy == advisor);
        Assert.Empty(JsonDocument.Parse(await client.GetStringAsync("/api/v1/enrollment-requests?status=pending")).RootElement.EnumerateArray());
    }

    private sealed class RecordingNames : IUserNameQuery
    {
        public List<int> Requested { get; } = [];
        public Task<IReadOnlyDictionary<int, string>> GetDisplayNamesAsync(
            IReadOnlyCollection<int> userIds, CancellationToken ct = default)
        {
            Requested.AddRange(userIds);
            return Task.FromResult<IReadOnlyDictionary<int, string>>(userIds.ToDictionary(id => id, id => $"Student Name {id}"));
        }
    }

    [Fact]
    public async Task ADV_FR_04_pending_list_names_only_the_advisors_own_students()
    {
        int advisor = NextUser(), other = NextUser();
        var (_, _, student) = await SeedAsync(advisor);
        var (_, _, hidden) = await SeedAsync(other);
        var names = new RecordingNames();
        using var factory = fixture.CreateFactory(userId: advisor, permission: (_, _) => false)
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IUserNameQuery>();
                services.AddSingleton<IUserNameQuery>(names);
            }));
        using var client = factory.CreateClient();

        using var json = JsonDocument.Parse(await client.GetStringAsync("/api/v1/enrollment-requests?status=pending"));

        Assert.Equal($"Student Name {student}", Assert.Single(json.RootElement.EnumerateArray()).GetProperty("studentName").GetString());
        Assert.Equal([student], names.Requested);
        Assert.DoesNotContain(hidden, names.Requested);
    }

    private static async Task<List<int>> PendingIdsAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/enrollment-requests?status=pending");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.EnumerateArray().Select(r => r.GetProperty("id").GetInt32()).ToList();
    }

    [Fact]
    public async Task ADV_NFR_01_pending_list_hides_requests_of_another_advisors_students()
    {
        int advisorA = NextUser(), advisorB = NextUser();
        var (_, requestA, _) = await SeedAsync(advisorA);
        var (_, requestB, _) = await SeedAsync(advisorB);

        using (var a = Client(advisorA))
        {
            var ids = await PendingIdsAsync(a);
            Assert.Contains(requestA, ids);
            Assert.DoesNotContain(requestB, ids);
        }
        using (var b = Client(advisorB))
        {
            var ids = await PendingIdsAsync(b);
            Assert.Contains(requestB, ids);
            Assert.DoesNotContain(requestA, ids);
        }
        using (var stranger = Client(NextUser()))
        {
            var ids = await PendingIdsAsync(stranger);
            Assert.DoesNotContain(requestA, ids);
            Assert.DoesNotContain(requestB, ids);
        }
        using (var manager = Client(NextUser(), manager: true))
        {
            var ids = await PendingIdsAsync(manager);
            Assert.Contains(requestA, ids);
            Assert.Contains(requestB, ids);
        }
    }

    [Fact]
    public async Task ADV_FR_05_reject_over_http_requires_reason_and_records_it()
    {
        var advisor = NextUser();
        var (_, request, _) = await SeedAsync(advisor);
        using var client = Client(advisor);

        await AssertCodeAsync(await Decide(client, request, """{"decision":"reject","version":1}"""),
            HttpStatusCode.UnprocessableEntity, AdvErrorCodes.ReasonRequired);
        var response = await Decide(client, request, """{"decision":"REJECT","reason":"Kontenjan danışman planına uymuyor","version":1}""");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Kontenjan danışman planına uymuyor", json.RootElement.GetProperty("reason").GetString());
        Assert.Equal((int)EnrolmentRequestStatus.Rejected, json.RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task ADV_NFR_01_http_rejects_missing_session_other_advisors_and_invalid_input()
    {
        var advisor = NextUser();
        var (_, request, _) = await SeedAsync(advisor);
        const string approve = """{"decision":"approve","version":1}""";

        using (var anonymous = Client(advisor, authenticated: false))
        {
            await AssertCodeAsync(await anonymous.GetAsync("/api/v1/enrollment-requests?status=pending"), HttpStatusCode.Unauthorized, "not_authenticated");
            await AssertCodeAsync(await Decide(anonymous, request, approve), HttpStatusCode.Unauthorized, "not_authenticated");
        }
        using (var other = Client(NextUser()))
        {
            await AssertCodeAsync(await Decide(other, request, approve), HttpStatusCode.Forbidden, "forbidden");
            await AssertCodeAsync(await other.GetAsync($"/api/v1/enrollment-requests?status=pending&advisorId={advisor}"),
                HttpStatusCode.Forbidden, "forbidden");
        }
        using (var client = Client(advisor))
        {
            await AssertCodeAsync(await client.GetAsync("/api/v1/enrollment-requests"), HttpStatusCode.UnprocessableEntity, "invalid_status");
            await AssertCodeAsync(await client.GetAsync("/api/v1/enrollment-requests?status=approved"), HttpStatusCode.UnprocessableEntity, "invalid_status");
            await AssertCodeAsync(await Decide(client, request, """{"decision":"maybe","version":1}"""), HttpStatusCode.UnprocessableEntity, "invalid_decision");
            Assert.Equal(HttpStatusCode.BadRequest, (await Decide(client, request, """{"decision":"approve"}""")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Decide(client, request, """{"decision":"approve","version":1,"studentUserId":1}""")).StatusCode);
            await AssertCodeAsync(await Decide(client, request, """{"decision":"approve","version":9}"""), HttpStatusCode.Conflict, "version_conflict");
        }
        using (var manager = Client(NextUser(), manager: true))
        {
            var list = JsonDocument.Parse(await manager.GetStringAsync($"/api/v1/enrollment-requests?status=pending&advisorId={advisor}"));
            Assert.Equal(request, Assert.Single(list.RootElement.EnumerateArray()).GetProperty("id").GetInt32());
        }
    }

    [Fact]
    public void ADV_FR_04_production_DI_resolves_the_real_decision_service()
    {
        using var factory = fixture.CreateFactory();
        using var scope = factory.Services.CreateScope();
        Assert.IsType<AdvAdvisorDecisionService>(scope.ServiceProvider.GetRequiredService<IAdvisorDecisionService>());
    }
}
