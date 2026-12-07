using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moodle.Application.Abstractions;
using Moodle.Application.Assignments;
using Moodle.Application.DataMigration;
using Moodle.Infrastructure.Courses;
using Moodle.Infrastructure.Grading;
using Moodle.Infrastructure.Persistence;

namespace Moodle.Infrastructure.DataMigration.Grd;

/// <summary>
/// YZ destekli (Claude Code). <see cref="GrdItemBackfill"/>'i aktarım aracında bir adım olarak çalıştırır
/// (<c>grd.item_backfill</c>). Kaynak Moodle veritabanını okumaz; yalnız hedefteki ödevlere bakar.
/// <see cref="DependsOn"/> kayıtta verilir: ASG/GRD aktarım adımına bağlanırsa o adım başarısız olduğunda bu adım atlanır.
/// Kalemler tek tek ve kalıcı olarak açılır; hata olsa da açılanlar geri alınmaz, yeniden çalıştırma eksikleri tamamlar.
/// </summary>
public sealed class GrdItemBackfillStep(IReadOnlyList<string> dependsOn) : IMigrationStep
{
    public const string StepName = "grd.item_backfill";

    public string Name => StepName;

    public IReadOnlyList<string> DependsOn { get; } = dependsOn;

    public async Task<MigrationStepResult> RunAsync(MigrationContext ctx, CancellationToken ct)
    {
        await using var scope = ctx.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<GrdItemBackfill>().RunAsync(ctx.DryRun, ct: ct);
        return new(
            SourceCount: result.Scanned,
            // Dry-run ve gerçek çalıştırma aynı ön kontrollerden geçer; aynı veride aynı sayıları ve hataları verir.
            Inserted: result.Created,
            Updated: 0,
            Skipped: result.AlreadyPresent + result.CreatedConcurrently,
            LostInfo: [],
            Errors: result.Failures
                .Select(f => $"Ödev #{f.AssignmentId} (ders {f.CourseId}): not kalemi açılamadı ({f.Code}).")
                .ToList());
    }
}

public static class GrdItemBackfillMigrationRegistration
{
    /// <summary>
    /// <c>grd.item_backfill</c> adımını ve gereken hedef bağlamlarını ekler. Daha önce kaydedilmiş bağlam ve servisler
    /// korunur. Örnek: ASG/GRD aktarımından sonra çalışması için <c>AddGrdItemBackfillMigration(target, "asg.grd_file")</c>;
    /// bağımsız çalışması için bağımlılık verilmez.
    /// </summary>
    public static IServiceCollection AddGrdItemBackfillMigration(this IServiceCollection services, string targetConnection,
        params string[] dependsOn)
    {
        AddContextIfMissing<GrdDbContext>(services, targetConnection);
        AddContextIfMissing<MoodleDbContext>(services, targetConnection);
        AddContextIfMissing<CrsDbContext>(services, targetConnection);
        services.TryAddScoped<IAssignmentStore, AssignmentStore>();
        services.TryAddScoped<IAssignmentQuery, AssignmentQuery>();
        services.TryAddScoped<ICourseDirectory>(sp => new CrsService(sp.GetRequiredService<CrsDbContext>()));
        services.TryAddScoped<GrdItemProvisioner>();
        services.TryAddScoped<IGradeItemProvisioner>(sp => sp.GetRequiredService<GrdItemProvisioner>());
        services.TryAddScoped<GrdItemBackfill>();
        return services.AddSingleton<IMigrationStep>(new GrdItemBackfillStep(dependsOn));
    }

    private static void AddContextIfMissing<TContext>(IServiceCollection services, string connection) where TContext : DbContext
    {
        if (services.All(d => d.ServiceType != typeof(TContext)))
            services.AddDbContext<TContext>(options => options.UseNpgsql(connection));
    }
}
