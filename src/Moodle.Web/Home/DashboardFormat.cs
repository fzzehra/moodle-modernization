using System.Globalization;

namespace Moodle.Web.Home;

/// <summary>Ana sayfa panosunun metin ve biçim kuralları (saf mantık; birim testlerinde doğrudan denenir).</summary>
public sealed record DashboardFormat(DateTimeOffset NowUtc)
{
    public static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");

    private DateTimeOffset LocalNow => NowUtc.ToLocalTime();

    public string Today => LocalNow.ToString("dddd, MMMM d", En);

    public string Greeting => LocalNow.Hour switch
    {
        < 5 => "Good evening",
        < 12 => "Good morning",
        < 18 => "Good afternoon",
        _ => "Good evening",
    };

    public static string Summary(DashboardData data)
    {
        var soon = data.DueThisWeek;
        var courses = data.Courses.Count == 1 ? "1 course" : $"{data.Courses.Count} courses";
        return soon switch
        {
            0 => $"You have {courses} and nothing due this week.",
            1 => $"You have {courses} and 1 deadline this week.",
            _ => $"You have {courses} and {soon} deadlines this week.",
        };
    }

    public string DueText(DateTimeOffset due)
    {
        var days = (due.ToLocalTime().Date - LocalNow.Date).Days;
        return days switch { <= 0 => "Due today", 1 => "Tomorrow", _ => $"In {days} days" };
    }

    public string NextDueText(DashboardData data) =>
        data.Deadlines.Count == 0 ? "Nothing due" : (DueText(data.Deadlines[0].DueAt) switch
        {
            "Due today" => "Next due today",
            var text => "Next due " + char.ToLowerInvariant(text[0]) + text[1..],
        });

    public static string RoleText(IReadOnlyList<DashboardCourse> courses)
    {
        var student = courses.Count(c => c.IsStudent);
        var teaching = courses.Count(c => c.IsTeacher);
        return string.Join(" · ", new[] { student > 0 ? $"{student} as student" : null, teaching > 0 ? $"{teaching} teaching" : null }.OfType<string>());
    }

    /// <summary>Kalem yüzdelerinin (0–100'e kırpılmış) ağırlıksız ortalaması; azami puanı olmayan kalem sayılmaz.</summary>
    public static int? Average(IEnumerable<DashboardGrade> grades)
    {
        var ratios = grades.Where(g => g.MaxScore > 0).Select(g => Math.Clamp(g.Score / g.MaxScore * 100, 0, 100)).ToList();
        return ratios.Count == 0 ? null : (int)Math.Round(ratios.Average(), MidpointRounding.AwayFromZero);
    }

    public bool IsSoon(DateTimeOffset due) => due - NowUtc <= TimeSpan.FromDays(2);

    /// <summary>Kısa addan rozet: üstte alan (SENG), altta kod (101). Rakam yoksa yalnız ilk dört harf.</summary>
    public static (string Area, string Code) Badge(string shortName)
    {
        var clean = new string(shortName.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        var split = clean.TakeWhile(char.IsLetter).Count();
        var area = clean[..Math.Min(split, 4)];
        var code = new string(clean[split..].Take(4).ToArray());
        if (area.Length == 0 && code.Length == 0) return ("#", "");
        return area.Length == 0 ? (code, "") : (area, code);
    }

    public static string Number(decimal value) => value.ToString("0.##", En);

    public static int Percent(DashboardGrade grade) =>
        grade.MaxScore <= 0 ? 0 : (int)Math.Clamp(Math.Round(grade.Score / grade.MaxScore * 100), 0, 100);
}
