using Moodle.Application.Abstractions;
using Moodle.Domain.Advising;

namespace Moodle.Infrastructure.Fakes;

/// <summary>
/// YZ destekli (Claude Code): sahte ön koşul kurallarının bellek içi durumu. <see cref="FakePrerequisiteQuery"/> okur,
/// <see cref="FakePrerequisiteManagementService"/> yazar; DI'de geliştirme sahteleri açıkken tek örnektir (singleton).
/// Başlangıç verisi örnek veri setindeki zincirdir (SENG101=1, SENG201=2, CENG301=3). Yalnızca geliştirme ve test içindir.
/// </summary>
public sealed class FakePrerequisiteState
{
    private readonly List<PrerequisiteRuleInfo> _rules =
    [
        new(1, CourseId: 2, RequiredCourseId: 1, PrerequisiteKind.Hard, null, Version: 1), // SENG201 <- SENG101
        new(2, CourseId: 3, RequiredCourseId: 2, PrerequisiteKind.Hard, null, Version: 1), // CENG301 <- SENG201
        new(3, CourseId: 3, RequiredCourseId: 1, PrerequisiteKind.Soft, null, Version: 1), // CENG301 <- SENG101 (önerilir)
    ];
    private int _nextId = 4;

    /// <summary>Grafik kilidinin (ADVG) yerine geçer: bütün okuma ve yazımlar bu kilitle sıralanır.</summary>
    internal object Gate { get; } = new();

    internal IReadOnlyList<PrerequisiteRuleInfo> Snapshot()
    {
        lock (Gate) return _rules.ToList();
    }

    /// <summary>Çağıran <see cref="Gate"/>'i tutmalıdır.</summary>
    internal List<PrerequisiteRuleInfo> RulesUnderGate => _rules;

    /// <summary>Çağıran <see cref="Gate"/>'i tutmalıdır.</summary>
    internal int NextIdUnderGate() => _nextId++;
}
