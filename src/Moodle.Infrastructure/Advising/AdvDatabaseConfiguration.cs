namespace Moodle.Infrastructure.Advising;

/// <summary>
/// ADV bağlantı dizesi. K1: ADV kontenjan kilidi PostgreSQL danışma kilidi olduğundan ADV ile CRS aynı
/// veritabanını kullanmalıdır; varsayılanlar (ConnectionStrings__Default) bunu sağlar.
/// </summary>
internal static class AdvDatabaseConfiguration
{
    internal static string ConnectionString =>
        Environment.GetEnvironmentVariable("ADV_CONNECTION_STRING")
        ?? Environment.GetEnvironmentVariable("ConnectionStrings__Default")
        ?? "Host=localhost;Port=5432;Database=moodle;Username=moodle;Password=moodle";
}
