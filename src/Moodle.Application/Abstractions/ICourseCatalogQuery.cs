namespace Moodle.Application.Abstractions;

/// <summary>
/// Dersleri topluca listeler (PLAN'ın müfredat girdisi, WBS-1 §5.2). Gerçek gerçekleme CRS modülündedir
/// (Sinem). <see cref="ICourseDirectory"/>'nin tekil arama karşılığıdır, ayrı tutulur ki yalnızca listeye
/// ihtiyaç duyan tüketiciler (PLAN) gereksiz bir arayüze bağlanmasın.
/// </summary>
public interface ICourseCatalogQuery
{
    Task<IReadOnlyList<CourseInfo>> ListAllAsync(CancellationToken ct = default);
}
