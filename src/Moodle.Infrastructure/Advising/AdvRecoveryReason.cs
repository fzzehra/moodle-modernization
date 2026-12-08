namespace Moodle.Infrastructure.Advising;

/// <summary>
/// YZ destekli (Claude Code). Yarım kalan otomatik onayın kurtarılmasında kilit altında tespit edilen kontenjan ve zorunlu ön
/// koşul ihlallerinin talebin <c>Reason</c> alanına yazılan metni (sözleşme §6). Kurtarma yeni bir kayıt/onay kararı değildir;
/// CRS'de etkin Student kaydı doğrulandığı için ihlal kurtarmayı engellemez, yalnızca kaydedilir. Alan talep detayında
/// (<c>GET /enrollment-requests/{id}</c>) site yöneticisine, öğrencinin danışmanına ve talep sahibine görünür. Gerçek ve
/// sahte servis aynı metni üretir.
/// </summary>
internal static class AdvRecoveryReason
{
    /// <param name="counted">Öğrenci dahil kontenjana sayılan öğrenci sayısı (öğrenci bir kez sayılır).</param>
    /// <param name="max">Bağlayıcı sınır; null ise sınırsız.</param>
    /// <param name="unmetHard">Sağlanmayan zorunlu ön koşulların adları.</param>
    /// <returns>İhlal yoksa null.</returns>
    public static string? Format(int counted, int? max, IReadOnlyList<string> unmetHard)
    {
        var violations = new List<string>();
        if (max is int limit && counted > limit)
            violations.Add($"kontenjan aşımı (sayılan {counted}/{limit})");
        if (unmetHard.Count > 0)
            violations.Add("zorunlu ön koşul sağlanmıyor (" + string.Join(", ", unmetHard) + ")");
        if (violations.Count == 0)
            return null;
        var text = "Kurtarma: talep mevcut CRS kaydıyla uyumlu hale getirildi, yeni kayıt kararı değildir. Kilit altında tespit edilen ihlal: "
                   + string.Join("; ", violations) + ".";
        return text.Length <= AdvDbContext.ReasonMaxLength ? text : text[..(AdvDbContext.ReasonMaxLength - 1)] + "…";
    }
}
