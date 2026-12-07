using Microsoft.EntityFrameworkCore;
using Moodle.Application.Abstractions;
using Moodle.Application.Errors;

namespace Moodle.Infrastructure.Grading;

/// <summary>Kalemi tamamlanamayan ödev ve nedeni (<see cref="AppException.Code"/>).</summary>
public sealed record GradeItemBackfillFailure(int AssignmentId, int CourseId, string Code);

/// <summary>
/// <see cref="GrdItemBackfill.RunAsync"/> sonucu.
/// <list type="bullet">
/// <item><description><see cref="Scanned"/>: incelenen ödev.</description></item>
/// <item><description><see cref="AlreadyPresent"/>: kalemi zaten olan ödev; dokunulmadı.</description></item>
/// <item><description><see cref="Missing"/>: inceleme anında kalemi olmayan ödev.</description></item>
/// <item><description><see cref="Created"/>: kalemi bu çalışmanın açtığı ödev. Dry-run'da açılacak olanlar: gerçek
/// çalıştırmanın ön kontrollerinden (422 girdi, 404 bilinmeyen ders) geçen eksik ödevler.</description></item>
/// <item><description><see cref="CreatedConcurrently"/>: incelemede eksik olup kalemi eşzamanlı bir çağrının (ilk not girişi,
/// başka bir backfill) açtığı ödev; bu çalışma yazmadı. Dry-run'da 0.</description></item>
/// </list>
/// Eksik ödevler için <c>Missing = Created + CreatedConcurrently + (eksik ödevlerin hataları)</c>.
/// </summary>
public sealed record GradeItemBackfillResult(
    int Scanned,
    int AlreadyPresent,
    int Missing,
    int Created,
    int CreatedConcurrently,
    IReadOnlyList<GradeItemBackfillFailure> Failures);

/// <summary>
/// YZ destekli (Claude Code). WBS-5 T-GRD-03: not kalemi olmayan mevcut ödevlere kalemi
/// <see cref="IGradeItemProvisioner.EnsureAssignmentItemAsync"/> üzerinden açar.
/// <list type="bullet">
/// <item><description>İdempotent: kalemi olan ödeve hiç yazmaz. Ad, puan sınırları, kilit, gizlilik, notlar ve diğer
/// alanlar korunur. Tekrar çalıştırma yeni kayıt üretmez.</description></item>
/// <item><description>Her kalem kendi kısa transaction'ında ve GRD ders kilidi altında açılır. Yarıda kalan çalışma
/// yeniden başlatılınca kaldığı yerden tamamlanır.</description></item>
/// <item><description>Bir ödevin hatası (bilinmeyen ders 404, başka derse bağlı kalem 409, boş başlık 422) çalışmayı
/// durdurmaz; <see cref="GradeItemBackfillResult.Failures"/> içinde raporlanır.</description></item>
/// <item><description>İlk not girişinde kalem açma (<see cref="GrdService.SaveAssignmentGradeAsync"/>) değişmedi.</description></item>
/// </list>
/// </summary>
public sealed class GrdItemBackfill(GrdDbContext db, IAssignmentQuery assignments, GrdItemProvisioner provisioner)
{
    public const int DefaultBatchSize = 200;

    public async Task<GradeItemBackfillResult> RunAsync(bool dryRun = false, int batchSize = DefaultBatchSize,
        CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(batchSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(batchSize, IAssignmentQuery.MaxListLimit);

        int scanned = 0, present = 0, missing = 0, created = 0, concurrent = 0;
        var failures = new List<GradeItemBackfillFailure>();
        var afterId = 0;
        while (await assignments.ListAsync(afterId, batchSize, ct) is { Count: > 0 } page)
        {
            var ids = page.Select(a => a.Id).ToArray();
            var existing = await db.Items.AsNoTracking()
                .Where(i => i.AssignmentId != null && ids.Contains(i.AssignmentId.Value))
                .Select(i => new { AssignmentId = i.AssignmentId!.Value, i.CourseId })
                .ToDictionaryAsync(i => i.AssignmentId, i => i.CourseId, ct);

            foreach (var assignment in page)
            {
                scanned++;
                if (existing.TryGetValue(assignment.Id, out var itemCourseId))
                {
                    if (itemCourseId == assignment.CourseId) present++;
                    else failures.Add(new(assignment.Id, assignment.CourseId, "grade_item_course_mismatch"));
                    continue;
                }

                missing++;
                try
                {
                    if (dryRun)
                    {
                        // Gerçek çalıştırmayla aynı ön kontroller; kilit alınmaz, yazılmaz.
                        await provisioner.CheckCanCreateAsync(assignment.Id, assignment.CourseId, assignment.Title, ct);
                        created++;
                    }
                    else if ((await provisioner.EnsureAsync(assignment.Id, assignment.CourseId, assignment.Title, ct)).Created)
                        created++;
                    else
                        concurrent++;
                }
                catch (AppException ex) when (ex.StatusCode is 404 or 409 or 422)
                {
                    failures.Add(new(assignment.Id, assignment.CourseId, ex.Code));
                }
            }

            db.ChangeTracker.Clear();
            if (page[^1].Id <= afterId)
                throw new InvalidOperationException("IAssignmentQuery.ListAsync kimliğe göre artan sayfa döndürmedi.");
            afterId = page[^1].Id;
        }
        return new(scanned, present, missing, created, concurrent, failures);
    }
}
