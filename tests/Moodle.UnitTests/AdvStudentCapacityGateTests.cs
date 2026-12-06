using Moodle.Infrastructure.Advising;

namespace Moodle.UnitTests;

/// <summary>YZ destekli (Claude Code): K1 aynı veritabanı şartı; ADV ve CRS bağlantı dizeleri karşılaştırılır, mesaj değer içermez.</summary>
public class AdvStudentCapacityGateTests
{
    [Theory]
    [InlineData("Host=db;Port=5432;Database=moodle;Username=a;Password=x", "Host=DB;Database=moodle;Username=b;Password=y")]
    [InlineData(null, "Host=db;Database=moodle")]   // yapılandırılmamış: K6 hatası bağlantı açılışında verilir
    [InlineData("Host=db;Database=moodle", "  ")]
    public void Same_database_or_unconfigured_side_is_accepted(string? adv, string? crs) =>
        AdvStudentCapacityGate.EnsureSameDatabase(adv, crs);

    [Theory]
    [InlineData("Host=db;Database=moodle", "Host=other;Database=moodle")]
    [InlineData("Host=db;Port=5432;Database=moodle", "Host=db;Port=5433;Database=moodle")]
    [InlineData("Host=db;Database=moodle", "Host=db;Database=Moodle")]
    [InlineData("Host=db;Database=moodle;Password=secret", "this is=not;=valid")]
    public void Different_or_unparsable_database_is_refused_without_leaking_values(string adv, string crs)
    {
        var error = Assert.Throws<InvalidOperationException>(() => AdvStudentCapacityGate.EnsureSameDatabase(adv, crs));
        Assert.Equal(AdvStudentCapacityGate.DifferentDatabaseMessage, error.Message);
        Assert.DoesNotContain("Host=", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Null(error.InnerException);
    }
}
