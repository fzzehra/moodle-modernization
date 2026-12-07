using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Infrastructure;
using Moodle.Infrastructure.Files;

namespace Moodle.UnitTests;

/// <summary>
/// YZ destekli (Claude Code): FILE bağlantı dizesi önceliği ve kodda yedek kimlik bilgisi olmaması
/// (SonarCloud S2068 düzeltmesi; CRS/ADV/AUTH ile aynı desen, bkz. AdvDatabaseConfigurationTests).
/// </summary>
public class FilesDatabaseConfigurationTests
{
    private const string Module = "Host=files-db;Database=files";
    private const string Shared = "Host=shared-db;Database=shared";

    private static Func<string, string?> Env(string? module, string? shared) => name => name switch
    {
        FilesDatabaseConfiguration.ModuleVariable => module,
        FilesDatabaseConfiguration.SharedVariable => shared,
        _ => null,
    };

    [Fact]
    public void Module_specific_connection_string_wins_over_the_shared_one() =>
        Assert.Equal(Module, FilesDatabaseConfiguration.Resolve(Env(Module, Shared)));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Shared_connection_string_is_used_when_the_module_one_is_missing_or_blank(string? module) =>
        Assert.Equal(Shared, FilesDatabaseConfiguration.Resolve(Env(module, Shared)));

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData(" ", null)]
    public void Missing_configuration_fails_with_a_message_naming_only_the_variables(string? module, string? shared)
    {
        var error = Assert.Throws<InvalidOperationException>(() => FilesDatabaseConfiguration.Resolve(Env(module, shared)));

        Assert.Contains(FilesDatabaseConfiguration.ModuleVariable, error.Message);
        Assert.Contains(FilesDatabaseConfiguration.SharedVariable, error.Message);
        Assert.DoesNotContain("Host=", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static FilesDbContext CreateRuntimeContext(Func<string, string?> getVariable)
    {
        var options = new DbContextOptionsBuilder<FilesDbContext>();
        FilesDatabaseConfiguration.Configure(options, getVariable);
        return new FilesDbContext(options.Options);
    }

    [Theory]
    [InlineData(Module, Shared, Module)]
    [InlineData(" ", Shared, Shared)]
    public void Runtime_configuration_keeps_the_connection_string_priority(string? module, string? shared, string expected)
    {
        using var db = CreateRuntimeContext(Env(module, shared));
        Assert.Equal(expected, db.Database.GetConnectionString());
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(" ", "")]
    public async Task Runtime_context_is_created_without_configuration_and_fails_when_a_connection_opens(
        string? module, string? shared)
    {
        await using var db = CreateRuntimeContext(Env(module, shared));
        await AssertOpeningFailsAsync(db);
    }

    internal static async Task AssertOpeningFailsAsync(FilesDbContext db)
    {
        var errors = new[]
        {
            Assert.Throws<InvalidOperationException>(() => db.Database.OpenConnection()),
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.Database.OpenConnectionAsync()),
            Assert.Throws<InvalidOperationException>(() => db.Entries.Any()),
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.Entries.AnyAsync()),
        };

        foreach (var error in errors)
        {
            Assert.Equal(FilesDatabaseConfiguration.MissingMessage, error.Message);
            Assert.Null(error.InnerException);
        }
    }
}

[CollectionDefinition(nameof(FilesDatabaseEnvironmentTests), DisableParallelization = true)]
public sealed class FilesDatabaseEnvironmentCollection;

/// <summary>
/// YZ destekli (Claude Code): DI kaydı ortam değişkeni yokken FilesDbContext'i oluşturur, bağlantı açılışında
/// hata verir; EF tasarım zamanı fabrikası katı kalır. Süreç ortamını değiştirdiği için paralel çalışmaz.
/// </summary>
[Collection(nameof(FilesDatabaseEnvironmentTests))]
public sealed class FilesDatabaseEnvironmentTests : IDisposable
{
    private readonly string? _originalModule = Environment.GetEnvironmentVariable(FilesDatabaseConfiguration.ModuleVariable);
    private readonly string? _originalShared = Environment.GetEnvironmentVariable(FilesDatabaseConfiguration.SharedVariable);

    public FilesDatabaseEnvironmentTests() => Configure(null, null);

    [Fact]
    public async Task Runtime_registration_resolves_the_context_and_fails_only_when_a_connection_opens()
    {
        using var provider = new ServiceCollection().AddInfrastructure().BuildServiceProvider();
        using var scope = provider.CreateScope();

        await FilesDatabaseConfigurationTests.AssertOpeningFailsAsync(scope.ServiceProvider.GetRequiredService<FilesDbContext>());
    }

    [Fact]
    public void Design_time_factory_still_fails_immediately()
    {
        var error = Assert.Throws<InvalidOperationException>(() => new FilesDbContextFactory().CreateDbContext([]));
        Assert.Equal(FilesDatabaseConfiguration.MissingMessage, error.Message);
    }

    public void Dispose() => Configure(_originalModule, _originalShared);

    private static void Configure(string? module, string? shared)
    {
        Environment.SetEnvironmentVariable(FilesDatabaseConfiguration.ModuleVariable, module);
        Environment.SetEnvironmentVariable(FilesDatabaseConfiguration.SharedVariable, shared);
    }
}
