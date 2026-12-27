using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moodle.Application.Abstractions;
using Moodle.Application.Assignments;
using Moodle.Domain.Assignments;
using Moodle.Domain.Courses;
using Moodle.Infrastructure.Courses;
using Moodle.Infrastructure.Grading;
using Moodle.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace Moodle.IntegrationTests;

public sealed class AsgFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer postgres = new PostgreSqlBuilder("postgres:17").Build();
    public FixedClock Clock { get; } = new();
    public async Task InitializeAsync()
    {
        await postgres.StartAsync();
        await EventsTestDatabase.MigrateAsync(postgres.GetConnectionString());
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<MoodleDbContext>().Database.MigrateAsync();
        var crs = scope.ServiceProvider.GetRequiredService<CrsDbContext>();
        await crs.Database.MigrateAsync();
        crs.Categories.Add(new CourseCategory { Id = 1, Name = "ASG" });
        crs.Courses.AddRange(
            new Course { Id = 1, CategoryId = 1, ShortName = "ASG1", FullName = "First" },
            new Course { Id = 2, CategoryId = 1, ShortName = "ASG2", FullName = "Other" },
            new Course { Id = 3, CategoryId = 1, ShortName = "ASG3", FullName = "Empty" });
        crs.Sections.AddRange(
            new CourseSection { Id = 1, CourseId = 1, Name = "Week one" },
            new CourseSection { Id = 9, CourseId = 2, Name = "Foreign section" });
        await crs.SaveChangesAsync();
        // T-GRD-03: ödev oluşturma GRD kalemini aynı transaction'da açar; GRD şeması aynı veritabanında olmalı.
        await scope.ServiceProvider.GetRequiredService<GrdDbContext>().Database.MigrateAsync();
    }
    async Task IAsyncLifetime.DisposeAsync() { await DisposeAsync(); await postgres.DisposeAsync(); }
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<MoodleDbContext>>();
            services.AddDbContext<MoodleDbContext>(o => o.UseNpgsql(postgres.GetConnectionString()));
            services.RemoveAll<GrdDbContext>(); services.RemoveAll<DbContextOptions<GrdDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<GrdDbContext>>();
            services.AddDbContext<GrdDbContext>(o => o.UseNpgsql(postgres.GetConnectionString()));
            services.RemoveAll<DbContextOptions<CrsDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<CrsDbContext>>();
            services.AddDbContext<CrsDbContext>(o => o.UseNpgsql(postgres.GetConnectionString()));
            services.UseEventsDatabase(postgres.GetConnectionString());
            services.RemoveAll<IEnrolmentQuery>(); services.AddScoped<IEnrolmentQuery, Moodle.Infrastructure.Fakes.FakeEnrolmentQuery>();
            services.RemoveAll<ICourseSectionQuery>(); services.AddScoped<ICourseSectionQuery, Moodle.Infrastructure.Fakes.FakeCourseSectionQuery>();
            services.RemoveAll<ICurrentUser>(); services.AddScoped<ICurrentUser, HeaderUser>();
            services.RemoveAll<IAccessPolicy>(); services.AddScoped<IAccessPolicy, ScopedPolicy>();
            services.RemoveAll<IAssignmentLearnerQuery>(); services.AddScoped<IAssignmentLearnerQuery, Moodle.Infrastructure.Fakes.FakeAssignmentLearnerQuery>();
            services.RemoveAll<ISubmissionAccessPolicy>(); services.AddScoped<ISubmissionAccessPolicy, Moodle.Infrastructure.Fakes.FakeSubmissionAccessPolicy>();
            services.RemoveAll<TimeProvider>(); services.AddSingleton<TimeProvider>(Clock);
            services.AddHttpClient<Moodle.Web.Assignments.AsgClient>(c => c.BaseAddress = new Uri("http://localhost"))
                .ConfigurePrimaryHttpMessageHandler(sp => new UiBridge(Server.CreateHandler(), sp.GetRequiredService<IHttpContextAccessor>()));
        });
    }
    private sealed class UiBridge(HttpMessageHandler inner, IHttpContextAccessor context) : DelegatingHandler(inner)
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var id = context.HttpContext?.Request.Headers["X-Test-User"].ToString();
            if (!string.IsNullOrEmpty(id)) request.Headers.Add("X-Test-User", id);
            return base.SendAsync(request, ct);
        }
    }
    public HttpClient Client(int? user = 3)
    {
        var client = CreateClient();
        if (user is not null) client.DefaultRequestHeaders.Add("X-Test-User", user.ToString());
        return client;
    }
    public sealed class FixedClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 11, 17, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
    // Identity headers exist only in the test host; production never accepts them.
    private sealed class HeaderUser(IHttpContextAccessor accessor) : ICurrentUser
    {
        public int? UserId => int.TryParse(accessor.HttpContext?.Request.Headers["X-Test-User"], out var id) ? id : null;
        public bool IsAuthenticated => UserId is not null;
        public string? Username => null;
    }
    private sealed class ScopedPolicy : IAccessPolicy
    {
        public Task<bool> HasCapabilityAsync(int userId, string capability, ContextRef context, CancellationToken ct = default)
            => Task.FromResult(userId == 2 || (userId is >= 3 and <= 5
                && capability is "mod/assign:view" or "mod/assign:submit"));
    }
}

