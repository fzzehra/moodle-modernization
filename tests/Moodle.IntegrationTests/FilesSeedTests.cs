using Microsoft.EntityFrameworkCore;
using Moodle.Application.Files;
using Moodle.Application.Seeding;
using Moodle.Infrastructure.Fakes;
using Moodle.Infrastructure.Files;

namespace Moodle.IntegrationTests;

public sealed class FilesSeedTests(FilesPostgresFixture fixture) : IClassFixture<FilesPostgresFixture>
{
    private static FileService BuildService(FilesDbContext db)
    {
        var store=new FakeFileStore();
        return new(db,store,new FilePolicyRegistry([new UserFilePolicy()]),TimeProvider.System,
            new DraftUploadService(db,store,new CleanTestScanner(),new UploadLimits(),TimeProvider.System));
    }

    [Fact]
    public async Task Ornek_dosya_yuklenir_ve_tekrar_calistirma_mevcut_dosyalara_dokunmaz()
    {
        var data = SampleDataset.Create();
        var ownerId = data.UserId("ogretmen1");

        await using (var db = fixture.CreateContext())
            await new FilesSeedContributor(BuildService(db)).SeedAsync(data);
        long firstId;
        await using (var db = fixture.CreateContext())
        {
            firstId = (await db.Entries.SingleAsync(e => e.OwnerUserId == ownerId)).Id;
            // Öğretmenin kendi eklediği dosya da ikinci çalıştırmada yerinde kalmalı.
            var service = BuildService(db);
            var draft = await service.CreateDraftAsync(ownerId);
            await service.AddToDraftAsync(ownerId, draft.DraftId, "kendi-notum.txt", new MemoryStream([1, 2, 3]));
            await service.CommitAsync(ownerId, draft.DraftId, new FileArea(ownerId, "user", "private", 0), replace: false);
        }
        await using (var db = fixture.CreateContext())
            await new FilesSeedContributor(BuildService(db)).SeedAsync(data);

        await using var check = fixture.CreateContext();
        // Silinmiş kayıtlar da okunur: ikinci çalıştırma ne kopya ne çöp üretmeli.
        var all = await check.Entries.Where(e => e.OwnerUserId == ownerId).OrderBy(e => e.Id).ToListAsync();
        Assert.Equal(["performans-ornek.txt", "kendi-notum.txt"], all.Select(e => e.Name));
        Assert.All(all, e => Assert.Null(e.DeletedAt));
        var entry = all[0];
        Assert.Equal(firstId, entry.Id);
        Assert.Equal("user", entry.Component);
        Assert.Equal("private", entry.Area);
        Assert.True(entry.SizeBytes > 190 * 1024, $"Beklenenden küçük: {entry.SizeBytes} bayt");
    }
}
