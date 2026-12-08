using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using V = Moodle.Application.Advising.PrerequisiteRuleValidation;

namespace Moodle.Infrastructure.Fakes;

/// <summary>
/// YZ destekli (Claude Code). Geliştirme sahtesi: <see cref="IPrerequisiteManagementService"/>'i
/// <see cref="FakePrerequisiteState"/> üzerinde, gerçek servisle aynı girdi kuralları, kontrol sırası ve hata kodlarıyla
/// uygular. Grafik kilidi yerine <see cref="FakePrerequisiteState.Gate"/> kullanılır; dersin varlığı
/// <see cref="ICourseDirectory"/>'den okunur; gerekli dersin görünürlüğü (K9) gerçek servisle aynı kuralla denetlenir. Yalnızca <c>useDevelopmentFakes</c> açıkken çözülür.
/// </summary>
public sealed class FakePrerequisiteManagementService(FakePrerequisiteState state, ICourseDirectory courses,
    ICurrentUser user, IAccessPolicy policy)
    : IPrerequisiteManagementService
{
    public async Task<IReadOnlyList<PrerequisiteRuleInfo>> ListAsync(int courseId, CancellationToken ct = default)
    {
        await RequireCourseAsync(courseId, ct);
        // K9b (1): gerçek servisle aynı; görünmeyen gerekli derse ait kural tamamen çıkarılır.
        var rules = state.Snapshot().Where(r => r.CourseId == courseId).OrderBy(r => r.Id).ToList();
        var seen = new HashSet<int>();
        foreach (var id in rules.Select(r => r.RequiredCourseId).Distinct())
            if (await CanSeeRequiredCourseAsync(id, ct))
                seen.Add(id);
        return rules.Where(r => seen.Contains(r.RequiredCourseId)).ToList();
    }

    public async Task<PrerequisiteRuleInfo> CreateAsync(int courseId, PrerequisiteRuleCreate request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var note = V.Validate(courseId, request.RequiredCourseId, request.Kind, request.Note);
        await RequireCourseAsync(courseId, ct);
        var requiredSeen = await CanSeeRequiredCourseAsync(request.RequiredCourseId, ct);
        lock (state.Gate)
        {
            if (!requiredSeen) throw V.RequiredCourseNotFound();
            var rules = state.RulesUnderGate;
            RejectDuplicate(rules, courseId, request.RequiredCourseId, exceptRuleId: null);
            RejectCycle(rules, courseId, request.RequiredCourseId, exceptRuleId: null);
            var rule = new PrerequisiteRuleInfo(state.NextIdUnderGate(), courseId, request.RequiredCourseId, request.Kind, note, 1);
            rules.Add(rule);
            return rule;
        }
    }

    public async Task<PrerequisiteRuleInfo> UpdateAsync(int courseId, int ruleId, PrerequisiteRuleUpdate request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var note = V.Validate(courseId, request.RequiredCourseId, request.Kind, request.Note, request.Version);
        await RequireCourseAsync(courseId, ct);
        // K9b (2): gerekli ders değişmiyorsa görünürlük sorulmaz. Kural arada değişirse sürüm kontrolü önce başarısız olur.
        var before = state.Snapshot().FirstOrDefault(r => r.Id == ruleId && r.CourseId == courseId);
        var requiredSeen = before is not null && before.RequiredCourseId != request.RequiredCourseId
            && await CanSeeRequiredCourseAsync(request.RequiredCourseId, ct);
        lock (state.Gate)
        {
            var rules = state.RulesUnderGate;
            var index = rules.FindIndex(r => r.Id == ruleId && r.CourseId == courseId);
            if (index < 0) throw V.RuleNotFound();
            var current = rules[index];
            if (current.Version != request.Version) throw V.VersionConflict();
            if (current.RequiredCourseId != request.RequiredCourseId)
            {
                if (!requiredSeen) throw V.RequiredCourseNotFound();
                RejectDuplicate(rules, courseId, request.RequiredCourseId, ruleId);
                RejectCycle(rules, courseId, request.RequiredCourseId, ruleId);
            }
            var updated = current with
            {
                RequiredCourseId = request.RequiredCourseId, Kind = request.Kind, Note = note, Version = current.Version + 1,
            };
            rules[index] = updated;
            return updated;
        }
    }

    public async Task DeleteAsync(int courseId, int ruleId, long version, CancellationToken ct = default)
    {
        V.RequireVersion(version);
        await RequireCourseAsync(courseId, ct);
        lock (state.Gate)
        {
            var rules = state.RulesUnderGate;
            var index = rules.FindIndex(r => r.Id == ruleId && r.CourseId == courseId);
            if (index < 0) throw V.RuleNotFound();
            if (rules[index].Version != version) throw V.VersionConflict();
            rules.RemoveAt(index);
        }
    }

    private async Task RequireCourseAsync(int courseId, CancellationToken ct)
    {
        if (courseId <= 0 || await courses.FindAsync(courseId, ct) is null)
            throw V.CourseNotFound();
    }

    /// <summary>Bulunamayan ve görünmeyen gerekli ders aynı sonucu verir (K9).</summary>
    private async Task<bool> CanSeeRequiredCourseAsync(int requiredCourseId, CancellationToken ct) =>
        await courses.FindAsync(requiredCourseId, ct) is { } required
        && await V.CanSeeRequiredCourseAsync(user, policy, requiredCourseId, required.Visible, ct);

    private static void RejectDuplicate(List<PrerequisiteRuleInfo> rules, int courseId, int requiredCourseId, int? exceptRuleId)
    {
        if (rules.Any(r => r.CourseId == courseId && r.RequiredCourseId == requiredCourseId && r.Id != exceptRuleId))
            throw V.Duplicate();
    }

    /// <summary>Gerçek servisteki özyinelemeli sorgunun bellek karşılığı: gerekli dersten derse ulaşılıyorsa döngü.</summary>
    private static void RejectCycle(List<PrerequisiteRuleInfo> rules, int courseId, int requiredCourseId, int? exceptRuleId)
    {
        var seen = new HashSet<int> { requiredCourseId };
        var pending = new Queue<int>([requiredCourseId]);
        while (pending.TryDequeue(out var id))
        {
            if (id == courseId) throw V.Cycle();
            foreach (var next in rules.Where(r => r.CourseId == id && r.Id != exceptRuleId).Select(r => r.RequiredCourseId))
                if (seen.Add(next)) pending.Enqueue(next);
        }
    }
}
