using System.Text;
using System.Text.RegularExpressions;

namespace Moodle.Web.Home;

public enum CourseArtKind { General, Programming, Database, DataStructures }

/// <summary>
/// Ders için dekoratif illüstrasyon seçimi: ders adı, kısa ad ve kategori adına göre basit anahtar sözcük tablosu.
/// Eşleşmeyenler genel (kitap ve kalem) illüstrasyonunu alır. Saf mantık; birim testlerinde doğrudan denenir.
/// </summary>
public static class CourseArt
{
    // Statik alanlar yazıldığı sırayla ilklenir: zaman aşımı, ByName'den önce tanımlı olmalıdır.
    private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(1);

    // Sıra önemlidir: "Veritabanı" ve "Veri Yapıları", daha genel "programlama"dan önce denenir.
    private static readonly (CourseArtKind Kind, Regex Words)[] ByName =
    [
        (CourseArtKind.Database, Words(@"veritaban|database|\bsql\b|nosql")),
        (CourseArtKind.DataStructures, Words(@"veri yap|data struct|algoritma|algorithm|\btrees?\b|\bgraphs?\b")),
        (CourseArtKind.Programming, Words(@"programlama|programming|kodlama|coding|yazilim|software")),
    ];

    private static readonly Regex ProgrammingCategory = Words(@"yazilim|software|bilgisayar|computer");

    public static CourseArtKind Pick(string? fullName, string? shortName, string? categoryName)
    {
        foreach (var text in new[] { fullName, shortName })
            if (Match(text) is { } kind) return kind;
        return !string.IsNullOrWhiteSpace(categoryName) && ProgrammingCategory.IsMatch(Fold(categoryName))
            ? CourseArtKind.Programming
            : CourseArtKind.General;
    }

    private static CourseArtKind? Match(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var folded = Fold(text);
        foreach (var (kind, words) in ByName)
            if (words.IsMatch(folded)) return kind;
        return null;
    }

    private static Regex Words(string pattern) => new(@"(?<![a-z0-9])(?:" + pattern + ")", RegexOptions.CultureInvariant | RegexOptions.Compiled, MatchTimeout);

    /// <summary>Türkçe büyük/küçük harf ve aksanları katlar: İ, I, ı → i; ğ, ş, ü, ö, ç → g, s, u, o, c; sonra küçük harf.</summary>
    internal static string Fold(string text)
    {
        var folded = new StringBuilder(text.Length);
        foreach (var ch in text)
            folded.Append(ch switch
            {
                'İ' or 'I' or 'ı' => 'i',
                'Ğ' or 'ğ' => 'g',
                'Ş' or 'ş' => 's',
                'Ü' or 'ü' => 'u',
                'Ö' or 'ö' => 'o',
                'Ç' or 'ç' => 'c',
                _ => char.ToLowerInvariant(ch),
            });
        return folded.ToString();
    }
}
