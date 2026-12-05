using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Api.Files;
using Moodle.Application.Files;

namespace Moodle.IntegrationTests;

/// <summary>
/// FILE-BUG-04 (takip, 05.12.2026): <see cref="Moodle.Infrastructure.Files.FileService"/>'in silme yolu
/// (<c>DeleteAsync</c>/<c>DeleteFromDraftAsync</c>, iç olarak <c>SoftDeleteAsync</c>) artık
/// <c>DraftUploadService</c> ve <c>FileMaintenanceService</c>'in kullandığı aynı içerik-hash'i tabanlı
/// <c>pg_advisory_xact_lock</c> anahtar uzayını paylaşıyor. Bu test gerçek bir ikinci Postgres oturumunun
/// aynı anahtarı tuttuğu sürece silme isteğinin gerçekten bloklandığını (yarışın artık mümkün olmadığını)
/// ve kilit serbest kalınca beklenen sonucun (son referans silinince <c>OrphanedAt</c> işaretlenmesi) oluştuğunu
/// doğrular. <see cref="FileCrossProcessTests"/>'teki ayrı-process kurgusunun aksine burada kilit DB
/// düzeyinde (aynı süreçte iki ayrı bağlantı) tutulur; <c>SoftDeleteAsync</c> diske dokunmadığından
/// (yalnızca <c>file_entry</c>/<c>file_blob</c> satırlarını değiştirir) ayrı süreç gerekmez.
/// </summary>
public sealed class FileDeleteBlobLockTests(FilesApiFixture fixture) : IClassFixture<FilesApiFixture>
{
    private static Stream Bytes(string text) => new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text));

    [Fact]
    public async Task Delete_waits_for_a_concurrent_holder_of_the_same_content_lock_then_orphans_the_blob()
    {
        using var factory = fixture.CreateFactory(userId: 901);
        using var scope = factory.Services.CreateScope();
        var files = scope.ServiceProvider.GetRequiredService<IFileService>();
        var draft = await files.CreateDraftAsync(901);
        var content = "kilit-testi-" + Guid.NewGuid();
        var meta = await files.AddToDraftAsync(901, draft.DraftId, "kilit.txt", Bytes(content));
        using var client = factory.CreateClient();
        var committed = await client.PostAsJsonAsync($"/api/v1/file-areas/901/user/private/0/commit", new CommitRequest(draft.DraftId));
        committed.EnsureSuccessStatusCode();
        var fileId = meta.FileId;
        var hash = meta.ContentHash;
        var key = BinaryPrimitives.ReadInt64BigEndian(Convert.FromHexString(hash));

        // Başka bir oturum (ayrı DbContext/bağlantı), tıpkı DraftUploadService/FileMaintenanceService'in
        // yaptığı gibi, aynı içerik anahtarını tutan açık bir transaction başlatır ve serbest bırakmaz.
        await using var holder = fixture.Database.CreateContext();
        await using var holderTx = await holder.Database.BeginTransactionAsync();
        await holder.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({key})");

        var deleteTask = client.DeleteAsync($"/api/v1/files/{fileId}");

        // DeleteAsync'in gerçekten bloklandığını (yarışın mümkün olmadığını) pg_stat_activity üzerinden doğrula.
        await AssertWaitingOnAdvisoryLockAsync();
        Assert.False(deleteTask.IsCompleted, "Silme isteği eşzamanlı kilit tutulurken tamamlanmamalıydı.");

        await holderTx.CommitAsync(); // kilidi bırak

        var response = await deleteTask.WaitAsync(TimeSpan.FromSeconds(15));
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        await using var check = fixture.Database.CreateContext();
        Assert.NotNull((await check.Blobs.SingleAsync(b => b.ContentHash == hash)).OrphanedAt);
    }

    private async Task AssertWaitingOnAdvisoryLockAsync()
    {
        await using var observer = fixture.Database.CreateContext();
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            var count = await observer.Database.SqlQuery<int>($"""
                SELECT count(*)::int AS "Value" FROM pg_stat_activity
                WHERE datname = current_database() AND wait_event_type = 'Lock'
                  AND query LIKE 'SELECT pg_advisory%lock%'
                """).SingleAsync();
            if (count > 0) return;
            await Task.Delay(25);
        }
        throw new TimeoutException("Silme isteği beklenen içerik kilidinde beklemeye girmedi.");
    }
}
