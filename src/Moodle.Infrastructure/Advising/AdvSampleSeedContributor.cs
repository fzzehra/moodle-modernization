using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Moodle.Application.Seeding;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Auth;

namespace Moodle.Infrastructure.Advising;

public sealed class AdvSampleSeedContributor(AdvDbContext adv, AuthDbContext auth,
    IPasswordHasher<AppUser> hasher, IHostEnvironment environment, TimeProvider clock) : ISeedContributor
{
    public int Order => 21;
    public string Name => "ADV: örnek danışman atamaları";

    public async Task SeedAsync(SeedDataset data, CancellationToken ct = default)
    {
        if (!environment.IsDevelopment() && !environment.IsEnvironment("Testing")) return;

        // AUTH can skip occupied IDs. Never grant access based on the numeric mapping alone.
        var advisorId = data.UserId("danisman1");
        if (!await IsSampleUserAsync(data, "danisman1", ct)) return;

        foreach (var name in new[] { "ogrenci1", "ogrenci2" })
        {
            var studentId = data.UserId(name);
            // Respect both existing assignments and deliberate deactivations.
            if (await adv.AdvisorAssignments.AnyAsync(a => a.StudentUserId == studentId, ct)
                || !await IsSampleUserAsync(data, name, ct)) continue;

            adv.AdvisorAssignments.Add(new AdvisorAssignment
            {
                AdvisorUserId = advisorId, StudentUserId = studentId,
                Active = true, AssignedAt = clock.GetUtcNow()
            });
        }
        await adv.SaveChangesAsync(ct);
    }

    private async Task<bool> IsSampleUserAsync(SeedDataset data, string username, CancellationToken ct)
    {
        var seed = data.Users.Single(u => u.Username == username);
        var id = data.UserId(username);
        var user = await auth.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, ct);
        return user is { Deleted: false, Suspended: false, PasswordHash: not null }
            && user.UserName == seed.Username && user.Email == seed.Email
            && hasher.VerifyHashedPassword(user, user.PasswordHash, seed.Username) != PasswordVerificationResult.Failed;
    }
}
