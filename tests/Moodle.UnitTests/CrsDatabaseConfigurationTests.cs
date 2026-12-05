using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Infrastructure;
using Moodle.Infrastructure.Courses;

namespace Moodle.UnitTests;

[CollectionDefinition(nameof(CrsDatabaseConfigurationTests), DisableParallelization = true)]
public sealed class CrsDatabaseConfigurationCollection;

[Collection(nameof(CrsDatabaseConfigurationTests))]
public sealed class CrsDatabaseConfigurationTests : IDisposable
{
    private const string ModuleVariable = "CRS_CONNECTION_STRING";
    private const string SharedVariable = "ConnectionStrings__Default";
    private const string ModuleConnection = "Host=crs-db;Database=crs";
    private const string SharedConnection = "Host=modern-db;Database=moodle_modern";
    private readonly string? _originalModule = Environment.GetEnvironmentVariable(ModuleVariable);
    private readonly string? _originalShared = Environment.GetEnvironmentVariable(SharedVariable);

    [Theory]
    [InlineData(ModuleConnection, SharedConnection, ModuleConnection)]
    [InlineData(ModuleConnection, null, ModuleConnection)]
    [InlineData(null, SharedConnection, SharedConnection)]
    [InlineData("  ", SharedConnection, SharedConnection)]
    public void Factory_uses_module_connection_before_shared_connection(
        string? module, string? shared, string expected)
    {
        Configure(module, shared);

        using var context = new CrsDbContextFactory().CreateDbContext([]);
        Assert.Equal(expected, context.Database.GetConnectionString());
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("  ", "  ")]
    public void Factory_reports_missing_configuration(string? module, string? shared)
    {
        Configure(module, shared);

        var error = Assert.Throws<InvalidOperationException>(() => new CrsDbContextFactory().CreateDbContext([]));
        Assert.Contains(ModuleVariable, error.Message);
        Assert.Contains(SharedVariable, error.Message);
    }

    [Theory]
    [InlineData("invalid-marker", SharedConnection, ModuleVariable)]
    [InlineData(null, "Database=invalid-marker", SharedVariable)]
    public void Factory_reports_invalid_configuration_without_echoing_values(
        string? module, string? shared, string variable)
    {
        Configure(module, shared);

        var error = Assert.Throws<InvalidOperationException>(() => new CrsDbContextFactory().CreateDbContext([]));
        Assert.Contains(variable, error.Message);
        Assert.DoesNotContain("invalid-marker", error.ToString());
        Assert.Null(error.InnerException);
    }

    [Theory]
    [InlineData(ModuleConnection, SharedConnection, ModuleConnection)]
    [InlineData("  ", SharedConnection, SharedConnection)]
    public void Runtime_registration_uses_module_connection_before_shared_connection(
        string? module, string? shared, string expected)
    {
        Configure(module, shared);

        using var provider = new ServiceCollection().AddInfrastructure().BuildServiceProvider();
        using var scope = provider.CreateScope();
        Assert.Equal(expected, scope.ServiceProvider.GetRequiredService<CrsDbContext>().Database.GetConnectionString());
    }

    [Theory]
    [InlineData(null, null, null)]
    [InlineData("  ", "  ", null)]
    [InlineData("invalid-marker", null, ModuleVariable)]
    [InlineData(null, "Database=invalid-marker", SharedVariable)]
    public async Task Runtime_context_is_created_without_valid_configuration_and_fails_when_a_connection_opens(
        string? module, string? shared, string? invalidVariable)
    {
        Configure(module, shared);

        using var provider = new ServiceCollection().AddInfrastructure().BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CrsDbContext>();

        var errors = new[]
        {
            Assert.Throws<InvalidOperationException>(() => db.Database.OpenConnection()),
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.Database.OpenConnectionAsync()),
            Assert.Throws<InvalidOperationException>(() => db.Courses.Any()),
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.Courses.AnyAsync()),
        };

        foreach (var error in errors)
        {
            if (invalidVariable is null)
            {
                Assert.Contains(ModuleVariable, error.Message);
                Assert.Contains(SharedVariable, error.Message);
            }
            else
            {
                Assert.Contains(invalidVariable, error.Message);
            }
            Assert.DoesNotContain("invalid-marker", error.ToString());
            Assert.Null(error.InnerException);
        }
    }

    public void Dispose() => Configure(_originalModule, _originalShared);

    private static void Configure(string? module, string? shared)
    {
        Environment.SetEnvironmentVariable(ModuleVariable, module);
        Environment.SetEnvironmentVariable(SharedVariable, shared);
    }
}
