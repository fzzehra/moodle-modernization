using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Moodle.Api.Auth;
using Moodle.Domain.Auth;
using static Moodle.IntegrationTests.CrsApiTestSupport;

namespace Moodle.IntegrationTests;

/// <summary>
/// YZ destekli (Claude Code): AUTH-BR-02, 04 ve 05'in PostgreSQL kanıtı. Giriş denemeleri gerçek HTTP
/// ucu, gerçek Identity ve gerçek PostgreSQL ile yapılır; <c>auth_security_events</c> tablosu ayrı bir
/// bağlamla okunur. Birim düzeyindeki karşılıklar <c>AuthBusinessRuleTests</c> içindedir.
/// </summary>
public sealed class AuthSecurityEventPostgresTests(AuthPostgresFixture fixture) : IClassFixture<AuthPostgresFixture>
{
    private const string Password = "parola1234";

    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}";

    private async Task<List<SecurityEvent>> EventsForAsync(params string[] usernames)
    {
        await using var db = fixture.CreateContext();
        return await db.SecurityEvents.AsNoTracking()
            .Where(e => usernames.Contains(e.AttemptedUsername))
            .OrderBy(e => e.Id)
            .ToListAsync();
    }

    // AUTH-BR-04: bilinmeyen kullanıcı, yanlış parola ve askıdaki hesap başarısız deneme olarak yazılır;
    // hiçbiri oturum açmaz.
    [Fact]
    public async Task AUTH_BR_04_Failed_login_attempts_are_persisted_without_creating_a_session()
    {
        var factory = fixture.CreateFactory();
        var active = Unique("ogrenci");
        var suspended = Unique("askida");
        var unknown = Unique("yok");
        var activeUser = await AuthPostgresFixture.SeedUserAsync(factory, active, Password);
        var suspendedUser = await AuthPostgresFixture.SeedUserAsync(factory, suspended, Password, suspended: true);
        using var client = factory.CreateClient();
        var before = DateTimeOffset.UtcNow.AddSeconds(-5);

        foreach (var (username, password) in new[] { (unknown, "yanlis"), (active, "yanlis"), (suspended, Password) })
            await AssertErrorAsync(
                await client.PostAsJsonAsync("/api/v1/auth/login", new { username, password }),
                HttpStatusCode.Unauthorized, "invalid_credentials");

        var session = (await (await client.GetAsync("/api/v1/auth/session")).Content.ReadFromJsonAsync<SessionResponse>())!;
        Assert.False(session.Authenticated);

        var events = await EventsForAsync(unknown, active, suspended);
        Assert.Equal(3, events.Count);
        Assert.All(events, e => Assert.Equal(SecurityEventType.LoginFailed, e.EventType));
        Assert.All(events, e => Assert.InRange(e.OccurredAt, before, DateTimeOffset.UtcNow.AddSeconds(5)));
        Assert.Null(events.Single(e => e.AttemptedUsername == unknown).UserId);
        Assert.Equal(activeUser.Id, events.Single(e => e.AttemptedUsername == active).UserId);
        Assert.Equal(suspendedUser.Id, events.Single(e => e.AttemptedUsername == suspended).UserId);
    }

    // AUTH-BR-02: silinmiş hesap doğru parolayla da giriş yapamaz ve var olmayan kullanıcıyla aynı yanıtı alır.
    [Fact]
    public async Task AUTH_BR_02_Deleted_account_is_rejected_like_an_unknown_user()
    {
        var factory = fixture.CreateFactory();
        var deleted = Unique("silinmis");
        var deletedUser = await AuthPostgresFixture.SeedUserAsync(factory, deleted, Password, deleted: true);
        using var client = factory.CreateClient();

        var deletedResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new { username = deleted, password = Password });
        var unknownResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new { username = Unique("yok"), password = Password });

        await AssertErrorAsync(deletedResponse, HttpStatusCode.Unauthorized, "invalid_credentials");
        Assert.Equal(await unknownResponse.Content.ReadAsStringAsync(), await deletedResponse.Content.ReadAsStringAsync());
        var session = (await (await client.GetAsync("/api/v1/auth/session")).Content.ReadFromJsonAsync<SessionResponse>())!;
        Assert.False(session.Authenticated);
        var e = Assert.Single(await EventsForAsync(deleted));
        Assert.Equal(SecurityEventType.LoginFailed, e.EventType);
        Assert.Equal(deletedUser.Id, e.UserId);
    }

    // AUTH-BR-04 ile AUTH-BR-03 birlikte: kilitlenmeye kadar her deneme kaydedilir, kilitli hesaba
    // doğru parolayla yapılan deneme ayrı türle yazılır.
    [Fact]
    public async Task AUTH_BR_04_Attempts_up_to_and_after_lockout_are_persisted()
    {
        var factory = fixture.CreateFactory();
        var username = Unique("ogrenci");
        await AuthPostgresFixture.SeedUserAsync(factory, username, Password);
        using var client = factory.CreateClient();

        for (var i = 0; i < 5; i++)
            await client.PostAsJsonAsync("/api/v1/auth/login", new { username, password = "yanlis" });
        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/v1/auth/login", new { username, password = Password }),
            HttpStatusCode.Unauthorized, "account_locked");

        var types = (await EventsForAsync(username)).Select(e => e.EventType).ToList();
        Assert.Equal(
            [.. Enumerable.Repeat(SecurityEventType.LoginFailed, 4),
             SecurityEventType.LoginRejectedLockedOut, SecurityEventType.LoginRejectedLockedOut],
            types);
    }

    // AUTH-BR-05: başarılı girişte oturum açılır ve giriş kaydı yazılır; çıkış da kaydedilir.
    [Fact]
    public async Task AUTH_BR_05_Successful_login_creates_a_session_and_persists_the_login_event()
    {
        var factory = fixture.CreateFactory();
        var username = Unique("ogrenci");
        var user = await AuthPostgresFixture.SeedUserAsync(factory, username, Password);
        using var client = factory.CreateClient();

        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { username, password = Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var session = (await (await client.GetAsync("/api/v1/auth/session")).Content.ReadFromJsonAsync<SessionResponse>())!;
        Assert.True(session.Authenticated);
        Assert.Equal(username, session.Username);

        var loginEvent = Assert.Single(await EventsForAsync(username));
        Assert.Equal(SecurityEventType.LoginSucceeded, loginEvent.EventType);
        Assert.Equal(user.Id, loginEvent.UserId);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/v1/auth/logout", null)).StatusCode);
        await using var db = fixture.CreateContext();
        var logout = await db.SecurityEvents.AsNoTracking()
            .Where(e => e.UserId == user.Id && e.EventType == SecurityEventType.LoggedOut)
            .ToListAsync();
        Assert.Single(logout);
    }

    // AUTH-BR-04, 05: olay türü veritabanında okunabilir metin olarak saklanır (EF değer dönüştürücüsü).
    [Fact]
    public async Task AUTH_BR_04_05_Event_type_is_stored_as_text_in_PostgreSQL()
    {
        var factory = fixture.CreateFactory();
        var username = Unique("ogrenci");
        await AuthPostgresFixture.SeedUserAsync(factory, username, Password);
        using var client = factory.CreateClient();
        await client.PostAsJsonAsync("/api/v1/auth/login", new { username, password = "yanlis" });

        await using var db = fixture.CreateContext();
        var stored = await db.Database
            .SqlQuery<string>($"SELECT \"EventType\" AS \"Value\" FROM auth_security_events WHERE \"AttemptedUsername\" = {username}")
            .ToListAsync();
        Assert.Equal(["LoginFailed"], stored);
    }
}
