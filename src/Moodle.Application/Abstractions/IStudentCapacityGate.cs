namespace Moodle.Application.Abstractions;

/// <summary>
/// YZ destekli (Claude Code): K1 kontenjan protokolünün ADV ayağı (docs/ADV-Ortak-Sozlesmeler-v3.md §6).
/// Ders başına ADV kontenjan kilidini ADV bağlantısında alır, bağlayıcı sınırı kilit altında okur ve
/// <paramref name="write"/>'ı kilit tutulurken çalıştırır; yazım bitince ADV transaction'ı commit edilir.
/// <paramref name="write"/> CRS'de kendi transaction'ında yalnızca CRS ders kilidini almalı, ADV'ye dokunmamalıdır.
/// Kilit sırası: ADV kontenjan kilidi → CRS ders kilidi; tersi yasaktır.
/// </summary>
public interface IStudentCapacityGate
{
    /// <param name="write">Parametre: bağlayıcı sınır (null = sınırsız).</param>
    Task<T> RunAsync<T>(int courseId, Func<int?, Task<T>> write, CancellationToken ct = default);
}
