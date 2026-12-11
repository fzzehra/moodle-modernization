using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Moodle.Web.Files;
using Moodle.Web.Pages;
using static Moodle.UnitTests.FileWebTestSupport;

namespace Moodle.UnitTests;

/// <summary>FILE çöp kutusu arayüzü (WBS-4 §6): FileTrash bileşeni ve ders dosyaları çöp kutusu sayfası.</summary>
public sealed class FileTrashBlazorTests
{
    private const string TrashPath = AreaPath + "/trash";
    private static readonly DateTimeOffset Deleted = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    private static readonly TrashedFileItem OldNotes =
        new(1, "SENG101 Ders Notları.pdf", "/", 1536, "application/pdf", Deleted, Deleted.AddHours(24), false, null);
    private static readonly TrashedFileItem Duplicate =
        new(2, "hafta2.pptx", "/", 2048, "application/octet-stream", Deleted, Deleted.AddHours(24), true, "hafta2 (1).pptx");

    private static HttpResponseMessage Trash(params TrashedFileItem[] files) => Json(new TrashListResponse([.. files]));

    private static FileItem Restored(long id, string name) =>
        new(id, name, "/", 1536, "application/pdf", new string('a', 64), 3, Deleted);

    private static IRenderedComponent<FileTrash> Render(BunitContext context) =>
        context.Render<FileTrash>(p => p.Add(x => x.Area, Area));

    [Fact]
    public async Task FILE_cop_kutusu_ad_boyut_silinme_ve_kalici_silinme_zamanini_gosterir()
    {
        using var handler = Handler(r => r.PathAndQuery == TrashPath ? Trash(OldNotes, Duplicate) : Default(r));
        await using var context = Context(handler);
        var trash = Render(context);

        trash.WaitForAssertion(() => Assert.Equal(2, trash.FindAll("tbody tr").Count));
        var first = trash.Find("tr[data-file-id='1']");
        Assert.Contains("1.5 KB", first.TextContent);
        Assert.Contains("12/7/2026 10:00 AM UTC", first.TextContent);
        Assert.Equal("12/8/2026 10:00 AM UTC", first.QuerySelector("[data-testid=purge-at]")!.TextContent);
        Assert.Empty(first.QuerySelectorAll("[data-testid=restore-name]"));
        Assert.Equal("Restore", first.QuerySelector("[data-testid=restore]")!.TextContent);
        Assert.Equal(new FileWebRequest("GET", TrashPath, null), Assert.Single(handler.Requests));
    }

    [Fact]
    public async Task FILE_cop_kutusu_bossa_bos_mesaji_gosterir()
    {
        using var handler = Handler(_ => Trash());
        await using var context = Context(handler);
        var trash = Render(context);

        trash.WaitForAssertion(() => Assert.Contains("The trash is empty", trash.Find("[data-testid=trash-empty]").TextContent));
        Assert.Empty(trash.FindAll("table"));
    }

