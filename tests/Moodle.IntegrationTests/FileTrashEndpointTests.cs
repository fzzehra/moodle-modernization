using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Api.Files;
using Moodle.Application.Files;

namespace Moodle.IntegrationTests;

/// <summary>
/// Çöp kutusu ve geri yükleme uçları (WBS-4 §6; WBS-2 §3.6.4): listeleme, geri yükleme, ad çakışmasında 409,
/// süresi dolmuşta 410, yetkisizde 404, kota ve içerik (<c>OrphanedAt</c>) temizliği. Gerçek PostgreSQL.
/// </summary>
public sealed class FileTrashEndpointTests(FilesApiFixture fixture) : IClassFixture<FilesApiFixture>
{
    private static Stream Bytes(string text) => new MemoryStream(Encoding.UTF8.GetBytes(text));

    private static async Task<FileMeta> CommitPrivateAsync(WebApplicationFactory<Program> factory, HttpClient client,
        int userId, string name, string content)
    {
        using var scope = factory.Services.CreateScope();
        var files = scope.ServiceProvider.GetRequiredService<IFileService>();
        var draft = await files.CreateDraftAsync(userId);
        await files.AddToDraftAsync(userId, draft.DraftId, name, Bytes(content));
        var response = await client.PostAsJsonAsync($"/api/v1/file-areas/{userId}/user/private/0/commit",
            new CommitRequest(draft.DraftId, Replace: false));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Listed<FileMeta>>())!.Files.Single();
    }

    [Fact]
    public async Task Silinen_dosya_copte_listelenir_geri_yuklenir_ve_icerik_yeniden_kullanimda_sayilir()
    {
        using var factory = fixture.CreateFactory(userId: 301);
        using var client = factory.CreateClient();
        var content = "geri alınacak " + Guid.NewGuid();
        var file = await CommitPrivateAsync(factory, client, 301, "odev.txt", content);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/v1/files/{file.FileId}")).StatusCode);
        await using (var db = fixture.Database.CreateContext())
            Assert.NotNull((await db.Blobs.SingleAsync(b => b.ContentHash == file.ContentHash)).OrphanedAt);

        var trash = await client.GetFromJsonAsync<Listed<TrashedFile>>("/api/v1/file-areas/301/user/private/0/trash");
        var item = Assert.Single(trash!.Files);
        Assert.Equal((file.FileId, "odev.txt", false), (item.FileId, item.Name, item.NameTaken));
        Assert.Equal(item.DeletedAt.AddHours(24), item.PurgeAt);

        var restore = await client.PostAsync($"/api/v1/files/{file.FileId}/restore", null);
        Assert.Equal(HttpStatusCode.OK, restore.StatusCode);
        Assert.Equal(file.FileId, (await restore.Content.ReadFromJsonAsync<FileMeta>())!.FileId);

        Assert.Equal(content, await client.GetStringAsync($"/api/v1/files/{file.FileId}/content"));
        Assert.Empty((await client.GetFromJsonAsync<Listed<TrashedFile>>("/api/v1/file-areas/301/user/private/0/trash"))!.Files);
        Assert.Equal(file.SizeBytes, (await client.GetFromJsonAsync<QuotaResponse>("/api/v1/users/me/quota"))!.UsedBytes);
        await using (var db = fixture.Database.CreateContext())
            Assert.Null((await db.Blobs.SingleAsync(b => b.ContentHash == file.ContentHash)).OrphanedAt);

        // Etkin (çöpte olmayan) kayıt yeniden geri yüklenemez.
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync($"/api/v1/files/{file.FileId}/restore", null)).StatusCode);
    }

    [Fact]
    public async Task Ayni_adda_etkin_dosya_varsa_409_yeni_adla_geri_yuklenir()
    {
        using var factory = fixture.CreateFactory(userId: 302);
        using var client = factory.CreateClient();
        var old = await CommitPrivateAsync(factory, client, 302, "rapor.txt", "eski " + Guid.NewGuid());
        await client.DeleteAsync($"/api/v1/files/{old.FileId}");
        await CommitPrivateAsync(factory, client, 302, "rapor.txt", "yeni " + Guid.NewGuid());

        var trash = await client.GetFromJsonAsync<Listed<TrashedFile>>("/api/v1/file-areas/302/user/private/0/trash");
        var item = Assert.Single(trash!.Files);
        Assert.True(item.NameTaken);
        Assert.Equal("rapor (1).txt", item.SuggestedName);

        var conflict = await client.PostAsync($"/api/v1/files/{old.FileId}/restore", null);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Contains("file_name_conflict", await conflict.Content.ReadAsStringAsync());

        var wrongExtension = await client.PostAsJsonAsync($"/api/v1/files/{old.FileId}/restore", new RestoreRequest("rapor.pdf"));
        Assert.Equal(HttpStatusCode.BadRequest, wrongExtension.StatusCode);

        var renamed = await client.PostAsJsonAsync($"/api/v1/files/{old.FileId}/restore", new RestoreRequest(item.SuggestedName));
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        var listed = await client.GetFromJsonAsync<Listed<FileMeta>>("/api/v1/file-areas/302/user/private/0/files");
        Assert.Equal(["rapor (1).txt", "rapor.txt"], listed!.Files.Select(f => f.Name).Order().ToArray());
    }

    [Fact]
    public async Task Baskasinin_copu_ve_geri_yuklemesi_404_doner()
    {
        using var ownerFactory = fixture.CreateFactory(userId: 303);
        using var owner = ownerFactory.CreateClient();
        var file = await CommitPrivateAsync(ownerFactory, owner, 303, "gizli.txt", Guid.NewGuid().ToString());
        await owner.DeleteAsync($"/api/v1/files/{file.FileId}");

        using var strangerFactory = fixture.CreateFactory(userId: 304);
        using var stranger = strangerFactory.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync("/api/v1/file-areas/303/user/private/0/trash")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsync($"/api/v1/files/{file.FileId}/restore", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsync("/api/v1/files/999999999/restore", null)).StatusCode);
        // Kayıtsız bileşen: güvenli varsayılan reddeder.
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync("/api/v1/file-areas/1/yok/files/0/trash")).StatusCode);
    }

    [Fact]
    public async Task Bekleme_suresi_dolmus_kayit_listelenmez_ve_410_restore_expired()
    {
        using var factory = fixture.CreateFactory(userId: 305);
        using var client = factory.CreateClient();
        var file = await CommitPrivateAsync(factory, client, 305, "eski.txt", Guid.NewGuid().ToString());
        await client.DeleteAsync($"/api/v1/files/{file.FileId}");
        await using (var db = fixture.Database.CreateContext())
            await db.Entries.Where(e => e.Id == file.FileId)
                .ExecuteUpdateAsync(s => s.SetProperty(e => e.DeletedAt, DateTimeOffset.UtcNow.AddHours(-25)));

        Assert.Empty((await client.GetFromJsonAsync<Listed<TrashedFile>>("/api/v1/file-areas/305/user/private/0/trash"))!.Files);
        var response = await client.PostAsync($"/api/v1/files/{file.FileId}/restore", null);
        Assert.Equal(HttpStatusCode.Gone, response.StatusCode);
        Assert.Contains("restore_expired", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Taslaktan_silinen_dosya_geri_yuklenemez()
    {
        using var factory = fixture.CreateFactory(userId: 306);
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var files = scope.ServiceProvider.GetRequiredService<IFileService>();
        var draft = await files.CreateDraftAsync(306);
        var meta = await files.AddToDraftAsync(306, draft.DraftId, "taslak.txt", Bytes(Guid.NewGuid().ToString()));
        await files.DeleteFromDraftAsync(306, draft.DraftId, meta.FileId);

        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync($"/api/v1/files/{meta.FileId}/restore", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/file-areas/306/user/draft/{draft.DraftId}/trash")).StatusCode);
    }

    [Fact]
    public async Task Kota_asilacaksa_422_quota_exceeded()
    {
        using var factory = fixture.CreateFactory(userId: 307);
        using var client = factory.CreateClient();
        var first = await CommitPrivateAsync(factory, client, 307, "bir.txt", "birinci " + Guid.NewGuid());
        await client.DeleteAsync($"/api/v1/files/{first.FileId}");
        var second = await CommitPrivateAsync(factory, client, 307, "iki.txt", "ikinci " + Guid.NewGuid());

        await using var db = fixture.Database.CreateContext();
        var settings = await db.Settings.SingleAsync();
        var original = settings.UserQuotaBytes;
        settings.UserQuotaBytes = second.SizeBytes + first.SizeBytes - 1; // ikisi birlikte sığmaz
        await db.SaveChangesAsync();
        try
        {
            var response = await client.PostAsync($"/api/v1/files/{first.FileId}/restore", null);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            Assert.Contains("quota_exceeded", await response.Content.ReadAsStringAsync());
        }
        finally
        {
            settings.UserQuotaBytes = original;
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/v1/files/{first.FileId}/restore", null)).StatusCode);
    }

    [Fact]
    public async Task Ayni_kaydin_eszamanli_iki_geri_yuklemesinden_yalniz_biri_basarili()
    {
        using var factory = fixture.CreateFactory(userId: 308);
        using var client = factory.CreateClient();
        var file = await CommitPrivateAsync(factory, client, 308, "yaris.txt", Guid.NewGuid().ToString());
        await client.DeleteAsync($"/api/v1/files/{file.FileId}");

        var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => client.PostAsync($"/api/v1/files/{file.FileId}/restore", null)));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.NotFound], results.Select(r => r.StatusCode).Order().ToArray());
        var listed = await client.GetFromJsonAsync<Listed<FileMeta>>("/api/v1/file-areas/308/user/private/0/files");
        Assert.Single(listed!.Files);
    }

    private sealed record Listed<T>(IReadOnlyList<T> Files);
}
