using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Moodle.Infrastructure.Persistence;

/// <summary>
/// Bağlantı dizesi yapılandırılmamış bir DbContext'in oluşturulmasına izin verir; yalnızca gerçek bir veritabanı
/// bağlantısı açılırken (senkron ya da asenkron) anlaşılır bir hata verir. Mesaj yapılandırma değeri içermez.
/// Tek örnek kullanılır: her DbContext için yeni örnek EF'in iç servis sağlayıcı önbelleğini gereksiz büyütebilir.
/// </summary>
internal sealed class UnconfiguredConnectionInterceptor(Func<string> describeError) : DbConnectionInterceptor
{
    public override InterceptionResult ConnectionOpening(
        DbConnection connection, ConnectionEventData eventData, InterceptionResult result) =>
        throw new InvalidOperationException(describeError());

    public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
        DbConnection connection, ConnectionEventData eventData, InterceptionResult result,
        CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException(describeError());
}
