using Moodle.Application.DataMigration;
using Moodle.Infrastructure.DataMigration;

namespace Moodle.UnitTests.Migration;

public class MigrationRunnerTests
{
    private sealed class FakeStep(string name, string[] dependsOn, Func<MigrationContext, Task<MigrationStepResult>> run) : IMigrationStep
    {
        public string Name => name;
        public IReadOnlyList<string> DependsOn => dependsOn;
        public Task<MigrationStepResult> RunAsync(MigrationContext ctx, CancellationToken ct) => run(ctx);
    }

    /// <summary>Örnek idempotent adım: kaynakta 3 satır var; eşlemede olmayanı ekler, olanı atlar.</summary>
    private sealed class UpsertStep : IMigrationStep
    {
        public string Name => "x.items";
        public IReadOnlyList<string> DependsOn => [];
        public async Task<MigrationStepResult> RunAsync(MigrationContext ctx, CancellationToken ct)
        {
            int inserted = 0, skipped = 0;
            foreach (var id in new long[] { 1, 2, 3 })
            {
                if (await ctx.IdMap.FindAsync("x.items", id, ct) is not null) { skipped++; continue; }
                await ctx.IdMap.SetAsync("x.items", id, id, ct);
                inserted++;
            }
            return new(3, inserted, 0, skipped, ["x.items.legacy sütunu hedefte yok"], []);
        }
    }

    private static MigrationContext Ctx(IIdMap map, bool dry = false) => new(null!, map, dry, null!);

    private static IMigrationStep Ok(string n, params string[] deps) =>
        new FakeStep(n, deps, _ => Task.FromResult(MigrationStepResult.Empty));

    [Fact]
    public async Task Ikinci_kosuda_Inserted_sifirdir()
    {
        var map = new InMemoryIdMap();
        var runner = new MigrationRunner([new UpsertStep()]);

        var first = await runner.RunAsync(Ctx(map), default);
        var second = await runner.RunAsync(Ctx(map), default);

        Assert.Equal(3, first.Steps[0].Result.Inserted);
        Assert.Equal(0, second.Steps[0].Result.Inserted);
        Assert.Equal(3, second.Steps[0].Result.Skipped);
    }

    [Fact]
    public void Plan_DependsOna_gore_siralar()
    {
        var runner = new MigrationRunner([Ok("c", "b"), Ok("b", "a"), Ok("a")]);
        Assert.Equal(["a", "b", "c"], runner.Plan().Select(s => s.Name));
    }

    [Fact]
    public void Dongu_bilinmeyen_bagimlilik_ve_yinelenen_ad_reddedilir()
    {
        Assert.Throws<MigrationPlanException>(() => new MigrationRunner([Ok("a", "b"), Ok("b", "a")]).Plan());
        Assert.Throws<MigrationPlanException>(() => new MigrationRunner([Ok("a", "yok")]).Plan());
        Assert.Throws<MigrationPlanException>(() => new MigrationRunner([Ok("a"), Ok("a")]).Plan());
    }

    [Fact]
    public async Task Basarisiz_adimin_bagimlilari_atlanir_digerleri_calisir()
    {
        var ran = new List<string>();
        IMigrationStep Rec(string n, string[] deps, bool fail = false) => new FakeStep(n, deps, _ =>
        {
            ran.Add(n);
            return Task.FromResult(fail ? MigrationStepResult.Empty with { Errors = ["kırık"] } : MigrationStepResult.Empty);
        });
        var runner = new MigrationRunner([Rec("a", [], fail: true), Rec("b", ["a"]), Rec("c", ["b"]), Rec("d", [])]);

        var report = await runner.RunAsync(Ctx(new InMemoryIdMap()), default);

        Assert.Equal(["a", "d"], ran);
        Assert.Equal([MigrationStepStatus.Failed, MigrationStepStatus.Succeeded, MigrationStepStatus.SkippedDependency, MigrationStepStatus.SkippedDependency],
            report.Steps.Select(s => s.Status));
        Assert.False(report.Success);
    }

    [Fact]
    public async Task Adimin_firlattigi_istisna_hata_olarak_raporlanir()
    {
        var runner = new MigrationRunner([new FakeStep("a", [], _ => throw new InvalidOperationException("patladı"))]);
        var report = await runner.RunAsync(Ctx(new InMemoryIdMap()), default);
        Assert.Equal(MigrationStepStatus.Failed, report.Steps[0].Status);
        Assert.Contains("patladı", report.Steps[0].Result.Errors[0]);
    }

    [Fact]
    public async Task DryRun_kalici_eslemeye_yazmaz_ama_sonraki_adimlar_gorur()
    {
        var real = new InMemoryIdMap();
        var runner = new MigrationRunner([new UpsertStep()]);

        var report = await runner.RunAsync(Ctx(new DryRunIdMap(real), dry: true), default);

        Assert.True(report.DryRun);
        Assert.Equal(3, report.Steps[0].Result.Inserted);
        Assert.False(await real.AnyAsync(default));
    }

    private sealed class Probe(bool has) : ITargetDataProbe
    {
        public Task<bool> HasDataAsync(CancellationToken ct) => Task.FromResult(has);
    }

    [Fact]
    public async Task Hedefte_veri_var_esleme_bos_ise_baslamaz()
    {
        var ran = false;
        var step = new FakeStep("a", [], _ => { ran = true; return Task.FromResult(MigrationStepResult.Empty); });

        await Assert.ThrowsAsync<MigrationPlanException>(() =>
            new MigrationRunner([step], new Probe(true)).RunAsync(Ctx(new InMemoryIdMap()), default));
        Assert.False(ran);

        var map = new InMemoryIdMap();
        await map.SetAsync("x", 1, 1, default); // eşleme doluysa devam eder
        await new MigrationRunner([step], new Probe(true)).RunAsync(Ctx(map), default);
        Assert.True(ran);
    }

    [Fact]
    public async Task Rapor_markdown_ve_json_kayip_bilgiyi_icerir()
    {
        var report = await new MigrationRunner([new UpsertStep()]).RunAsync(Ctx(new InMemoryIdMap()), default);
        var md = report.ToMarkdown();
        Assert.Contains("| x.items | Succeeded | 3 | 3 | 0 | 0 | 0 |", md);
        Assert.Contains("x.items.legacy sütunu hedefte yok", md);
        Assert.Contains("\"Inserted\": 3", report.ToJson());
    }
}