    [Fact]
    public async Task FILE_geri_al_eski_adla_istek_atar_ve_listeyi_yeniler()
    {
        var restored = false;
        using var handler = Handler(r => (r.Method, r.PathAndQuery) switch
        {
            ("POST", "/api/v1/files/1/restore") => SetRestored(),
            ("GET", TrashPath) => restored ? Trash(Duplicate) : Trash(OldNotes, Duplicate),
            _ => Error(HttpStatusCode.NotFound, "not_found"),
        });
        HttpResponseMessage SetRestored() { restored = true; return Json(Restored(1, OldNotes.Name)); }
        await using var context = Context(handler);
        var trash = Render(context);
        trash.WaitForAssertion(() => Assert.Equal(2, trash.FindAll("[data-testid=restore]").Count));

        await trash.Find("tr[data-file-id='1'] [data-testid=restore]").ClickAsync(new MouseEventArgs());

        trash.WaitForAssertion(() => Assert.Contains("\"SENG101 Ders Notları.pdf\" restored.", trash.Markup));
        Assert.Empty(trash.FindAll("tr[data-file-id='1']"));
        using var body = JsonDocument.Parse(Assert.Single(handler.Requests, r => r.Method == "POST").Body!);
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("name").ValueKind);
    }

    [Fact]
    public async Task FILE_ad_cakismasinda_onerilen_ad_hazir_gelir_ve_degistirilen_adla_geri_alinir()
    {
        using var handler = Handler(r => (r.Method, r.PathAndQuery) switch
        {
            ("POST", "/api/v1/files/2/restore") => Json(Restored(2, "hafta2-eski.pptx")),
            ("GET", TrashPath) => Trash(Duplicate),
            _ => Error(HttpStatusCode.NotFound, "not_found"),
        });
        await using var context = Context(handler);
        var trash = Render(context);
        trash.WaitForAssertion(() => Assert.NotEmpty(trash.FindAll("[data-testid=restore-name]")));

        Assert.Contains("an active file with this name exists", trash.Find("[data-testid=name-taken]").TextContent);
        Assert.Equal("hafta2 (1).pptx", trash.Find("[data-testid=restore-name]").GetAttribute("value"));
        Assert.Equal("Restore with new name", trash.Find("[data-testid=restore]").TextContent);

        await trash.Find("[data-testid=restore-name]").ChangeAsync(new ChangeEventArgs { Value = "  hafta2-eski.pptx " });
        await trash.Find("[data-testid=restore]").ClickAsync(new MouseEventArgs());

        trash.WaitForAssertion(() => Assert.Contains("\"hafta2.pptx\" restored as \"hafta2-eski.pptx\".", trash.Markup));
        using var body = JsonDocument.Parse(Assert.Single(handler.Requests, r => r.Method == "POST").Body!);
        Assert.Equal("hafta2-eski.pptx", body.RootElement.GetProperty("name").GetString());
    }

    [Fact]
    public async Task FILE_bos_yeni_adla_geri_al_dugmesi_kapali()
    {
        using var handler = Handler(_ => Trash(Duplicate));
        await using var context = Context(handler);
        var trash = Render(context);
        trash.WaitForAssertion(() => Assert.NotEmpty(trash.FindAll("[data-testid=restore-name]")));

        await trash.Find("[data-testid=restore-name]").ChangeAsync(new ChangeEventArgs { Value = "   " });

        Assert.True(trash.Find("[data-testid=restore]").HasAttribute("disabled"));
    }

    [Fact]
    public async Task FILE_409_ad_cakismasi_mesaj_gosterir_ve_liste_yeni_ad_alaniyla_yenilenir()
    {
        var conflict = false;
        using var handler = Handler(r => (r.Method, r.PathAndQuery) switch
        {
            ("POST", "/api/v1/files/1/restore") => SetConflict(),
            ("GET", TrashPath) => conflict
                ? Trash(OldNotes with { NameTaken = true, SuggestedName = "SENG101 Ders Notları (1).pdf" })
                : Trash(OldNotes),
            _ => Error(HttpStatusCode.NotFound, "not_found"),
        });
        HttpResponseMessage SetConflict() { conflict = true; return Error(HttpStatusCode.Conflict, "file_name_conflict"); }
        await using var context = Context(handler);
        var trash = Render(context);
        trash.WaitForAssertion(() => Assert.NotEmpty(trash.FindAll("[data-testid=restore]")));

        await trash.Find("[data-testid=restore]").ClickAsync(new MouseEventArgs());

        trash.WaitForAssertion(() => Assert.Contains("An active file with this name exists", trash.Find("[role=alert]").TextContent));
        Assert.Equal("file_name_conflict", trash.Find("[role=alert]").GetAttribute("data-error-code"));
        Assert.Equal("SENG101 Ders Notları (1).pdf", trash.Find("[data-testid=restore-name]").GetAttribute("value"));
        Assert.DoesNotContain("Password=private detail", trash.Markup);
    }

    [Fact]
    public async Task FILE_410_suresi_dolan_kayit_mesaj_verir_ve_listeden_duser()
    {
        var expired = false;
        using var handler = Handler(r => (r.Method, r.PathAndQuery) switch
        {
            ("POST", "/api/v1/files/1/restore") => SetExpired(),
            ("GET", TrashPath) => expired ? Trash(Duplicate) : Trash(OldNotes, Duplicate),
            _ => Error(HttpStatusCode.NotFound, "not_found"),
        });
        HttpResponseMessage SetExpired() { expired = true; return Error(HttpStatusCode.Gone, "restore_expired"); }
        await using var context = Context(handler);
        var trash = Render(context);
        trash.WaitForAssertion(() => Assert.Equal(2, trash.FindAll("tbody tr").Count));

        await trash.Find("tr[data-file-id='1'] [data-testid=restore]").ClickAsync(new MouseEventArgs());

        trash.WaitForAssertion(() => Assert.Contains("The restore period has expired", trash.Find("[role=alert]").TextContent));
        Assert.Empty(trash.FindAll("tr[data-file-id='1']"));
        Assert.Single(trash.FindAll("tbody tr"));
    }

    [Fact]
    public async Task FILE_422_kota_asimi_sunucu_mesajini_gosterir_kayit_cope_kalir()
    {
        using var handler = Handler(r => (r.Method, r.PathAndQuery) switch
        {
            ("POST", "/api/v1/files/1/restore") => Error(HttpStatusCode.UnprocessableEntity, "quota_exceeded", "Kullanıcı kotası aşıldı."),
            ("GET", TrashPath) => Trash(OldNotes),
            _ => Error(HttpStatusCode.NotFound, "not_found"),
        });
        await using var context = Context(handler);
        var trash = Render(context);
        trash.WaitForAssertion(() => Assert.NotEmpty(trash.FindAll("[data-testid=restore]")));

        await trash.Find("[data-testid=restore]").ClickAsync(new MouseEventArgs());

        trash.WaitForAssertion(() => Assert.Contains("Kullanıcı kotası aşıldı.", trash.Find("[role=alert]").TextContent));
        Assert.NotEmpty(trash.FindAll("tr[data-file-id='1']"));
        Assert.False(trash.Find("[data-testid=restore]").HasAttribute("disabled"));
    }

    [Fact]
    public async Task FILE_yetkisiz_geri_alma_404_duğmeleri_gizler_liste_kalir()
    {
        using var handler = Handler(r => (r.Method, r.PathAndQuery) switch
        {
            ("POST", "/api/v1/files/1/restore") => Error(HttpStatusCode.NotFound, "not_found"),
            ("GET", TrashPath) => Trash(OldNotes),
            _ => Error(HttpStatusCode.NotFound, "not_found"),
        });
        await using var context = Context(handler);
        var trash = Render(context);
        trash.WaitForAssertion(() => Assert.NotEmpty(trash.FindAll("[data-testid=restore]")));

        await trash.Find("[data-testid=restore]").ClickAsync(new MouseEventArgs());

        trash.WaitForAssertion(() => Assert.Empty(trash.FindAll("[data-testid=restore]")));
        Assert.Contains("do not have permission", trash.Find("[role=alert]").TextContent);
        Assert.DoesNotContain("Action", trash.Find("thead").TextContent);
        Assert.NotEmpty(trash.FindAll("tr[data-file-id='1']"));
    }

    [Fact]
    public async Task FILE_baska_biri_geri_aldiysa_404_liste_guncellenir_hata_gosterilmez()
    {
        var calls = 0;
        using var handler = Handler(r => (r.Method, r.PathAndQuery) switch
        {
            ("POST", "/api/v1/files/1/restore") => Error(HttpStatusCode.NotFound, "not_found"),
            ("GET", TrashPath) => ++calls == 1 ? Trash(OldNotes) : Trash(),
            _ => Error(HttpStatusCode.NotFound, "not_found"),
        });
        await using var context = Context(handler);
        var trash = Render(context);
        trash.WaitForAssertion(() => Assert.NotEmpty(trash.FindAll("[data-testid=restore]")));

        await trash.Find("[data-testid=restore]").ClickAsync(new MouseEventArgs());

        trash.WaitForAssertion(() => Assert.Contains("no longer in the trash", trash.Markup));
        Assert.Empty(trash.FindAll("[role=alert]"));
        Assert.NotEmpty(trash.FindAll("[data-testid=trash-empty]"));
    }

    [Theory]
    [InlineData(401, "not_authenticated", "need to log in")]
    [InlineData(503, "auth_not_ready", "AUTH")]
    public async Task FILE_cop_kutusu_yuklenemezse_hata_ve_yeniden_dene_gosterir(int status, string code, string text)
    {
        using var handler = Handler(_ => Error((HttpStatusCode)status, code));
        await using var context = Context(handler);
        var trash = Render(context);

        trash.WaitForAssertion(() => Assert.Contains(text, trash.Find("[role=alert]").TextContent));
        Assert.Empty(trash.FindAll("table"));
        Assert.NotEmpty(trash.FindAll("[role=alert] button"));
    }

    [Fact]
    public async Task FILE_ders_cop_kutusu_sayfasi_baslik_gezinme_ve_alan_istegi()
    {
        using var handler = Handler(_ => Trash(OldNotes));
        await using var context = Context(handler);
        var page = context.Render<CourseFileTrash>(p => p.Add(x => x.CourseId, 7));

        page.WaitForAssertion(() => Assert.Single(page.FindAll("tbody tr")));
        Assert.Equal("Trash", page.Find("h1").TextContent);
        Assert.NotNull(page.Find("nav a[href='courses/7/files']"));
        Assert.Equal(TrashPath, Assert.Single(handler.Requests).PathAndQuery);
    }

    [Fact]
    public async Task FILE_ders_dosyalari_sayfasi_cop_kutusuna_baglanir()
    {
        using var handler = Handler();
        await using var context = Context(handler);
        var page = context.Render<CourseFiles>(p => p.Add(x => x.CourseId, 7));

        Assert.Equal("courses/7/files/trash", page.Find("[data-testid=trash-link]").GetAttribute("href"));
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, "file_name_conflict", "Enter a new name")]
    [InlineData(HttpStatusCode.Gone, "restore_expired", "restore period has expired")]
    [InlineData(HttpStatusCode.BadRequest, "invalid_name", "keeps the extension")]
    public async Task FILE_geri_alma_hatalari_anlasilir_Turkce_mesaja_cevrilir(HttpStatusCode status, string code, string text)
    {
        using var handler = Handler(_ => Error(status, code));
        using var client = Client(handler);

        var ex = await Assert.ThrowsAsync<FileApiException>(() => client.RestoreAsync(1, "x.pdf"));
        Assert.Equal(code, ex.Code);
        Assert.Contains(text, ex.Message);
        Assert.DoesNotContain("Password", ex.Message);
        Assert.Equal(new FileWebRequest("POST", "/api/v1/files/1/restore", "{\"name\":\"x.pdf\"}"), Assert.Single(handler.Requests));
    }
}
