using Moodle.Web.Home;

namespace Moodle.UnitTests;

/// <summary>Ders illüstrasyonu eşlemesi: ad, kısa ad, kategori; Türkçe büyük/küçük harf; eşleşmeyen genel illüstrasyon alır.</summary>
public sealed class CourseArtTests
{
    [Theory]
    [InlineData("Programlamaya Giriş", "SENG101", "Yazılım Mühendisliği", CourseArtKind.Programming)]
    [InlineData("Veritabanı Sistemleri", "CENG301", "Bilgisayar Mühendisliği", CourseArtKind.Database)]
    [InlineData("Veri Yapıları", "SENG201", "Yazılım Mühendisliği", CourseArtKind.DataStructures)]
    [InlineData("VERİTABANI SİSTEMLERİ", "X", null, CourseArtKind.Database)]
    [InlineData("VERI YAPILARI", "X", null, CourseArtKind.DataStructures)]
    [InlineData("PROGRAMLAMAYA GİRİŞ", "X", null, CourseArtKind.Programming)]
    [InlineData("Introduction to Databases", "DB1", null, CourseArtKind.Database)]
    [InlineData("Database Systems", "DB1", null, CourseArtKind.Database)]
    [InlineData("Data Structures and Algorithms", "CS2", null, CourseArtKind.DataStructures)]
    [InlineData("Software Testing", "SENG301", null, CourseArtKind.Programming)]
    public void Course_art_follows_the_name_table(string fullName, string shortName, string? category, CourseArtKind expected) =>
        Assert.Equal(expected, CourseArt.Pick(fullName, shortName, category));

    [Theory]
    [InlineData("Tarih", "HIST1", "Sosyal Bilimler")]
    [InlineData("Street Photography", "ART2", null)]   // "tree" sözcük içinde eşleşmez
    [InlineData("Decode the Past", "ART3", "")]       // "code" sözcük içinde eşleşmez
    [InlineData("", "", null)]
    public void Unmatched_courses_get_the_general_art(string fullName, string shortName, string? category) =>
        Assert.Equal(CourseArtKind.General, CourseArt.Pick(fullName, shortName, category));

    [Fact]
    public void Category_is_only_a_fallback_after_name_and_short_name()
    {
        Assert.Equal(CourseArtKind.Programming, CourseArt.Pick("Genel Konular", "GK1", "Yazılım Mühendisliği"));
        Assert.Equal(CourseArtKind.Database, CourseArt.Pick("Veritabanı Sistemleri", "CENG301", "Yazılım Mühendisliği"));
        Assert.Equal(CourseArtKind.Programming, CourseArt.Pick("Genel", "Programming 1", null));
    }

    [Fact]
    public void Database_wins_over_the_broader_programming_words()
    {
        Assert.Equal(CourseArtKind.Database, CourseArt.Pick("Veritabanı Programlama", "DB", null));
        Assert.Equal(CourseArtKind.DataStructures, CourseArt.Pick("Veri Yapıları ve Programlama", "DS", null));
    }
}
