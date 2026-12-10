
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moodle.Application.Abstractions;
using Moodle.Application.Courses;
using Moodle.Domain.Courses;

namespace Moodle.Infrastructure.Courses;

// gate/logger: K1/K3 (docs/ADV-Ortak-Sozlesmeler-v3.md §6). gate null ise (ADV'siz birim testleri) yalnızca CRS ders kilidi alınır.
public sealed class CrsService(CrsDbContext db, IStudentCapacityGate? gate = null, ILogger<CrsService>? logger = null,
    ICourseDeletionGuard? deletionGuard = null, TimeProvider? clock = null)
    : ICourseDirectory, ICourseCatalogQuery, IEnrolmentQuery, IAssignmentLearnerQuery
{
    private readonly CrsQueryCache cache = new();
    private readonly ILogger log = logger ?? NullLogger<CrsService>.Instance;
    private readonly TimeProvider time = clock ?? TimeProvider.System;

    private bool BypassCache => db.Database.CurrentTransaction is not null ||
        System.Transactions.Transaction.Current is not null ||
        db.GetService<IDbContextTransactionManager>() is ITransactionEnlistmentManager { EnlistedTransaction: not null };

    private async Task<CrsQueryCache.Stamp> RevisionAsync(bool enrolments, int? courseId, CancellationToken ct)
    {
        var kinds = enrolments
            ? new[] { "enrolment.created", "enrolment.updated", "enrolment.deleted" }
            : new[] { "course.created", "course.updated", "course.deleted" };
        var row = await db.Database.SqlQuery<CacheRevision>($"""
            SELECT count(*) AS "Count", COALESCE(max("Id"), 0) AS "LastId"
            FROM crs_events WHERE "Kind" = ANY ({kinds})
                AND ({courseId}::integer IS NULL OR "CourseId" = {courseId})
            """).SingleAsync(ct);
        return new(row.Count, row.LastId);
    }

    private sealed class CacheRevision
    {
        public long Count { get; set; }
        public long LastId { get; set; }
    }

    private static Course? CopyCourse(Course? x) => x is null ? null : new()
    {
        Id = x.Id, CategoryId = x.CategoryId, FullName = x.FullName, ShortName = x.ShortName,
        IdNumber = x.IdNumber, Visible = x.Visible, StartDate = x.StartDate, EndDate = x.EndDate
    };

    private static CourseEnrolment? CopyEnrolment(CourseEnrolment? x) => x is null ? null : new()
    {
        Id = x.Id, CourseId = x.CourseId, UserId = x.UserId, Suspended = x.Suspended,
        Role = x.Role, StartsAt = x.StartsAt, EndsAt = x.EndsAt,
        EnrolledBy = x.EnrolledBy, EnrolledAt = x.EnrolledAt
    };

    public Task<CourseCategory?> FindCategoryAsync(int id, CancellationToken ct = default) =>
        db.Categories.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);

    public Task<Course?> FindCourseAsync(int id, CancellationToken ct = default) =>
        cache.ReadAsync($"course:{id}", BypassCache,
            () => RevisionAsync(false, id, ct),
            () => db.Courses.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct), CopyCourse);

    public Task<CourseEnrolment?> FindEnrolmentAsync(int courseId, int id, CancellationToken ct = default) =>
        cache.ReadAsync($"enrolment:{courseId}:{id}", BypassCache,
            () => RevisionAsync(true, courseId, ct),
            () => db.Enrolments.AsNoTracking().SingleOrDefaultAsync(x => x.CourseId == courseId && x.Id == id, ct), CopyEnrolment);

    public async Task<CourseInfo?> FindAsync(
        int courseId, CancellationToken ct = default)
    {
        var course = await FindCourseAsync(courseId, ct);
        return course is null ? null : new CourseInfo(course.Id, course.CategoryId, course.FullName,
            course.ShortName, course.Visible, course.StartDate, course.EndDate);
    }

    // PLAN'ın müfredat girdisi (WBS-1 §5.2, ICourseCatalogQuery). Tek dersi dönen FindAsync'in toplu karşılığı.
    public async Task<IReadOnlyList<CourseInfo>> ListAllAsync(CancellationToken ct = default) =>
        (await ListCoursesAsync(ct))
            .Select(c => new CourseInfo(c.Id, c.CategoryId, c.FullName, c.ShortName, c.Visible, c.StartDate, c.EndDate))
            .ToList();

    public async Task<bool> IsActivelyEnrolledAsync(
        int userId, int courseId, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        return await db.Enrolments.AsNoTracking()
            .AnyAsync(x =>
                x.UserId == userId &&
                x.CourseId == courseId &&
                !x.Suspended &&
                (!x.StartsAt.HasValue || x.StartsAt <= now) &&
                (!x.EndsAt.HasValue || x.EndsAt > now), ct);
    }

    public async Task<string?> FindActiveRoleAsync(int userId, int courseId, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        return await db.Enrolments.AsNoTracking()
            .Where(x =>
                x.UserId == userId &&
                x.CourseId == courseId &&
                !x.Suspended &&
                (!x.StartsAt.HasValue || x.StartsAt <= now) &&
                (!x.EndsAt.HasValue || x.EndsAt > now))
            .Select(x => x.Role)
            .SingleOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<int>> ListEnrolledUserIdsAsync(
        int courseId, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        return await db.Enrolments.AsNoTracking()
            .Where(x =>
                x.CourseId == courseId &&
                !x.Suspended &&
                (!x.StartsAt.HasValue || x.StartsAt <= now) &&
                (!x.EndsAt.HasValue || x.EndsAt > now))
            .Select(x => x.UserId)
            .ToListAsync(ct);
    }

    // ASG individual submissions: active Student enrolments only, never all enrolled roles.
    public async Task<IReadOnlyList<int>> ListRequiredLearnerIdsAsync(int courseId, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        return await db.Enrolments.AsNoTracking()
            .Where(x => x.CourseId == courseId && x.Role == "Student" && !x.Suspended
                && (!x.StartsAt.HasValue || x.StartsAt <= now)
                && (!x.EndsAt.HasValue || x.EndsAt > now))
            .Select(x => x.UserId).Distinct().OrderBy(id => id).ToListAsync(ct);
    }

    public Task<List<Course>> ListCoursesAsync(
        CancellationToken ct = default) =>
        cache.ReadAsync("courses", BypassCache,
            () => RevisionAsync(false, null, ct),
            () => db.Courses.AsNoTracking().OrderBy(x => x.FullName).ToListAsync(ct),
            list => list.Select(x => CopyCourse(x)!).ToList());

    public Task<List<CourseCategory>> ListCategoriesAsync(
        CancellationToken ct = default) =>
        db.Categories.AsNoTracking()
            .OrderBy(x => x.Name).ToListAsync(ct);

    public Task<List<CourseEnrolment>> ListEnrolmentsAsync(
        int courseId, CancellationToken ct = default) =>
        cache.ReadAsync($"enrolments:{courseId}", BypassCache,
            () => RevisionAsync(true, courseId, ct),
            () => db.Enrolments.AsNoTracking().Where(x => x.CourseId == courseId).ToListAsync(ct),
            list => list.Select(x => CopyEnrolment(x)!).ToList());

    public async Task<CourseCategory> SaveCategoryAsync(
        CourseCategory category, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(category.Name) || category.Name.Length > 255 ||
            category.Name.Any(char.IsControl))
            throw new ArgumentException("Geçersiz kategori adı.");

        if (category.ParentId == category.Id && category.Id != 0)
            throw new ArgumentException(
                "Kategori kendisinin üst kategorisi olamaz.");

        if (category.ParentId.HasValue &&
            !await db.Categories.AnyAsync(
                x => x.Id == category.ParentId.Value, ct))
            throw new ArgumentException("Üst kategori bulunamadı.");

        var parentId = category.ParentId;
        var visited = new HashSet<int>();
        while (parentId.HasValue)
        {
            if (parentId == category.Id || !visited.Add(parentId.Value))
                throw new ArgumentException("Kategori hiyerarşisi döngü içeremez.");
            parentId = await db.Categories.Where(x => x.Id == parentId.Value)
                .Select(x => x.ParentId).SingleAsync(ct);
        }

        if (category.Id == 0)
            db.Categories.Add(category);
        else
        {
            var current = await db.Categories.FindAsync(
                [category.Id], ct)
                ?? throw new KeyNotFoundException(
                    "Kategori bulunamadı.");

            current.Name = category.Name;
            current.ParentId = category.ParentId;
            category = current;
        }

        await db.SaveChangesAsync(ct);
        return category;
    }

    public async Task DeleteCategoryAsync(
        int id, CancellationToken ct = default)
    {
        var category = await db.Categories.FindAsync([id], ct)
            ?? throw new KeyNotFoundException("Kategori bulunamadı.");

        if (await db.Courses.AnyAsync(
                x => x.CategoryId == id, ct) ||
            await db.Categories.AnyAsync(
                x => x.ParentId == id, ct))
        {
            // Preserve the existing service exception contract for callers.
            var conflict = new CrsConflictException("category_not_empty", "Kategori boş değil.");
            throw new InvalidOperationException(conflict.Message, conflict);
        }

        db.Categories.Remove(category);
        await db.SaveChangesAsync(ct);
    }

    // YZ destekli: ders oluşturma ve güncelleme.
    public async Task<Course> SaveCourseAsync(
        Course course, CancellationToken ct = default)
    {
        CourseValidation.Validate(
            course.FullName, course.ShortName, course.IdNumber,
            course.StartDate, course.EndDate);

        course.IdNumber = string.IsNullOrWhiteSpace(course.IdNumber) ? null : course.IdNumber;
        course.StartDate = course.StartDate?.ToUniversalTime();
        course.EndDate = course.EndDate?.ToUniversalTime();

        if (!await db.Categories.AnyAsync(
            x => x.Id == course.CategoryId, ct))
            throw new ArgumentException("Kategori bulunamadı.");

        if (await db.Courses.AnyAsync(
            x => x.Id != course.Id &&
                 x.ShortName == course.ShortName, ct))
            throw new CrsConflictException("course_short_name_conflict", "Kısa ad benzersiz olmalıdır.");

        if (!string.IsNullOrWhiteSpace(course.IdNumber) &&
            await db.Courses.AnyAsync(
                x => x.Id != course.Id &&
                     x.IdNumber == course.IdNumber, ct))
            throw new CrsConflictException("course_id_number_conflict", "Kimlik numarası benzersiz olmalıdır.");

        if (course.Id == 0)
            db.Courses.Add(course);
        else
        {
            var current = await db.Courses.FindAsync(
                [course.Id], ct)
                ?? throw new KeyNotFoundException("Ders bulunamadı.");

            current.CategoryId = course.CategoryId;
            current.FullName = course.FullName;
            current.ShortName = course.ShortName;
            current.IdNumber = course.IdNumber;
            current.Visible = course.Visible;
            current.StartDate = course.StartDate;
            current.EndDate = course.EndDate;
            course = current;
        }

        await db.SaveChangesAsync(ct);
        return course;
    }

    public Task DeleteCourseAsync(int id, CancellationToken ct = default) =>
        WithDeletionGuardAsync(id, () => DeleteCourseUnderGuardAsync(id, ct), ct);

    internal Task<T> WithDeletionGuardAsync<T>(int id, Func<Task<T>> operation, CancellationToken ct) =>
        deletionGuard is null ? operation() : deletionGuard.RunAsync(id, operation, ct);

    internal Task<bool> DeleteCourseUnderGuardAsync(int id, CancellationToken ct)
    {
        var operations = new CrsCourseOperationRegistry(db);
        return operations.WithCourseLockAsync(id, async () =>
        {
            await operations.EnsureDeletionAllowedAsync(id, ct);
            var course = await db.Courses.FindAsync([id], ct)
                ?? throw new KeyNotFoundException("Ders bulunamadı.");
            db.Courses.Remove(course);
            await db.SaveChangesAsync(ct);
            return true;
        }, ct);
    }

    // Kaydı yapan bilinmiyorsa EnrolledBy null kalır; kayıt zamanı yine yazılır.
    public Task<CourseEnrolment> EnrolAsync(
        CourseEnrolment enrolment, CancellationToken ct = default) =>
        EnrolAsync(enrolment, enrolledByUserId: null, ct);

    // YZ taslağıdır; elle geliştirilmiş olarak raporlanmamalıdır.
    // ADV-BR-01 (U-10 önerisi): EnrolledBy ve EnrolledAt yalnızca burada, sunucu tarafında yazılır; çağıranın
    // varlıkta gönderdiği değerler dikkate alınmaz. Güncelleme yolları bu iki alanı değiştirmez.
    public async Task<CourseEnrolment> EnrolAsync(
        CourseEnrolment enrolment, int? enrolledByUserId, CancellationToken ct = default)
    {
        if (enrolledByUserId is <= 0)
            throw new ArgumentException("Geçersiz kaydı yapan kullanıcı.");
        CourseValidation.ValidateRole(enrolment.Role);
        enrolment.StartsAt = enrolment.StartsAt?.ToUniversalTime();
        enrolment.EndsAt = enrolment.EndsAt?.ToUniversalTime();
        if (enrolment.UserId <= 0)
            throw new ArgumentException("Geçersiz kullanıcı.");

        if (!await db.Courses.AnyAsync(
            x => x.Id == enrolment.CourseId, ct))
            throw new ArgumentException("Ders bulunamadı.");

        CourseValidation.ValidateEnrolmentDates(enrolment.StartsAt, enrolment.EndsAt);

        // K1/K3: Student kaydı ADV kontenjan protokolüne katılır; yetkili elle kayıt kontenjanı aşabilir, aşım loglanır.
        return await WithEnrolmentProtocolAsync(enrolment.CourseId, enrolment.Role == CrsCourseEnrolmentCommand.StudentRole, async max =>
        {
            if (await db.Enrolments.AnyAsync(
                x => x.CourseId == enrolment.CourseId &&
                     x.UserId == enrolment.UserId, ct))
                throw new CrsConflictException("enrolment_conflict", "Kullanıcı zaten kayıtlı.");

            enrolment.EnrolledBy = enrolledByUserId;
            enrolment.EnrolledAt = UtcNowAtDatabasePrecision(time);
            await LogIfOverCapacityAsync(enrolment, wasCounted: false, max, ct);
            db.Enrolments.Add(enrolment);
            await db.SaveChangesAsync(ct);
            return enrolment;
        }, ct);
    }

    /// <summary>
    /// K1 kilit sırası: Student'ı etkileyebilecek yazımda önce ADV kontenjan kilidi (gate, ADV bağlantısı), sonra
    /// CRS ders kilidi (bu bağlantı). Diğer yazımlar yalnızca CRS ders kilidini alır. CRS kilidi tutarken ADV çağrılmaz.
    /// </summary>
    private Task<T> WithEnrolmentProtocolAsync<T>(int courseId, bool affectsStudents, Func<int?, Task<T>> write, CancellationToken ct)
    {
        var operations = new CrsCourseOperationRegistry(db);
        return affectsStudents && gate is not null
            ? gate.RunAsync(courseId, max => operations.WithCourseLockAsync(courseId, () => write(max), ct), ct)
            : operations.WithCourseLockAsync(courseId, () => write(null), ct);
    }

    // Çağıran CRS ders kilidini tutmalıdır; sayım ve ekleme/güncelleme aynı transaction'dadır.
    // K2: yalnızca kontenjandan sayılmayan bir durumdan sayılan duruma geçiş (ileri tarihli Student dahil) sayımı artırır.
    private async Task LogIfOverCapacityAsync(CourseEnrolment after, bool wasCounted, int? max, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        if (max is null || wasCounted || !CrsCourseEnrolmentCommand.CountsTowardCapacity(after, now)) return;
        var others = await CrsCourseEnrolmentCommand.CountCapacityStudentsAsync(db, after.CourseId, now, after.UserId, ct);
        if (others >= max)
            CrsCourseEnrolmentCommand.LogOverCapacity(log, after.CourseId, after.UserId, after.EnrolledBy, others + 1, max);
    }

    // PostgreSQL timestamptz mikrosaniye saklar; yanıttaki değer veritabanındakiyle aynı olsun diye kırpılır.
    // U-10: kayıt zamanı sunucu saatidir ve TimeProvider üzerinden okunur.
    internal static DateTimeOffset UtcNowAtDatabasePrecision(TimeProvider clock)
    {
        var now = clock.GetUtcNow();
        return now.AddTicks(-(now.Ticks % 10));
    }

    // Durum ve rol günceller; kayıt tarihleri değişmez.
    public Task UpdateEnrolmentAsync(
        int id, bool suspended, string role,
        CancellationToken ct = default) =>
        UpdateEnrolmentCoreAsync(id, suspended, role, updateDates: false, null, null, ct);

    // YZ destekli (Claude Code), CRS-FR-07: durum, rol ve başlangıç/bitiş zamanı birlikte güncellenir.
    public Task UpdateEnrolmentAsync(
        int id, bool suspended, string role,
        DateTimeOffset? startsAt, DateTimeOffset? endsAt,
        CancellationToken ct = default) =>
        UpdateEnrolmentCoreAsync(id, suspended, role, updateDates: true, startsAt, endsAt, ct);

    private async Task UpdateEnrolmentCoreAsync(
        int id, bool suspended, string role, bool updateDates,
        DateTimeOffset? startsAt, DateTimeOffset? endsAt, CancellationToken ct)
    {
        var enrolment = await db.Enrolments.FindAsync([id], ct)
            ?? throw new KeyNotFoundException("Kayıt bulunamadı.");

        CourseValidation.ValidateRole(role);
        if (updateDates)
        {
            startsAt = startsAt?.ToUniversalTime();
            endsAt = endsAt?.ToUniversalTime();
            CourseValidation.ValidateEnrolmentDates(startsAt, endsAt);
        }

        var now = DateTimeOffset.UtcNow;
        var after = new CourseEnrolment
        {
            CourseId = enrolment.CourseId, UserId = enrolment.UserId, Role = role, Suspended = suspended,
            StartsAt = updateDates ? startsAt : enrolment.StartsAt, EndsAt = updateDates ? endsAt : enrolment.EndsAt,
        };
        var noOp = enrolment.Suspended == after.Suspended && enrolment.Role == after.Role
            && enrolment.StartsAt == after.StartsAt && enrolment.EndsAt == after.EndsAt;
        // K1/K2/K3: sonucu kontenjandan sayılan (ileri tarihli dahil) her gerçek yazım protokole katılır; önceki durum kilit
        // altında yeniden okunur. Böylece kilitsiz okumadan sonra eşzamanlı askıya alınan bir kayıt kilitsiz yoldan yeniden
        // sayılır hâle gelemez. Değişmeyen güncelleme (NFR-05: bağlantı açılmaz) ve sonucu sayılmayan güncelleme sayımı artıramaz.
        if (!noOp && CrsCourseEnrolmentCommand.CountsTowardCapacity(after, now))
        {
            await WithEnrolmentProtocolAsync(enrolment.CourseId, affectsStudents: true, async max =>
            {
                await db.Entry(enrolment).ReloadAsync(ct); // Kilit altında güncel satır.
                if (db.Entry(enrolment).State == EntityState.Detached)
                    throw new KeyNotFoundException("Kayıt bulunamadı.");
                var wasCounted = CrsCourseEnrolmentCommand.CountsTowardCapacity(enrolment, DateTimeOffset.UtcNow);
                Apply(enrolment);
                await LogIfOverCapacityAsync(enrolment, wasCounted, max, ct);
                await db.SaveChangesAsync(ct);
                return true;
            }, ct);
            return;
        }

        Apply(enrolment);
        await db.SaveChangesAsync(ct);

        void Apply(CourseEnrolment target)
        {
            target.Suspended = suspended;
            target.Role = role;
            if (updateDates)
            {
                target.StartsAt = startsAt;
                target.EndsAt = endsAt;
            }
        }
    }

    public async Task UnenrolAsync(
        int id, CancellationToken ct = default)
    {
        var enrolment = await db.Enrolments.FindAsync([id], ct)
            ?? throw new KeyNotFoundException("Kayıt bulunamadı.");

        db.Enrolments.Remove(enrolment);
        await db.SaveChangesAsync(ct);
    }
}
