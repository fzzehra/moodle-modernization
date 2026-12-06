using Moodle.Application.Errors;
using Moodle.Application.Files;

namespace Moodle.UnitTests;

/// <summary>Çöp kutusu ve geri yükleme kuralları (WBS-4 §6; WBS-2 §3.6.4).</summary>
public sealed class FileTrashRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
    private const int Retention = 24; // FileSetting varsayılanı

    [Fact]
    public void Taslak_alaninin_copu_yoktur_kalici_alanlarin_vardir()
    {
        Assert.False(FileTrashRules.HasTrash(new FileArea(5, "user", "draft", 9)));
        Assert.True(FileTrashRules.HasTrash(new FileArea(5, "user", "private", 0)));
        Assert.True(FileTrashRules.HasTrash(new FileArea(7, "course", "files", 0)));
    }

    [Fact]
    public void Geri_alma_suresi_temizlikle_ayni_sinirda_dolar()
    {
        var boundary = Now.AddHours(-Retention);
        Assert.False(FileTrashRules.IsRestorable(boundary, Retention, Now));          // temizlik bu kaydı siler
        Assert.True(FileTrashRules.IsRestorable(boundary.AddTicks(1), Retention, Now));
        Assert.Equal(Now, FileTrashRules.PurgeAt(boundary, Retention));
        Assert.Equal(FileRetentionRules.IsTrashExpired(boundary, Retention, Now), !FileTrashRules.IsRestorable(boundary, Retention, Now));
    }

    [Fact]
    public void Copte_olmayan_kayit_geri_yuklenemez()
    {
        Assert.False(FileTrashRules.IsRestorable(null, Retention, Now));
    }

    [Theory]
    [InlineData("rapor.pdf", null, "rapor.pdf")]
    [InlineData("rapor.pdf", "rapor.pdf", "rapor.pdf")]
    [InlineData("rapor.pdf", "rapor (1).pdf", "rapor (1).pdf")]
    [InlineData("rapor.pdf", "Yeni Rapor.PDF", "Yeni Rapor.PDF")]
    public void Yeni_ad_verilmezse_eski_ad_verilirse_ayni_uzantili_yeni_ad_kullanilir(string original, string? requested, string expected)
    {
        Assert.Equal(expected, FileTrashRules.RestoreName(original, requested));
    }

    [Theory]
    [InlineData("rapor.pdf", "rapor.txt")]   // uzantı değişemez (MIME yüklemede belirlendi)
    [InlineData("rapor.pdf", "rapor")]
    [InlineData("rapor.pdf", "a/b.pdf")]      // geçersiz karakter
    [InlineData("rapor.pdf", " ")]
    [InlineData(".", "klasor")]               // klasör kaydı yeniden adlandırılamaz
    public void Gecersiz_yeni_ad_400_invalid_name(string original, string requested)
    {
        var ex = Assert.Throws<AppException>(() => FileTrashRules.RestoreName(original, requested));
        Assert.Equal(("invalid_name", 400), (ex.Code, ex.StatusCode));
    }

    [Fact]
    public void Hata_kodlari_tasarimla_ayni()
    {
        Assert.Equal(("file_name_conflict", 409), (FileTrashRules.NameConflict("a.txt").Code, FileTrashRules.NameConflict("a.txt").StatusCode));
        Assert.Equal(("restore_expired", 410), (FileTrashRules.Expired().Code, FileTrashRules.Expired().StatusCode));
    }
}
