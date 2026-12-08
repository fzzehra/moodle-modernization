using Microsoft.EntityFrameworkCore;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Courses;
using Npgsql;
using V = Moodle.Application.Advising.PrerequisiteRuleValidation;

namespace Moodle.Infrastructure.Advising;

/// <summary>
/// YZ destekli (Claude Code). ADV 1 (Sinem): gerçek <see cref="IPrerequisiteManagementService"/>.
/// <list type="bullet">
/// <item><description>Kilit sırası (sözleşme §6, U-8): <see cref="AdvPrerequisiteGraphLock"/> → bütün ilgili derslerin K1
/// kilitleri → yaşam döngüsü kilitleri (<see cref="AdvCourseLifecycleLock.AcquireForWriteAsync"/>, artan kimlik, tek
/// çağrı). Hepsi ADV bağlantısında ve aynı transaction'dadır; CRS'de kilit alınmaz.</description></item>
/// <item><description>Grafik kilidi bütün kural yazımlarını sıraya koyar; döngü kontrolü kilitler alındıktan sonra güncel
/// grafikte yapılır. Farklı uçlara yazan iki işlem bu yüzden aynı anda döngü oluşturamaz.</description></item>
/// <item><description>Dersin varlığı yaşam döngüsü kilidinden sonra CRS'den yeniden okunur (CRS komutuyla aynı ölçüt).
/// Eşzamanlı ders silmesi önce kazanırsa yazım 404/422 alır; yazım önce kazanırsa silme kuralı görür ve
/// <c>409 course_required_as_prerequisite</c> verir.</description></item>
/// <item><description>Gerekli ders görünürlüğü (K9): gerekli ders yoksa, silinmekteyse ya da gizli olup çağıranın o derste
/// <c>course.viewhidden</c> yetkisi yoksa aynı <c>404 course_not_found</c> döner. Bu kontrol tekrar ve döngü
/// kontrollerinden önce yapılır; böylece görünmeyen bir dersle ilgili kural ya da grafik bilgisi de sızmaz.</description></item>
/// </list>
/// </summary>
public sealed class AdvPrerequisiteManagementService(AdvDbContext adv, CrsDbContext crs, ICurrentUser user, IAccessPolicy policy)
    : IPrerequisiteManagementService
{
    /// <summary>
    /// K9b (1): çağıranın göremediği gerekli derse ait kural listeden tamamen çıkarılır (GRD §3.5.1'deki satır atma
    /// ilkesi; kısmi maskeleme yok). Görünür gerekli ders için ek yetki sorulmaz.
    /// </summary>
    public async Task<IReadOnlyList<PrerequisiteRuleInfo>> ListAsync(int courseId, CancellationToken ct = default)
    {
        await RequireCourseAsync(courseId, ct);
        var rules = await adv.PrerequisiteRules.AsNoTracking().Where(r => r.CourseId == courseId).OrderBy(r => r.Id)
            .Select(r => new PrerequisiteRuleInfo(r.Id, r.CourseId, r.RequiredCourseId, r.Kind, r.Note, r.Version))
            .ToListAsync(ct);
        if (rules.Count == 0)
            return rules;

        var requiredIds = rules.Select(r => r.RequiredCourseId).Distinct().ToArray();
        var visibility = await crs.Courses.AsNoTracking().Where(c => requiredIds.Contains(c.Id))
            .Select(c => new { c.Id, c.Visible }).ToDictionaryAsync(c => c.Id, c => c.Visible, ct);
        var seen = new HashSet<int>();
        foreach (var id in requiredIds)
            if (visibility.TryGetValue(id, out var visible) && await V.CanSeeRequiredCourseAsync(user, policy, id, visible, ct))
                seen.Add(id);
        return rules.Where(r => seen.Contains(r.RequiredCourseId)).ToList();
    }

    public async Task<PrerequisiteRuleInfo> CreateAsync(int courseId, PrerequisiteRuleCreate request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var note = V.Validate(courseId, request.RequiredCourseId, request.Kind, request.Note);

        return await WriteAsync(courseId, async () =>
        {
            await LockCoursesAsync([courseId, request.RequiredCourseId], ct);
            await RequireCourseAsync(courseId, ct);
            await RequireRequiredCourseAsync(request.RequiredCourseId, ct);
            await RejectDuplicateAsync(courseId, request.RequiredCourseId, exceptRuleId: null, ct);
            await RejectCycleAsync(courseId, request.RequiredCourseId, exceptRuleId: null, ct);

            var rule = new PrerequisiteRule
            {
                CourseId = courseId, RequiredCourseId = request.RequiredCourseId, Kind = request.Kind, Note = note, Version = 1,
            };
            adv.PrerequisiteRules.Add(rule);
            return rule;
        }, ct);
    }

    public async Task<PrerequisiteRuleInfo> UpdateAsync(int courseId, int ruleId, PrerequisiteRuleUpdate request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var note = V.Validate(courseId, request.RequiredCourseId, request.Kind, request.Note, request.Version);

        return await WriteAsync(courseId, async () =>
        {
            // Kuralın eski ucunu kilit kümesine katmak için grafik kilidi altında okunur. Grafik kilidi kural yazımlarını
            // sıraya koyar; yalnızca ders silme temizliği (kenar kaldırma) kuralı bu arada silebilir.
            var current = await FindRuleAsync(courseId, ruleId, ct);
            await LockCoursesAsync(current is null
                ? [courseId, request.RequiredCourseId]
                : [courseId, current.RequiredCourseId, request.RequiredCourseId], ct);
            await RequireCourseAsync(courseId, ct);
            var rule = await adv.PrerequisiteRules.SingleOrDefaultAsync(r => r.Id == ruleId && r.CourseId == courseId, ct)
                ?? throw V.RuleNotFound();
            if (rule.Version != request.Version)
                throw V.VersionConflict();

            if (rule.RequiredCourseId != request.RequiredCourseId)
            {
                await RequireRequiredCourseAsync(request.RequiredCourseId, ct);
                await RejectDuplicateAsync(courseId, request.RequiredCourseId, exceptRuleId: ruleId, ct);
                await RejectCycleAsync(courseId, request.RequiredCourseId, exceptRuleId: ruleId, ct);
            }

            rule.RequiredCourseId = request.RequiredCourseId;
            rule.Kind = request.Kind;
            rule.Note = note;
            rule.Version++;
            return rule;
        }, ct);
    }

    public async Task DeleteAsync(int courseId, int ruleId, long version, CancellationToken ct = default)
    {
        V.RequireVersion(version);
        await WriteAsync(courseId, async () =>
        {
            var current = await FindRuleAsync(courseId, ruleId, ct);
            await LockCoursesAsync(current is null ? [courseId] : [courseId, current.RequiredCourseId], ct);
            await RequireCourseAsync(courseId, ct);
            var rule = await adv.PrerequisiteRules.SingleOrDefaultAsync(r => r.Id == ruleId && r.CourseId == courseId, ct)
                ?? throw V.RuleNotFound();
            if (rule.Version != version)
                throw V.VersionConflict();
            adv.PrerequisiteRules.Remove(rule);
            return rule;
        }, ct);
    }

    /// <summary>Tek ADV transaction'ı: grafik kilidi → işlem (K1 → yaşam döngüsü → okumalar) → kayıt → commit.</summary>
    private async Task<PrerequisiteRuleInfo> WriteAsync(int courseId, Func<Task<PrerequisiteRule>> operation, CancellationToken ct)
    {
        // Kilit yardımcıları pozitif kimlik ister; geçersiz ders kimliği kilitsiz 404'tür (var olmayan dersle aynı).
        if (courseId <= 0)
            throw V.CourseNotFound();
        await using var transaction = await adv.Database.BeginTransactionAsync(ct);
        try
        {
            await AdvPrerequisiteGraphLock.AcquireAsync(adv, ct);
            var rule = await operation();
            await adv.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return new PrerequisiteRuleInfo(rule.Id, rule.CourseId, rule.RequiredCourseId, rule.Kind, rule.Note, rule.Version);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Grafik kilidi altında tekrar önceden reddedilir; benzersiz indeks yine de son savunmadır.
            throw V.Duplicate();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw V.VersionConflict();
        }
        finally
        {
            adv.ChangeTracker.Clear();
        }
    }

    private Task LockCoursesAsync(int[] courseIds, CancellationToken ct) =>
        AdvCourseLifecycleLock.AcquireForWriteAsync(adv, crs, courseIds, ct);

    private Task<PrerequisiteRule?> FindRuleAsync(int courseId, int ruleId, CancellationToken ct) =>
        adv.PrerequisiteRules.AsNoTracking().SingleOrDefaultAsync(r => r.Id == ruleId && r.CourseId == courseId, ct);

    private async Task RequireCourseAsync(int courseId, CancellationToken ct)
    {
        if (!await AdvCourseLifecycleLock.IsCourseAvailableAsync(crs, courseId, ct))
            throw V.CourseNotFound();
    }

    /// <summary>Var olma (silme işi yok) ve görünürlük birlikte; başarısızlık nedeni yanıtta ayırt edilmez.</summary>
    private async Task RequireRequiredCourseAsync(int requiredCourseId, CancellationToken ct)
    {
        if (!await AdvCourseLifecycleLock.IsCourseAvailableAsync(crs, requiredCourseId, ct))
            throw V.RequiredCourseNotFound();
        var visible = await crs.Courses.AsNoTracking().Where(c => c.Id == requiredCourseId).Select(c => c.Visible).SingleAsync(ct);
        if (!await V.CanSeeRequiredCourseAsync(user, policy, requiredCourseId, visible, ct))
            throw V.RequiredCourseNotFound();
    }

    private async Task RejectDuplicateAsync(int courseId, int requiredCourseId, int? exceptRuleId, CancellationToken ct)
    {
        if (await adv.PrerequisiteRules.AnyAsync(r => r.CourseId == courseId && r.RequiredCourseId == requiredCourseId
                && (exceptRuleId == null || r.Id != exceptRuleId), ct))
            throw V.Duplicate();
    }

    /// <summary>
    /// <c>courseId → requiredCourseId</c> kenarı, gerekli dersten (doğrudan ya da dolaylı) <paramref name="courseId"/>'ye
    /// ulaşılabiliyorsa döngü oluşturur. Güncellenen kuralın eski kenarı hesaba katılmaz. <c>UNION</c> (tekrarsız) var olan
    /// beklenmedik bir döngüde de sonlanır.
    /// </summary>
    private async Task RejectCycleAsync(int courseId, int requiredCourseId, int? exceptRuleId, CancellationToken ct)
    {
        var except = exceptRuleId ?? 0;
        var reachable = await adv.Database.SqlQuery<bool>($"""
            WITH RECURSIVE reach(id) AS (
                SELECT {requiredCourseId}
                UNION
                SELECT r."RequiredCourseId" FROM adv_prerequisite_rules r JOIN reach ON r."CourseId" = reach.id
                WHERE r."Id" <> {except}
            )
            SELECT EXISTS (SELECT 1 FROM reach WHERE id = {courseId}) AS "Value"
            """).SingleAsync(ct);
        if (reachable)
            throw V.Cycle();
    }
}
