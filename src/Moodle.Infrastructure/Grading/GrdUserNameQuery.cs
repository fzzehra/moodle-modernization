using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moodle.Application.Abstractions;
using Moodle.Infrastructure.Auth;

namespace Moodle.Infrastructure.Grading;

// YZ destekli (Claude Code): not defteri, puan ekranı ve danışman onay listesinde öğrenci adları (GRD-FR-01, GRD-FR-03, ADV-FR-04).
/// <summary>
/// <see cref="IUserNameQuery"/> gerçeklemesi. AUTH'un kullanıcı tablosunu GRD tarafında <b>salt okur</b>
/// (<c>AsNoTracking</c>, tek sorgu); AUTH verisine hiçbir şey yazmaz.
/// </summary>
public sealed class GrdUserNameQuery(AuthDbContext auth, ILogger<GrdUserNameQuery> logger) : IUserNameQuery
{
    private static readonly IReadOnlyDictionary<int, string> None = new Dictionary<int, string>();

    public async Task<IReadOnlyDictionary<int, string>> GetDisplayNamesAsync(
        IReadOnlyCollection<int> userIds, CancellationToken ct = default)
    {
        if (userIds.Count == 0) return None;
        var ids = userIds.Distinct().ToList();
        try
        {
            var users = await auth.Users.AsNoTracking()
                .Where(x => ids.Contains(x.Id) && !x.Deleted)
                .Select(x => new { x.Id, x.FirstName, x.LastName, x.UserName })
                .ToListAsync(ct);

            var names = new Dictionary<int, string>();
            foreach (var user in users)
            {
                var name = $"{user.FirstName} {user.LastName}".Trim();
                if (name.Length == 0) name = user.UserName ?? "";
                if (name.Length > 0) names[user.Id] = name;
            }

            return names;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "User names could not be read; user IDs are shown instead.");
            return None;
        }
    }
}
