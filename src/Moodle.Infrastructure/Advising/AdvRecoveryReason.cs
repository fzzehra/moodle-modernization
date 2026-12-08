using System.Text.RegularExpressions;
using Moodle.Domain.Advising;

namespace Moodle.Infrastructure.Advising;

/// <summary>Automatic recovery reasons can be read by people with different course visibility.</summary>
internal static partial class AdvRecoveryReason
{
    private const string Prefix =
        "Kurtarma: talep mevcut CRS kaydıyla uyumlu hale getirildi, yeni kayıt kararı değildir. Kilit altında tespit edilen ihlal: ";
    private const string HardViolation = "zorunlu ön koşul sağlanmıyor";

    public static string? Format(int counted, int? max, bool unmetHard)
    {
        var capacity = max is int limit && counted > limit ? $"kontenjan aşımı (sayılan {counted}/{limit})" : null;
        return Build(capacity, unmetHard);
    }

    public static string? ForRead(EnrolmentRequestStatus status, string? reason)
    {
        if (status != EnrolmentRequestStatus.AutoApproved || reason is null ||
            !reason.StartsWith(Prefix, StringComparison.Ordinal))
            return reason;

        var details = reason[Prefix.Length..];
        var match = CapacityPrefix().Match(details);
        var capacity = match.Success ? match.Groups[1].Value : null;
        // Only the fixed numeric capacity prefix is safe to echo. A legacy course name could contain delimiters.
        return Build(capacity, !match.Success || details.Length != match.Length || details[match.Length - 1] != '.');
    }

    private static string? Build(string? capacity, bool unmetHard)
    {
        if (!unmetHard) return capacity is null ? null : Prefix + capacity + ".";
        return Prefix + (capacity is null ? "" : capacity + "; ") + HardViolation + ".";
    }

    [GeneratedRegex(@"\A(kontenjan aşımı \(sayılan [0-9]+/[0-9]+\))(?:\.\z|; )", RegexOptions.CultureInvariant)]
    private static partial Regex CapacityPrefix();
}
