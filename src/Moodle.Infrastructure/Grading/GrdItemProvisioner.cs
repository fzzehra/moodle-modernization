using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Moodle.Application.Abstractions;
using Moodle.Application.Errors;
using Moodle.Domain.Grading;
using Npgsql;

namespace Moodle.Infrastructure.Grading;

/// <summary>
/// YZ destekli (Claude Code). <see cref="IGradeItemProvisioner"/> gerçeklemesi. Kalem, not kaydı
/// (<see cref="GrdService.SaveAssignmentGradeAsync"/>) ve ders silme temizliği (<see cref="GrdCourseDeletedExtension"/>)
/// ile aynı ders kilidi altında oluşturulur: aynı ödev için eşzamanlı çağrılar sıraya girer, silinmiş derse kalem açılmaz.
/// Ödev başına tek kalem kuralını ayrıca <c>grd_items.AssignmentId</c> kısmi benzersiz indeksi korur.
/// </summary>
public sealed class GrdItemProvisioner(GrdDbContext db, ICourseDirectory courses) : IGradeItemProvisioner
{
    /// <summary>GRD ders kilidinin ad alanı ('ASGC'); GrdService ve GrdCourseDeletedExtension ile aynı.</summary>
    internal const int CourseLockNamespace = 0x41534743;

    public async Task<int> EnsureAssignmentItemAsync(int assignmentId, int courseId, string title, CancellationToken ct = default) =>
        (await EnsureAsync(assignmentId, courseId, title, ct)).ItemId;

