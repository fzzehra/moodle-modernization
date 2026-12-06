using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.DataMigration;
using Moodle.Infrastructure.DataMigration.Auth;
using Moodle.Infrastructure.DataMigration.Crs;

namespace Moodle.Infrastructure.DataMigration;

public static class AuthCrsMigrationRegistration
{
    /// <summary>auth.users, auth.roles, crs.categories, crs.courses, crs.sections, crs.enrolments adımlarını ekler.</summary>
    public static IServiceCollection AddAuthCrsMigration(this IServiceCollection services) => services
        .AddSingleton<IMigrationStep, AuthUsersStep>()
        .AddSingleton<IMigrationStep, AuthRolesStep>()
        .AddSingleton<IMigrationStep, CrsCategoriesStep>()
        .AddSingleton<IMigrationStep, CrsCoursesStep>()
        .AddSingleton<IMigrationStep, CrsSectionsStep>()
        .AddSingleton<IMigrationStep, CrsEnrolmentsStep>();
}
