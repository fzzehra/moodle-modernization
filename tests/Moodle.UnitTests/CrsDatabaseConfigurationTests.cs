using Microsoft.EntityFrameworkCore;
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

    public void Dispose() => Configure(_originalModule, _originalShared);

    private static void Configure(string? module, string? shared)
    {
        Environment.SetEnvironmentVariable(ModuleVariable, module);
        Environment.SetEnvironmentVariable(SharedVariable, shared);
    }
}