    /// <summary>
    /// <see cref="EnsureAssignmentItemAsync"/> ile aynı işlem; ayrıca kalemi bu çağrının oluşturup oluşturmadığını bildirir.
    /// <c>Created</c> false ise kalem zaten vardı ya da kilit beklenirken eşzamanlı bir çağrı (ör. ilk not girişi) açtı.
    /// GRD içi (backfill sayımı); ortak arayüz değişmedi.
    /// </summary>
    internal async Task<(int ItemId, bool Created)> EnsureAsync(int assignmentId, int courseId, string title, CancellationToken ct)
    {
        Validate(assignmentId, courseId, title);

        // Hızlı yol: kalem zaten varsa kilit alınmaz, hiçbir şey yazılmaz.
        if (await FindAsync(assignmentId, ct) is { } existing)
            return (RequireSameCourse(existing, courseId), false);

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({CourseLockNamespace},{courseId})", ct);
            // Kilit beklenirken başka bir çağrı kalemi oluşturmuş olabilir.
            if (await FindAsync(assignmentId, ct) is { } created)
                return (RequireSameCourse(created, courseId), false);
            if (await courses.FindAsync(courseId, ct) is null)
                throw AppException.NotFound("Course not found.");

            var item = NewItem(assignmentId, courseId, title);
            db.Items.Add(item);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return (item.Id, true);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Aynı ödev farklı bir ders kimliğiyle eşzamanlı çağrıldıysa (kilitler farklı): indeks tek kalemi korur.
            db.ChangeTracker.Clear();
            var winner = await FindAsync(assignmentId, ct)
                ?? throw new InvalidOperationException("Not kalemi benzersizlik ihlalinden sonra bulunamadı.", ex);
            return (RequireSameCourse(winner, courseId), false);
        }
    }

    /// <summary>
    /// Çağıranın (ASG ödev oluşturma) transaction'ında kalem açar. Ayrı bir bağlantı ve transaction açılmaz: GRD bağlamı
    /// çağıranın bağlantısı üzerinde kurulup <c>UseTransactionAsync</c> ile katılır. ASG yazma çiti aynı ders kilidini
    /// ('ASGC', ders) bu oturumda zaten tuttuğundan kilit yeniden girilir; kilit sırası (ders → ödev) değişmez.
    /// Benzersizlik ihlali yakalanmaz: PostgreSQL transaction'ı bozulduğundan hata çağırana gider ve her şey geri alınır.
    /// </summary>
    public async Task<int> EnsureAssignmentItemAsync(int assignmentId, int courseId, string title, DbTransaction transaction,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        var connection = transaction.Connection
            ?? throw new InvalidOperationException("Ortak transaction tamamlanmış; not kalemi açılamaz.");
        Validate(assignmentId, courseId, title);
        RequireSameDatabase(connection);

        await using var shared = new GrdDbContext(new DbContextOptionsBuilder<GrdDbContext>().UseNpgsql(connection).Options);
        await shared.Database.UseTransactionAsync(transaction, ct);
        await shared.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({CourseLockNamespace},{courseId})", ct);
        if (await shared.Items.AsNoTracking().SingleOrDefaultAsync(x => x.AssignmentId == assignmentId, ct) is { } existing)
            return RequireSameCourse(existing, courseId);
        // Kilit altında: ders silme commit edildiyse kalem açılmaz, çağıranın ödev kaydı da geri alınır.
        if (await courses.FindAsync(courseId, ct) is null)
            throw AppException.NotFound("Course not found.");

        var item = NewItem(assignmentId, courseId, title);
        shared.Items.Add(item);
        await shared.SaveChangesAsync(ct);
        return item.Id;
    }

    /// <summary>
    /// ASG ve GRD aynı PostgreSQL veritabanını göstermeli; aksi hâlde tek transaction mümkün değildir. Hata iletisi bağlantı
    /// dizesini, sunucu adını ya da parolayı içermez.
    /// </summary>
    private void RequireSameDatabase(DbConnection connection)
    {
        var grd = new NpgsqlConnectionStringBuilder(db.Database.GetConnectionString());
        var caller = new NpgsqlConnectionStringBuilder(connection.ConnectionString);
        if (!string.Equals(grd.Host, caller.Host, StringComparison.OrdinalIgnoreCase) || grd.Port != caller.Port
            || grd.Database != caller.Database || grd.Username != caller.Username)
            throw new AppException("grade_item_transaction_unavailable",
                "The grade item cannot be created in the same transaction as the assignment: ASG and GRD do not use the same database.", 503);
    }

    private static GradeItem NewItem(int assignmentId, int courseId, string title) => new()
    {
        CourseId = courseId,
        AssignmentId = assignmentId,
        Type = GradeItemType.Assignment,
        Name = title.Length > 255 ? title[..255] : title,
        MinScore = GrdService.DefaultMinScore,
        MaxScore = GrdService.DefaultMaxScore,
    };

    /// <summary>
    /// Dry-run için: <see cref="EnsureAsync"/>'in yazmadan önce vereceği hataları (422 girdi, 404 bilinmeyen ders) kilit
    /// almadan ve yazmadan üretir. Kalem varlığı ve ders uyuşmazlığı çağıranın kendi okumasıyla değerlendirilir.
    /// </summary>
    internal async Task CheckCanCreateAsync(int assignmentId, int courseId, string title, CancellationToken ct)
    {
        Validate(assignmentId, courseId, title);
        if (await courses.FindAsync(courseId, ct) is null)
            throw AppException.NotFound("Course not found.");
    }

    private static void Validate(int assignmentId, int courseId, string title)
    {
        if (assignmentId <= 0)
            throw AppException.Validation("invalid_assignment", "Invalid assignment.");
        if (courseId <= 0)
            throw AppException.Validation("invalid_course", "Invalid course.");
        if (string.IsNullOrWhiteSpace(title))
            throw AppException.Validation("validation_failed", "Assignment name cannot be empty.");
    }

    private Task<GradeItem?> FindAsync(int assignmentId, CancellationToken ct) =>
        db.Items.AsNoTracking().SingleOrDefaultAsync(x => x.AssignmentId == assignmentId, ct);

    private static int RequireSameCourse(GradeItem item, int courseId) =>
        item.CourseId == courseId
            ? item.Id
            : throw AppException.Conflict("grade_item_course_mismatch", "The grade item of the assignment belongs to another course.");
}
