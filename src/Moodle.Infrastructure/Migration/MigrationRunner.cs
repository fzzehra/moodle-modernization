using Moodle.Application.DataMigration;

namespace Moodle.Infrastructure.DataMigration;

/// <summary>Adım planı geçersiz (yinelenen ad, bilinmeyen bağımlılık, döngü) ya da hedef güvenli değil.</summary>
public sealed class MigrationPlanException(string message) : Exception(message);

/// <summary>Adımları DependsOn'a göre sıralar ve çalıştırır; başarısız adımın bağımlılarını atlar.</summary>
public sealed class MigrationRunner(IEnumerable<IMigrationStep> steps, ITargetDataProbe? probe = null)
{
    private readonly IReadOnlyList<IMigrationStep> _steps = steps.ToList();

    /// <summary>Çalışma sırası. Aynı seviyedeki adımlar ada göre sıralanır (deterministik).</summary>
    public IReadOnlyList<IMigrationStep> Plan()
    {
        var byName = new Dictionary<string, IMigrationStep>(StringComparer.Ordinal);
        foreach (var s in _steps)
            if (!byName.TryAdd(s.Name, s))
                throw new MigrationPlanException($"Yinelenen adım adı: {s.Name}");
        foreach (var s in _steps)
            foreach (var d in s.DependsOn)
                if (!byName.ContainsKey(d))
                    throw new MigrationPlanException($"{s.Name}: bilinmeyen bağımlılık '{d}'");

        var done = new HashSet<string>(StringComparer.Ordinal);
        var ordered = new List<IMigrationStep>();
        var remaining = _steps.OrderBy(s => s.Name, StringComparer.Ordinal).ToList();
        while (remaining.Count > 0)
        {
            var ready = remaining.Where(s => s.DependsOn.All(done.Contains)).ToList();
            if (ready.Count == 0)
                throw new MigrationPlanException("Bağımlılık döngüsü: " + string.Join(", ", remaining.Select(s => s.Name)));
            foreach (var s in ready) { ordered.Add(s); done.Add(s.Name); remaining.Remove(s); }
        }
        return ordered;
    }

    public async Task<MigrationReport> RunAsync(MigrationContext ctx, CancellationToken ct)
    {
        var plan = Plan(); // sıralama hatası hiçbir şey yazılmadan yakalanır

        // Boş veritabanı koruması: hedefte veri var ama eşleme tablosu boşsa bu araç o veriyi yönetmiyordur.
        if (probe is not null && !await ctx.IdMap.AnyAsync(ct) && await probe.HasDataAsync(ct))
            throw new MigrationPlanException(
                "Hedef veritabanında veri var ama migration_id_map boş (örnek veri olabilir). Aktarım başlatılmadı.");

        var started = DateTimeOffset.UtcNow;
        var reports = new List<MigrationStepReport>();
        var failed = new HashSet<string>(StringComparer.Ordinal);

        foreach (var step in plan)
        {
            ct.ThrowIfCancellationRequested();
            if (step.DependsOn.Any(failed.Contains))
            {
                failed.Add(step.Name);
                reports.Add(new(step.Name, MigrationStepStatus.SkippedDependency, MigrationStepResult.Empty));
                continue;
            }

            MigrationStepResult result;
            try { result = await step.RunAsync(ctx, ct); }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                result = MigrationStepResult.Empty with { Errors = [$"{ex.GetType().Name}: {ex.Message}"] };
            }

            if (result.Failed) failed.Add(step.Name);
            reports.Add(new(step.Name, result.Failed ? MigrationStepStatus.Failed : MigrationStepStatus.Succeeded, result));
        }

        return new MigrationReport(ctx.DryRun, started, DateTimeOffset.UtcNow, reports);
    }
}