public class AssignmentApiTests(AsgFixture fixture) : IClassFixture<AsgFixture>
{
    [Fact]
    public async Task Json_response_disables_content_type_sniffing()
    {
        using var client = fixture.Client(3);
        using var response = await client.GetAsync("/api/v1/courses/1/assignments/can-create");
        response.EnsureSuccessStatusCode();
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
    }

    private CreateAssignment Request(bool confirmation = true) => new(1, "Sentetik ödev", "Açıklama", null, null, null, confirmation, ["text"]);
    private async Task<Assignment> Create(CreateAssignment? request = null)
    {
        using var teacher = fixture.Client(2);
        var response = await teacher.PostAsJsonAsync("/api/v1/courses/1/assignments", request ?? Request());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var assignment = (await response.Content.ReadFromJsonAsync<Assignment>())!;
        Assert.Equal($"/api/v1/assignments/{assignment.Id}", response.Headers.Location!.ToString());
        return assignment;
    }
    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public async Task Creation_permission_controls_course_link_and_direct_form(int userId, bool allowed)
    {
        using var client = fixture.Client(userId);
        const string path = "/courses/1/assignments";
        Assert.Equal(allowed, await client.GetFromJsonAsync<bool>("/api/v1" + path + "/can-create"));
        Assert.Equal(allowed, (await client.GetStringAsync(path)).Contains(path + "/new", StringComparison.Ordinal));
        Assert.Equal(allowed, (await client.GetStringAsync(path + "/new")).Contains("createAssignment", StringComparison.Ordinal));
        if (!allowed)
            await Error(await client.PostAsJsonAsync("/api/v1" + path, Request()), HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task Creation_event_is_opt_in_and_uses_the_persisted_assignment_id()
    {
        var silent = await Create();
        var notified = await Create(Request() with { NotifyStudents = true });
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MoodleDbContext>();
        var ids = await db.Database.SqlQueryRaw<int>("""
            SELECT ("Payload"->>'AssignmentId')::int AS "Value"
            FROM domain_events WHERE "Kind" = 'asg.assignment.created'
            """).ToListAsync();
        Assert.DoesNotContain(silent.Id, ids);
        Assert.Single(ids, id => id == notified.Id);
    }
    [Fact]
    public async Task Rolling_back_assignment_creation_also_removes_its_notification_event()
    {
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MoodleDbContext>();
        var store = scope.ServiceProvider.GetRequiredService<IAssignmentStore>();
        var assignment = new Assignment { CourseId = 1, SectionId = 1, Title = "Rollback" };

        Task<int> EventCount() => db.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM domain_events
            WHERE "Kind" = 'asg.assignment.created'
              AND ("Payload"->>'AssignmentId')::int = {assignment.Id}
            """).SingleAsync();

        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            await store.AddAsync(assignment, default, notifyActorId: 2);
            Assert.True(assignment.Id > 0);
            Assert.Equal(1, await EventCount());
            await transaction.RollbackAsync();
        }

        Assert.Equal(0, await EventCount());
        Assert.False(await db.Assignments.AnyAsync(a => a.Id == assignment.Id));
    }

    private static string Mine(int id) => $"/api/v1/assignments/{id}/my-submission";
    private static async Task Error(HttpResponseMessage response, HttpStatusCode status, string? code = null)
    {
        Assert.Equal(status, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(body);
        Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("error").GetProperty("message").GetString()));
        if (code is not null) Assert.Equal(code, json.RootElement.GetProperty("error").GetProperty("code").GetString());
        Assert.DoesNotContain("StackTrace", body); Assert.DoesNotContain("Npgsql", body);
    }
    [Fact]
    public async Task T_GRD_03_create_through_the_api_opens_the_grade_item_in_the_same_database()
    {
        var a = await Create(new(1, "Kalemli ödev", "", null, null, null, true, ["text"]));
        using var scope = fixture.Services.CreateScope();
        var item = await scope.ServiceProvider.GetRequiredService<GrdDbContext>().Items.AsNoTracking()
            .SingleAsync(x => x.AssignmentId == a.Id);
        Assert.Equal((1, "Kalemli ödev"), (item.CourseId, item.Name));
    }
    [Fact]
    public async Task T_ASG_02_ASG_FR_01_create_persists_and_student_sees_permissions()
    {
        var a = await Create();
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MoodleDbContext>();
        var stored = await db.Assignments.SingleAsync(x => x.Id == a.Id);
        Assert.Equal(1, stored.CourseId); Assert.Equal(1, stored.SectionId);
        using var student = fixture.Client();
        var view = await student.GetFromJsonAsync<AssignmentView>($"/api/v1/assignments/{a.Id}");
        Assert.True(view!.Permissions.CanSubmit); Assert.False(view.Permissions.CanGrade);
    }
    [Fact]
    public async Task T_ASG_02_ASG_FR_01_invalid_fields_dates_section_and_permission()
    {
        using var teacher = fixture.Client(2);
        foreach (var invalid in new[] { Request() with { Title = " " }, Request() with { SectionId = 9 },
            Request() with { OpensAt = fixture.Clock.Now, DueAt = fixture.Clock.Now.AddMinutes(-1) },
            Request() with { OpensAt = fixture.Clock.Now, CutoffAt = fixture.Clock.Now.AddMinutes(-1) },
            Request() with { DueAt = fixture.Clock.Now, CutoffAt = fixture.Clock.Now.AddMinutes(-1) },
            Request() with { EnabledSubmissionTypes = [] },
            Request() with { EnabledSubmissionTypes = ["text", "text"] },
            Request() with { EnabledSubmissionTypes = ["text", "unsupported"] },
            Request() with { EnabledSubmissionTypes = ["unsupported"] } })
            await Error(await teacher.PostAsJsonAsync("/api/v1/courses/1/assignments", invalid), HttpStatusCode.UnprocessableEntity);
        using var student = fixture.Client();
        await Error(await student.PostAsJsonAsync("/api/v1/courses/1/assignments", Request()), HttpStatusCode.Forbidden);
        await Error(await teacher.PostAsJsonAsync("/api/v1/courses/99/assignments", Request()), HttpStatusCode.NotFound);
    }
    [Fact]
    public async Task Deleted_course_receipt_does_not_block_writes_to_another_course()
    {
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MoodleDbContext>();
        var receipt = new AsgDeletedCourse { CourseId = 777, EventId = 777, DeletedAt = fixture.Clock.Now };
        db.DeletedCourses.Add(receipt);
        await db.SaveChangesAsync();
        try
        {
            var assignment = await Create();
            Assert.Equal(1, assignment.CourseId);
        }
        finally
        {
            db.DeletedCourses.Remove(receipt);
            await db.SaveChangesAsync();
        }
    }

    [Theory]
    [InlineData(true, "draft")] [InlineData(false, "submitted")]
    public async Task T_ASG_01_ASG_FR_02_ASG_BR_01_save_update_reopen_and_query(bool confirmation, string status)
    {
        var a = await Create(Request(confirmation));
        using var student = fixture.Client();
        var empty = await student.GetFromJsonAsync<MySubmission>(Mine(a.Id));
        Assert.Equal("notSubmitted", empty!.Status); Assert.Null(empty.Submission);
        var response = await student.PutAsJsonAsync(Mine(a.Id), new SaveSubmission("İlk metin", 0));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var first = (await response.Content.ReadFromJsonAsync<Submission>())!;
        Assert.Equal(status, first.Status);
        Assert.Equal(Mine(a.Id), response.Headers.Location?.OriginalString);
        var reopened = await student.GetFromJsonAsync<MySubmission>(response.Headers.Location);
        Assert.Equal(first.Id, reopened!.Submission!.Id);
        response = await student.PutAsJsonAsync(Mine(a.Id), new SaveSubmission("Güncel metin", first.Version));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var mine = (await student.GetFromJsonAsync<MySubmission>(Mine(a.Id)))!;
        Assert.Equal("Güncel metin", mine.Submission!.Text); Assert.Equal(2, mine.Submission.Version);
        using var scope = fixture.Services.CreateScope();
        var query = scope.ServiceProvider.GetRequiredService<IAssignmentQuery>();
        Assert.IsType<AssignmentQuery>(query);
        Assert.Equal(a.Title, (await query.FindAsync(a.Id))!.Title);
        Assert.Equal(!confirmation, await query.HasSubmittedAsync(a.Id, 3));
        Assert.Null(await query.FindAsync(int.MaxValue));
    }
    [Fact]
    public async Task T_ASG_01_ASG_FR_02_submit_and_prevent_further_edits()
    {
        var a = await Create(); using var student = fixture.Client();
        await student.PutAsJsonAsync(Mine(a.Id), new SaveSubmission("Taslak", 0));
        var url = $"/api/v1/assignments/{a.Id}";
        var draft = (await student.GetFromJsonAsync<AssignmentView>(url))!.Permissions;
        Assert.True(draft.CanSave);
        Assert.True(draft.CanSend);
        Assert.Null(draft.UnavailableReason);
        var response = await student.PostAsJsonAsync(Mine(a.Id) + "/submit", new SubmitSubmission(1));
        var submitted = (await student.GetFromJsonAsync<AssignmentView>(url))!.Permissions;
        Assert.False(submitted.CanSave);
        Assert.False(submitted.CanSend);
        Assert.False(string.IsNullOrWhiteSpace(submitted.UnavailableReason));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var sent = (await response.Content.ReadFromJsonAsync<Submission>())!;
        Assert.Equal("submitted", sent.Status); Assert.Equal(2, sent.Version);
        await Error(await student.PutAsJsonAsync(Mine(a.Id), new SaveSubmission("Değiştir", 2)), HttpStatusCode.Conflict, "already_submitted");
        await Error(await student.PostAsJsonAsync(Mine(a.Id) + "/submit", new SubmitSubmission(2)), HttpStatusCode.Conflict);
        using var scope = fixture.Services.CreateScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<IAssignmentQuery>().HasSubmittedAsync(a.Id, 3));
    }
    [Theory]
    [InlineData(-1, false)] [InlineData(0, true)] [InlineData(10, true)] [InlineData(11, false)]
    public async Task T_ASG_04_ASG_BR_02_real_database_window_boundaries(int offset, bool allowed)
    {
        var now = fixture.Clock.Now;
        var a = await Create(Request() with { OpensAt = now.AddSeconds(-offset), DueAt = now.AddSeconds(5-offset), CutoffAt = now.AddSeconds(10-offset) });
        using var student = fixture.Client();
        var response = await student.PutAsJsonAsync(Mine(a.Id), new SaveSubmission("Metin", 0));
        if (allowed) Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        else {
            await Error(response, HttpStatusCode.Conflict, "submission_closed");
            using var scope = fixture.Services.CreateScope();
            Assert.False(await scope.ServiceProvider.GetRequiredService<MoodleDbContext>().Submissions.AnyAsync(s => s.AssignmentId == a.Id));
        }
    }
    [Fact]
    public async Task T_ASG_04_ASG_BR_02_cutoff_rejects_update_and_submit_without_changes_extension_allows()
    {
        var a = await Create(); using var student = fixture.Client();
        await student.PutAsJsonAsync(Mine(a.Id), new SaveSubmission("Korunacak", 0));
        using (var scope = fixture.Services.CreateScope()) {
            var db = scope.ServiceProvider.GetRequiredService<MoodleDbContext>();
            (await db.Assignments.SingleAsync(x => x.Id == a.Id)).CutoffAt = fixture.Clock.Now.AddSeconds(-1);
            await db.SaveChangesAsync();
        }
        await Error(await student.PutAsJsonAsync(Mine(a.Id), new SaveSubmission("Kaybolmamalı", 1)), HttpStatusCode.Conflict);
        await Error(await student.PostAsJsonAsync(Mine(a.Id) + "/submit", new SubmitSubmission(1)), HttpStatusCode.Conflict);
        var mine = (await student.GetFromJsonAsync<MySubmission>(Mine(a.Id)))!;
        Assert.Equal("Korunacak", mine.Submission!.Text); Assert.Equal(1, mine.Submission.Version);
        using (var scope = fixture.Services.CreateScope()) {
            var db = scope.ServiceProvider.GetRequiredService<MoodleDbContext>();
            db.SubmissionRules.Add(new() { AssignmentId = a.Id, LearnerId = 3, ExtendedUntil = fixture.Clock.Now.AddMinutes(1) });
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.OK, (await student.PostAsJsonAsync(Mine(a.Id) + "/submit", new SubmitSubmission(1))).StatusCode);
    }
    [Fact]
    public async Task WBS2_version_conflict_two_concurrent_requests_one_winner()
    {
        var a = await Create(Request(false)); using var first = fixture.Client(); using var second = fixture.Client();
        var responses = await Task.WhenAll(first.PutAsJsonAsync(Mine(a.Id), new SaveSubmission("Bir", 0)),
            second.PutAsJsonAsync(Mine(a.Id), new SaveSubmission("İki", 0)));
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        await Error(Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict), HttpStatusCode.Conflict, "version_conflict");
        responses = await Task.WhenAll(first.PutAsJsonAsync(Mine(a.Id), new SaveSubmission("Üç", 1)),
            second.PutAsJsonAsync(Mine(a.Id), new SaveSubmission("Dört", 1)));
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        var winner = (await responses.Single(r => r.StatusCode == HttpStatusCode.OK).Content.ReadFromJsonAsync<Submission>())!;
        var mine = (await first.GetFromJsonAsync<MySubmission>(Mine(a.Id)))!;
        Assert.Equal(winner.Text, mine.Submission!.Text); Assert.Equal(2, mine.Submission.Version);
    }
    [Fact]
    public async Task T_ASG_03_ASG_FR_03_list_missing_filter_page_empty_and_access()
    {
        var a = await Create(Request(false)); using var student = fixture.Client(); using var teacher = fixture.Client(2);
        await student.PutAsJsonAsync(Mine(a.Id), new SaveSubmission("Özel metin listede olmamalı", 0));
        var url = $"/api/v1/assignments/{a.Id}/submissions";
        var page = (await teacher.GetFromJsonAsync<SubmissionPage>(url + "?limit=1"))!;
        Assert.Equal("submitted", page.Items.Single().Status); Assert.Equal(3, page.NextCursor);
        page = (await teacher.GetFromJsonAsync<SubmissionPage>(url + "?status=notSubmitted&cursor=3"))!;
        Assert.Equal(new[] { 4, 5 }, page.Items.Select(x => x.LearnerId)); Assert.Null(page.NextCursor);
        Assert.Empty((await teacher.GetFromJsonAsync<SubmissionPage>(url + "?status=draft"))!.Items);
        Assert.DoesNotContain("Özel metin", await teacher.GetStringAsync(url));
        await Error(await student.GetAsync(url), HttpStatusCode.Forbidden);
        await Error(await teacher.GetAsync(url + "?limit=0"), HttpStatusCode.UnprocessableEntity);
        await Error(await teacher.GetAsync("/api/v1/assignments/2147483647/submissions"), HttpStatusCode.NotFound);
    }
    [Fact]
    public async Task T_ASG_05_ASG_NFR_01_direct_api_owner_grader_other_student_and_anonymous()
    {
        var a = await Create(); using var owner = fixture.Client(); using var other = fixture.Client(4);
        using var teacher = fixture.Client(2); using var anonymous = fixture.Client(null);
        var saved = (await (await owner.PutAsJsonAsync(Mine(a.Id), new SaveSubmission("Gizli metin", 0))).Content.ReadFromJsonAsync<Submission>())!;
        var url = $"/api/v1/assignments/{a.Id}/submissions/{saved.Id}";
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await teacher.GetAsync(url)).StatusCode);
        await Error(await other.GetAsync(url), HttpStatusCode.NotFound);
        await Error(await anonymous.GetAsync(url), HttpStatusCode.Unauthorized);
        var otherMine = await other.GetFromJsonAsync<MySubmission>(Mine(a.Id) + "?learnerId=3");
        Assert.Null(otherMine!.Submission);
        var different = await Create();
        await Error(await teacher.GetAsync($"/api/v1/assignments/{different.Id}/submissions/{saved.Id}"), HttpStatusCode.NotFound);
    }
    [Fact]
    public async Task ASG_database_foreign_keys_unique_and_optimistic_token()
    {
        var a = await Create(); using var student = fixture.Client();
        await student.PutAsJsonAsync(Mine(a.Id), new SaveSubmission("Metin", 0));
        using var scope1 = fixture.Services.CreateScope(); using var scope2 = fixture.Services.CreateScope();
        var db1 = scope1.ServiceProvider.GetRequiredService<MoodleDbContext>(); var db2 = scope2.ServiceProvider.GetRequiredService<MoodleDbContext>();
        var s1 = await db1.Submissions.SingleAsync(s => s.AssignmentId == a.Id);
        var s2 = await db2.Submissions.SingleAsync(s => s.AssignmentId == a.Id);
        s1.Text = "Kazanan"; s1.Version++; await db1.SaveChangesAsync();
        s2.Text = "Kaybeden"; s2.Version++;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db2.SaveChangesAsync());
        db2.ChangeTracker.Clear();
        db2.Submissions.Add(new() { AssignmentId = a.Id, LearnerId = 3, Text = "Çift", Version = 1, UpdatedAt = fixture.Clock.Now });
        await Assert.ThrowsAsync<DbUpdateException>(() => db2.SaveChangesAsync());
        db2.ChangeTracker.Clear();
        db2.Submissions.Add(new() { AssignmentId = int.MaxValue, LearnerId = 3, Text = "Yetim", Version = 1, UpdatedAt = fixture.Clock.Now });
        await Assert.ThrowsAsync<DbUpdateException>(() => db2.SaveChangesAsync());
        Assert.False(db1.Database.HasPendingModelChanges());
    }
    [Fact]
    public async Task ASG_Blazor_pages_render_authorized_data_and_encode_submission_text()
    {
        var a = await Create(); using var owner = fixture.Client(); using var teacher = fixture.Client(2);
        var submission = (await (await owner.PutAsJsonAsync(Mine(a.Id), new SaveSubmission("<script>alert(1)</script>", 0))).Content.ReadFromJsonAsync<Submission>())!;
        foreach (var path in new[] { $"/assignments/{a.Id}", $"/assignments/{a.Id}/submit" })
        {
            var html = await owner.GetStringAsync(path);
            Assert.DoesNotContain("role=\"alert\"", html);
            Assert.Matches("<h1(?:\\s[^>]*)?>", html);
        }
        var list = WebUtility.HtmlDecode(await teacher.GetStringAsync($"/assignments/{a.Id}/submissions"));
        Assert.Contains("Draft", list); Assert.Contains("Not submitted", list);
        var detail = await teacher.GetStringAsync($"/assignments/{a.Id}/submissions/{submission.Id}");
        Assert.DoesNotContain("<script>alert", detail); Assert.Contains("&lt;script&gt;", detail);
        using var other = fixture.Client(4);
        Assert.DoesNotContain("alert(1)", await other.GetStringAsync($"/assignments/{a.Id}/submissions/{submission.Id}"));
        Assert.Contains("createAssignment", await teacher.GetStringAsync("/courses/1/assignments/new"));
    }
    private static string Antiforgery(string html)
    {
        var match = System.Text.RegularExpressions.Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, "SSR form must include an antiforgery token.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }
    [Fact]
    public async Task ASG_create_form_requires_a_course_section()
    {
        using var teacher = fixture.Client(2);
        var html = await teacher.GetStringAsync("/courses/3/assignments/new");
        Assert.Contains("Add a section to this course", html);
        Assert.DoesNotContain("assignment-section", html);
    }

    [Fact]
    public async Task ASG_create_form_rejects_a_section_from_another_course()
    {
        using var teacher = fixture.Client(2);
        const string path = "/courses/1/assignments/new";
        var token = Antiforgery(await teacher.GetStringAsync(path));
        var title = "Foreign " + Guid.NewGuid();
        var response = await teacher.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string> {
            ["__RequestVerificationToken"] = token, ["_handler"] = "createAssignment",
            ["Form.SectionId"] = "9", ["Form.Title"] = title
        }));
        Assert.Contains("Select a section in this course.", await response.Content.ReadAsStringAsync());
        using var scope = fixture.Services.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<MoodleDbContext>().Assignments.AnyAsync(a => a.Title == title));
    }

    [Fact]
    public async Task ASG_Blazor_create_form_posts_to_api_and_persists()
    {
        using var teacher = fixture.Client(2);
        var path = "/courses/1/assignments/new";
        var form = await teacher.GetStringAsync(path);
        Assert.Contains("Week one", form);
        Assert.DoesNotContain("Foreign section", form);
        var token = Antiforgery(form);
        var title = "SSR " + Guid.NewGuid();
        var response = await teacher.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string> {
            ["__RequestVerificationToken"] = token, ["_handler"] = "createAssignment",
            ["Form.SectionId"] = "1", ["Form.Title"] = title, ["Form.Instructions"] = "SSR metni",
            ["Form.RequiresConfirmation"] = "true"
        }));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Assignment created", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        using var scope = fixture.Services.CreateScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<MoodleDbContext>().Assignments.AnyAsync(a => a.Title == title));
    }
    [Fact]
    public async Task ASG_Blazor_submission_form_saves_conflict_preserves_input_and_confirmation_sends()
    {
        var a = await Create(); using var owner = fixture.Client();
        var path = $"/assignments/{a.Id}/submit";
        var token = Antiforgery(await owner.GetStringAsync(path));
        var response = await owner.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string> {
            ["__RequestVerificationToken"] = token, ["_handler"] = "saveSubmission",
            ["Form.Text"] = "UI taslak", ["Form.Version"] = "0"
        }));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Submission saved", WebUtility.HtmlDecode(html));
        token = Antiforgery(html);
        response = await owner.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string> {
            ["__RequestVerificationToken"] = token, ["_handler"] = "saveSubmission",
            ["Form.Text"] = "Korunacak kullanıcı metni", ["Form.Version"] = "0"
        }));
        html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Korunacak kullanıcı metni", html); Assert.Contains("latest version", html);
        token = Antiforgery(await owner.GetStringAsync(path));
        response = await owner.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string> {
            ["__RequestVerificationToken"] = token, ["_handler"] = "confirmSubmission",
            ["Confirmation.Version"] = "1", ["Confirmation.Confirmed"] = "true"
        }));
        Assert.Contains("Submission sent", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        Assert.Equal("submitted", (await owner.GetFromJsonAsync<MySubmission>(Mine(a.Id)))!.Status);
    }
    [Fact]
    public async Task ASG_malformed_json_returns_standard_400()
    {
        var a = await Create(); using var owner = fixture.Client();
        await Error(await owner.PutAsync(Mine(a.Id), new StringContent("{", System.Text.Encoding.UTF8, "application/json")), HttpStatusCode.BadRequest);
    }
    [Fact]
    public async Task ASG_seed_is_idempotent_and_preserves_existing_data()
    {
        using var scope = fixture.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<MoodleDbContext>();
        async Task Seed() => await AsgSeed.ApplyAsync(db, new Moodle.Infrastructure.Fakes.FakeCourseDirectory(),
            sp.GetRequiredService<ICourseSectionQuery>(), sp.GetRequiredService<IEnrolmentQuery>(), allowSyntheticFixture: true);
        await Seed();
        var count = await db.Assignments.CountAsync(); var submissions = await db.Submissions.CountAsync();
        await Seed();
        Assert.Equal(count, await db.Assignments.CountAsync()); Assert.Equal(submissions, await db.Submissions.CountAsync());
        var a = await db.Assignments.SingleAsync(x => x.Title == "SENG101 Ödev 2");
        Assert.Equal("draft", (await db.Submissions.SingleAsync(x => x.AssignmentId == a.Id)).Status);
    }
    [Fact]
    public async Task ASG_openapi_contains_all_seven_operations()
    {
        using var client = fixture.Client();
        using var doc = JsonDocument.Parse(await client.GetStringAsync("/api/v1/openapi.json"));
        var paths = doc.RootElement.GetProperty("paths");
        Assert.True(paths.GetProperty("/api/v1/courses/{courseId}/assignments").TryGetProperty("post", out _));
        Assert.True(paths.GetProperty("/api/v1/assignments/{id}").TryGetProperty("get", out _));
        Assert.True(paths.GetProperty("/api/v1/assignments/{id}/my-submission").TryGetProperty("get", out _));
        Assert.True(paths.GetProperty("/api/v1/assignments/{id}/my-submission").TryGetProperty("put", out _));
        Assert.True(paths.GetProperty("/api/v1/assignments/{id}/my-submission/submit").TryGetProperty("post", out _));
        Assert.True(paths.GetProperty("/api/v1/assignments/{id}/submissions").TryGetProperty("get", out _));
        Assert.True(paths.GetProperty("/api/v1/assignments/{id}/submissions/{submissionId}").TryGetProperty("get", out _));
    }
}
