using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moodle.Domain.Courses;
using Moodle.Infrastructure.Courses;

namespace Moodle.UnitTests;

/// <summary>
/// YZ destekli (Claude Code): ADV-BR-01 kapsamında CRS kaydına eklenen EnrolledBy/EnrolledAt alanlarının
/// veri modeli ve giriş doğrulaması. Veritabanı bağlantısı açılmaz; yazma davranışı
/// CrsEnrolmentAuditPostgresTests ile PostgreSQL'de sınanır.
/// </summary>
public sealed class CrsEnrolmentAuditTests
{
    [Theory]
    [InlineData(nameof(CourseEnrolment.EnrolledBy))]
    [InlineData(nameof(CourseEnrolment.EnrolledAt))]
    public void ADV_BR_01_Audit_columns_are_nullable_without_default_or_foreign_key(string propertyName)
    {
        using var db = CreateContext();
        var entity = db.Model.FindEntityType(typeof(CourseEnrolment))!;
        var property = entity.FindProperty(propertyName)!;

        // Eski ve aktarılmış kayıtlar için geçmiş bilgi uydurulmaz: sütun boş kalabilir ve varsayılan değer almaz.
        Assert.True(property.IsNullable);
        Assert.Null(property.GetDefaultValue());
        Assert.Null(property.GetDefaultValueSql());
        Assert.False(property.IsForeignKey()); // Kullanıcı AUTH bağlamındadır; CRS'den FK kurulmaz.
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public async Task ADV_BR_01_Invalid_enrolling_user_is_rejected_before_database_access(int enrolledBy)
    {
        await using var db = CreateContext();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            new CrsService(db).EnrolAsync(new() { CourseId = 1, UserId = 42, Role = "Student" }, enrolledBy));

        Assert.Empty(db.ChangeTracker.Entries());
    }

    private static CrsDbContext CreateContext() => new(
        new DbContextOptionsBuilder<CrsDbContext>()
            .UseNpgsql("Host=127.0.0.1;Database=unit_test_never_connects;Username=unused;Password=unused")
            .AddInterceptors(new RejectConnection()).Options);

    private sealed class RejectConnection : DbConnectionInterceptor
    {
        public override InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData, InterceptionResult result)
            => throw new InvalidOperationException("This unit test must not open a database connection.");
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData,
            InterceptionResult result, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("This unit test must not open a database connection.");
    }
}
