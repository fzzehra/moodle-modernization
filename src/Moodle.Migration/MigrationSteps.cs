using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.DataMigration;
using Moodle.Infrastructure.DataMigration;

namespace Moodle.Migration;

/// <summary>Her modül adımlarını buraya ekler: services.AddSingleton&lt;IMigrationStep, AsgSubmissionsStep&gt;().</summary>
internal static class MigrationSteps
{
    public static void Register(IServiceCollection services, string targetConnection)
    {
        // Hedef DbContext'ler adımlara bağlantı dizesiyle doğrudan verilir (modül yapılandırma değişkenleri gerekmez).
        services.AddDbContext<Moodle.Infrastructure.Auth.AuthDbContext>(o => o.UseNpgsql(targetConnection));
        services.AddDbContext<Moodle.Infrastructure.Courses.CrsDbContext>(o => o.UseNpgsql(targetConnection));
        services.AddDbContext<Moodle.Infrastructure.Advising.AdvDbContext>(o => o.UseNpgsql(targetConnection));
        services.AddSingleton<IMigrationStep, Moodle.Infrastructure.DataMigration.Adv.CourseCompletionsStep>(); // adv.completed_courses
        services.AddAuthCrsMigration(); // auth.users, auth.roles, crs.categories/courses/sections/enrolments
    }
}
