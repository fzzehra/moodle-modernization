using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Auth;
using Moodle.Application.Errors;
using Moodle.Application.Events;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Courses;
using Npgsql;

namespace Moodle.Infrastructure.Advising;

/// <summary>
/// YZ destekli (Claude Code): gerçek <see cref="IEnrolmentRequestService"/> (ADV 1; sözleşme §5.5, §6).
/// Kimlik <see cref="ICurrentUser"/>'dan okunur. Servisin kontrol sırasında 403 yoktur: oturumu olan her kullanıcı
/// kendi adına talep verebilir; 403 HTTP katmanındaki K4 yetenek denetimidir (sözleşme §5.5). Bilinmeyen ya da gizli ders 404'tür. Danışman onayı ders bazlıdır, varsayılan false (K5).
/// Otomatik onay: Pending satırı commit edilir; ardından talep satırı FOR UPDATE ile kilitlenir, K1 kapısı (ADV kilidi →
/// U-8 yaşam döngüsü → bağlayıcı sınır) altında komut çağrılır ve talep aynı ADV transaction'ında güncellenir. Sıra danışman
/// kararıyla (ADV 2) aynıdır: talep → K1 → yaşam döngüsü → CRS. K1 tutulurken hiçbir talep satırı beklenmez.
/// </summary>
public sealed class AdvEnrolmentRequestService(
    ICurrentUser user,
    IAccessPolicy policy,
    AdvDbContext adv,
    CrsDbContext crs,
    ICourseDirectory courses,
    IPrerequisiteQuery prerequisites,
    ICapacityQuery capacity,
    IAdvisorAssignmentQuery advisors,
    IStudentCapacityGate gate,
    ICourseEnrolmentCommand command,
    IDomainEventPublisher events) : IEnrolmentRequestService
{
    private readonly PrerequisiteVisibility _visibility = new(courses, policy);

    private const string ConflictMessage =
        "You have a suspended, expired, not yet started or different-role enrolment in this course.";

    public async Task<EnrolmentEligibility> GetEligibilityAsync(int courseId, CancellationToken ct = default)
    {
        var userId = RequireUser();
        var (evaluation, snapshot) = await LoadCourseAsync(userId, courseId, ct);
        var existing = await FindEnrolmentAsync(courseId, userId, ct);
        var active = existing is not null && CrsCourseEnrolmentCommand.IsActiveStudent(existing, DateTimeOffset.UtcNow);
        var pending = await FindPendingAsync(courseId, userId, ct);
        return new EnrolmentEligibility(courseId, evaluation, snapshot, await RequiresApprovalAsync(courseId, ct),
            active, existing is not null && !active, pending is null ? null : ToInfo(pending));
    }

    public async Task<EnrolmentRequestResult> SubmitAsync(int courseId, CancellationToken ct = default)
    {
        var userId = RequireUser();
        var (evaluation, snapshot) = await LoadCourseAsync(userId, courseId, ct);
        var existing = await FindEnrolmentAsync(courseId, userId, ct);
        var pending = await FindPendingAsync(courseId, userId, ct);

        if (existing is not null && CrsCourseEnrolmentCommand.IsActiveStudent(existing, DateTimeOffset.UtcNow))
        {
            // Yarım kalmış otomatik onay: CRS kaydı yapıldı, talep güncellenemedi. Kapı altında tamamlanır; kayıt kilit
            // altında artık etkin Student değilse (eşzamanlı askıya alma, silme) tamamlanmaz.
            if (pending is { RequiresAdvisorApproval: false })
                return await CompleteHalfFinishedAsync(pending, ct) is { } done
                    ? Result(done.Request, done.Evaluation ?? evaluation, created: false)
                    : throw AppException.Conflict(AdvErrorCodes.EnrolmentConflict, ConflictMessage);
            throw AppException.Conflict(AdvErrorCodes.AlreadyEnrolled, "You are already enrolled in this course.");
        }
        if (existing is not null)
            throw AppException.Conflict(AdvErrorCodes.EnrolmentConflict, ConflictMessage);
        if (pending is not null)
            throw AppException.Conflict(AdvErrorCodes.RequestPending, "You have a pending request for this course.");
        if (!evaluation.HardSatisfied)
        {
            var disclosure = await _visibility.ProjectAsync(userId, evaluation.UnmetHard, ct);
            var message = disclosure.Visible.Count == 0 ? "" :
                "Required prerequisite not met:" + string.Join(", ", disclosure.Visible.Select(rule => rule.Course.FullName)) + ".";
            if (disclosure.HasHidden)
                message = string.IsNullOrEmpty(message) ? PrerequisiteVisibility.HiddenMessage : message + " " + PrerequisiteVisibility.HiddenMessage;
            throw AppException.Validation(AdvErrorCodes.PrerequisiteNotMet, message);
        }
        if (snapshot.IsFull)
            throw AppException.Conflict(AdvErrorCodes.CourseFull, "The course is full.");

        var request = await InsertPendingAsync(courseId, userId, ct);
        if (request.RequiresAdvisorApproval)
            return Result(request, evaluation);

        return Result(await AutoApproveAsync(request, ct), evaluation);
    }

    /// <summary>
    /// K4 reddettiğinde HTTP katmanının çağırdığı dar kurtarma (sözleşme §5.5). Yeni satır eklemez, CRS'ye yazmaz; yalnızca
    /// oturum sahibinin danışman onayı gerektirmeyen Pending talebini, etkin Student kaydı kilit altında doğrulanırsa
    /// AutoApproved yapar. Site yöneticisi (ADV yönetim yetkisi) bu yolu kullanamaz: K4 onu bilinçli olarak dışarıda tutar.
    /// </summary>
    public async Task<EnrolmentRequestResult?> CompleteOwnHalfFinishedAsync(int courseId, CancellationToken ct = default)
    {
        var userId = RequireUser();
        if (courseId <= 0)
            return null;
        var pending = await FindPendingAsync(courseId, userId, ct);
        if (pending is not { RequiresAdvisorApproval: false })
            return null;   // kurtarılacak talep yok: ek yetki sorgusu yapılmaz
        if (await policy.HasCapabilityAsync(userId, CapabilityRules.AdvRequestDecide, ContextRef.Site, ct))
            return null;   // site yöneticisi
        var done = await CompleteHalfFinishedAsync(pending, ct);
        if (done is null)
            return null;
        var evaluation = done.Evaluation ?? await prerequisites.EvaluateAsync(userId, courseId, ct);
        return new EnrolmentRequestResult(ToInfo(done.Request), evaluation.UnmetSoft, Created: false);
    }

    public async Task<IReadOnlyList<EnrolmentRequestInfo>> ListMineAsync(CancellationToken ct = default)
    {
        var userId = RequireUser();
        return await adv.EnrolmentRequests.AsNoTracking().Where(r => r.StudentUserId == userId)
            .OrderBy(r => r.Id).Select(r => ToInfo(r)).ToListAsync(ct);
    }

    public async Task<EnrolmentRequestInfo> GetAsync(int requestId, CancellationToken ct = default)
    {
        var userId = RequireUser();
        var request = await adv.EnrolmentRequests.AsNoTracking().SingleOrDefaultAsync(r => r.Id == requestId, ct);
        // Görme yetkisi olmayana da 404: talebin varlığı sızdırılmaz.
        if (request is null || !await CanSeeAsync(userId, request.StudentUserId, ct))
            throw AppException.NotFound("Enrolment request not found.");
        return ToInfo(request);
    }

    /// <summary>
    /// Yeni talep (§6, 1. tx): K1 → U-8 ders yaşam döngüsü kilidi; ders, bekleyen talep ve CRS kaydı kilit altında yeniden
    /// okunur. Ön kontrollerden sonra eşzamanlı bir otomatik onay K1 altında kaydı commit edip talebini kapatmış olabilir;
    /// kayıt yeniden okunmazsa ikinci bir talep satırı yazılırdı. Okuma CRS transaction'ı dışındadır (READ COMMITTED).
    /// Commit edilmiş bir silmeden sonra silinen derse Pending satırı bırakılmaz; silmeden önce commit edilen satırı ise
    /// ADV temizliği görür (temizlik K1'i beklemez, doluysa sonraki turda yeniden dener).
    /// </summary>
    private async Task<EnrolmentRequest> InsertPendingAsync(int courseId, int userId, CancellationToken ct)
    {
        await using var transaction = await adv.Database.BeginTransactionAsync(ct);
        await AdvCourseLifecycleLock.AcquireForWriteAsync(adv, crs, [courseId], ct);
        if (!await AdvCourseLifecycleLock.IsCourseAvailableAsync(crs, courseId, ct))
            throw AppException.NotFound("Course not found.");
        if (await FindPendingAsync(courseId, userId, ct) is not null)
            throw AppException.Conflict(AdvErrorCodes.RequestPending, "You have a pending request for this course.");
        var existing = await FindEnrolmentAsync(courseId, userId, ct);
        if (existing is not null && CrsCourseEnrolmentCommand.IsActiveStudent(existing, DateTimeOffset.UtcNow))
            throw AppException.Conflict(AdvErrorCodes.AlreadyEnrolled, "You are already enrolled in this course.");
        if (existing is not null)
            throw AppException.Conflict(AdvErrorCodes.EnrolmentConflict, ConflictMessage);

        var request = new EnrolmentRequest
        {
            CourseId = courseId, StudentUserId = userId, Status = EnrolmentRequestStatus.Pending,
            RequiresAdvisorApproval = await RequiresApprovalAsync(courseId, ct), CreatedAt = DateTimeOffset.UtcNow, Version = 1,
        };
        adv.EnrolmentRequests.Add(request);
        try
        {
            await adv.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            adv.Entry(request).State = EntityState.Detached;
            throw AppException.Conflict(AdvErrorCodes.RequestPending, "You have a pending request for this course.");
        }
        if (request.RequiresAdvisorApproval)
            await events.PublishAsync(new EnrolmentRequestCreated(courseId, request.Id, userId, userId),
                transaction.GetDbTransaction(), ct);
        await transaction.CommitAsync(ct);
        return request;
    }

    // ------------------------------------------------------------- otomatik onay (§6)

    private async Task<EnrolmentRequest> AutoApproveAsync(EnrolmentRequest request, CancellationToken ct)
    {
        StudentEnrolmentResult? outcome;
        try
        {
            outcome = await WithRequestLockAsync<StudentEnrolmentResult?>(request, async max =>
            {
                // Talep kilidi beklenirken aynı öğrencinin başka bir gönderimi bu talebi yarım kalan onay olarak tamamlamış
                // olabilir (§6: tutarsızlık yalnızca onaya dönüşür). Eski kopyayla yazılmaz; güncel durum kilit altında okunur.
                await adv.Entry(request).ReloadAsync(ct);
                if (adv.Entry(request).State == EntityState.Detached
                    || request.Status is not (EnrolmentRequestStatus.Pending or EnrolmentRequestStatus.AutoApproved))
                    throw AppException.Conflict(AdvErrorCodes.RequestNotPending, "The request is no longer pending.");
                if (request.Status == EnrolmentRequestStatus.AutoApproved)
                    return null;

                var result = await command.EnrolStudentAsync(
                    new StudentEnrolmentCommand(request.CourseId, request.StudentUserId, request.StudentUserId, max), ct);
                if (result.Outcome is StudentEnrolmentOutcome.Enrolled or StudentEnrolmentOutcome.AlreadyActiveStudent)
                    Complete(request);
                else
                    adv.EnrolmentRequests.Remove(request);
                await adv.SaveChangesAsync(CancellationToken.None); // talep kilidinin ADV transaction'ında
                return result;
            }, ct);
        }
        catch
        {
            await CleanupAfterFailureAsync(request);
            throw;
        }

        if (outcome is null)
            return request;
        return outcome.Outcome switch
        {
            StudentEnrolmentOutcome.Enrolled or StudentEnrolmentOutcome.AlreadyActiveStudent => request,
            StudentEnrolmentOutcome.CapacityReached => throw AppException.Conflict(AdvErrorCodes.CourseFull, "The course is full."),
            _ => throw AppException.Conflict(AdvErrorCodes.EnrolmentConflict, ConflictMessage),
        };
    }

    /// <summary>
    /// Komut ya da ADV commit'i başarısız olduysa: öğrenci etkin Student değilse Pending satırı silinir (yeniden denenebilir);
    /// etkinse satır kalır ve sonraki gönderim onu tamamlar (§6: tutarsızlık yalnızca onaya dönüşebilir).
    /// </summary>
    private async Task CleanupAfterFailureAsync(EnrolmentRequest request)
    {
        try
        {
            adv.ChangeTracker.Clear();
            var enrolment = await FindEnrolmentAsync(request.CourseId, request.StudentUserId, CancellationToken.None);
            if (enrolment is not null && CrsCourseEnrolmentCommand.IsActiveStudent(enrolment, DateTimeOffset.UtcNow))
                return;
            await adv.EnrolmentRequests.Where(r => r.Id == request.Id && r.Status == EnrolmentRequestStatus.Pending)
                .ExecuteDeleteAsync(CancellationToken.None);
        }
        catch (Exception)
        {
            // Temizlik en iyi çabadır; asıl hata yeniden fırlatılır. Kalan satır kendi Pending talebi olarak görünür.
        }
    }

    /// <summary>
    /// §6 sırası: talep satırı (FOR UPDATE, ADV) → kapı (K1 → U-8 yaşam döngüsü → sınır) → yazım (CRS ders kilidi komutta).
    /// Kapı açık ADV transaction'ına katılır; talep güncellemesi ve kilitler aynı transaction'da commit edilir. Satır silinmişse
    /// kilit alınmaz; yazım yeniden okumada bunu görür. CRS kaydı commit edildiyse iptal ADV'yi yarıda bırakmasın diye
    /// commit <see cref="CancellationToken.None"/> ile yapılır.
    /// </summary>
    private async Task<T> WithRequestLockAsync<T>(EnrolmentRequest request, Func<int?, Task<T>> write, CancellationToken ct)
    {
        await using var transaction = await adv.Database.BeginTransactionAsync(ct);
        await adv.Database.SqlQuery<int>($"""
            SELECT "Id" AS "Value" FROM adv_enrolment_requests WHERE "Id" = {request.Id} FOR UPDATE
            """).ToListAsync(ct);
        var result = await gate.RunAsync(request.CourseId, write, ct);
        await transaction.CommitAsync(CancellationToken.None);
        return result;
    }

    /// <summary>
    /// Yarım kalan otomatik onayı tamamlar. Sıra: talep satırı (FOR UPDATE) → K1 → U-8 yaşam döngüsü → CRS kayıt satırı
    /// (FOR SHARE, CRS transaction'ı). Kontenjandan sayılmayan CRS güncellemeleri (askıya alma, rol değişikliği, geçmiş bitiş)
    /// ve kayıt silme K1 almaz; satır kilidi bunları ADV commit'ine kadar bekletir, böylece "etkin Student" doğrulaması commit
    /// anında da geçerlidir. Sayılan CRS yazımları ve ders silme önce K1'i alır; satır kilidi yalnızca K1 tutulurken alındığı
    /// için kilitlenme döngüsü oluşmaz. Dönüş: tamamlanan (ya da eşzamanlı çağrının tamamladığı) talep; talep artık Pending
    /// değilse ya da kayıt etkin Student değilse null (hiçbir şey yazılmaz). Ders silinmiş/siliniyorsa 409 adv_course_deleted.
    /// Kurtarma yeni bir kayıt/onay kararı değildir (§6): kontenjan (öğrenci bir kez sayılır) ve zorunlu ön koşul kilit altında
    /// yeniden değerlendirilir, ihlal tamamlamayı engellemez ve talebin <c>Reason</c> alanına yazılır (<see cref="AdvRecoveryReason"/>).
    /// </summary>
    private async Task<Completion?> CompleteHalfFinishedAsync(EnrolmentRequest pending, CancellationToken ct)
    {
        await using var transaction = await adv.Database.BeginTransactionAsync(ct);
        await adv.Database.SqlQuery<int>($"""
            SELECT "Id" AS "Value" FROM adv_enrolment_requests WHERE "Id" = {pending.Id} FOR UPDATE
            """).ToListAsync(ct);
        IDbContextTransaction? crsTransaction = null;
        try
        {
            var done = await gate.RunAsync<Completion?>(pending.CourseId, async max =>
            {
                // U-8: kapı yaşam döngüsü kilidini aldı; bu yol CRS komutunu çağırmadığı için ders burada yeniden doğrulanır.
                // Var olan talep değişmez, ADV temizliği onu CourseDeleted yapar: ADV 2 kararıyla aynı 409 (sözleşme §6).
                if (!await AdvCourseLifecycleLock.IsCourseAvailableAsync(crs, pending.CourseId, ct))
                    throw AppException.Conflict(AdvErrorCodes.CourseDeleted, "The course has been or is being deleted; the request remains pending.");
                // Devam eden otomatik onayla aynı talep kilidi altında: önce o commit eder, burada güncel durum okunur.
                await adv.Entry(pending).ReloadAsync(ct);
                if (adv.Entry(pending).State == EntityState.Detached)
                    return null;
                if (pending.Status == EnrolmentRequestStatus.AutoApproved)
                    return new Completion(pending, null);
                if (pending.Status != EnrolmentRequestStatus.Pending || pending.RequiresAdvisorApproval)
                    return null;

                crsTransaction = await crs.Database.BeginTransactionAsync(ct);
                await crs.Database.SqlQuery<int>($"""
                    SELECT "Id" AS "Value" FROM crs_enrolments
                    WHERE "CourseId" = {pending.CourseId} AND "UserId" = {pending.StudentUserId} FOR SHARE
                    """).ToListAsync(ct);
                var now = DateTimeOffset.UtcNow;
                var enrolment = await FindEnrolmentAsync(pending.CourseId, pending.StudentUserId, ct);
                if (enrolment is null || !CrsCourseEnrolmentCommand.IsActiveStudent(enrolment, now))
                    return null;

                // Kilit altında yeniden değerlendirme: sınır kapıdan (K1 altında), sayım CRS'den. Etkin Student kontenjana
                // zaten sayıldığı için öğrenci dışarıda bırakılıp bir kez eklenir. İhlal engellemez; kaydedilir.
                var evaluation = await prerequisites.EvaluateAsync(pending.StudentUserId, pending.CourseId, ct);
                if (evaluation.Status == PrerequisiteEvaluationStatus.CourseNotFound)
                    throw AppException.Conflict(AdvErrorCodes.CourseDeleted, "The course has been or is being deleted; the request remains pending.");
                var others = await CrsCourseEnrolmentCommand.CountCapacityStudentsAsync(
                    crs, pending.CourseId, now, pending.StudentUserId, ct);
                var reason = AdvRecoveryReason.Format(others + 1, max, evaluation.UnmetHard.Count > 0);

                Complete(pending);
                pending.Reason = reason;
                await adv.SaveChangesAsync(CancellationToken.None);
                return new Completion(pending, evaluation);
            }, ct);
            await transaction.CommitAsync(CancellationToken.None);
            return done;
        }
        finally
        {
            // CRS satır kilidi ADV commit'inden sonra bırakılır; transaction yalnızca okuma yaptı, kapatılması geri almadır.
            if (crsTransaction is not null)
                await crsTransaction.DisposeAsync();
        }
    }

    /// <summary>Tamamlanan talep ve kilit altındaki değerlendirme (eşzamanlı çağrı tamamladıysa null).</summary>
    private sealed record Completion(EnrolmentRequest Request, PrerequisiteEvaluation? Evaluation);

    private static void Complete(EnrolmentRequest request)
    {
        request.Status = EnrolmentRequestStatus.AutoApproved;
        request.DecidedByUserId = null;
        request.DecidedAt = DateTimeOffset.UtcNow;
        request.Version++;
    }

    // ------------------------------------------------------------- yardımcılar

    private int RequireUser() =>
        user.IsAuthenticated && user.UserId is int id && id > 0
            ? id
            : throw new AppException("not_authenticated", "You need to log in.", 401);

    private async Task<(PrerequisiteEvaluation, CourseCapacityInfo)> LoadCourseAsync(int userId, int courseId, CancellationToken ct)
    {
        var course = courseId > 0 ? await courses.FindAsync(courseId, ct) : null;
        if (course is null || !course.Visible)
            throw AppException.NotFound("Course not found.");
        var evaluation = await prerequisites.EvaluateAsync(userId, courseId, ct);
        var snapshot = await capacity.GetAsync(courseId, ct);
        if (snapshot is null || evaluation.Status == PrerequisiteEvaluationStatus.CourseNotFound)
            throw AppException.NotFound("Course not found.");
        return (evaluation, snapshot);
    }

    private Task<Domain.Courses.CourseEnrolment?> FindEnrolmentAsync(int courseId, int userId, CancellationToken ct) =>
        crs.Enrolments.AsNoTracking().SingleOrDefaultAsync(e => e.CourseId == courseId && e.UserId == userId, ct);

    private Task<EnrolmentRequest?> FindPendingAsync(int courseId, int userId, CancellationToken ct) =>
        adv.EnrolmentRequests.SingleOrDefaultAsync(
            r => r.CourseId == courseId && r.StudentUserId == userId && r.Status == EnrolmentRequestStatus.Pending, ct);

    private async Task<bool> RequiresApprovalAsync(int courseId, CancellationToken ct) =>
        await adv.CourseCapacities.AsNoTracking().Where(c => c.CourseId == courseId)
            .Select(c => c.RequiresAdvisorApproval).SingleOrDefaultAsync(ct);

    /// <summary>Talep sahibi, öğrencinin etkin danışmanı (ADV ataması, K4) veya site yöneticisi.</summary>
    private async Task<bool> CanSeeAsync(int userId, int studentUserId, CancellationToken ct) =>
        userId == studentUserId
        || await advisors.FindActiveAdvisorIdAsync(studentUserId, ct) == userId
        // adv.request.decide site bağlamında yalnızca site yöneticisine açıktır (CapabilityRules: danışmanlık ders rolü değil).
        || await policy.HasCapabilityAsync(userId, CapabilityRules.AdvRequestDecide, ContextRef.Site, ct);

    private static EnrolmentRequestResult Result(EnrolmentRequest request, PrerequisiteEvaluation evaluation, bool created = true) =>
        new(ToInfo(request), evaluation.UnmetSoft, created);

    private static EnrolmentRequestInfo ToInfo(EnrolmentRequest r) => new(
        r.Id, r.CourseId, r.StudentUserId, r.Status, r.RequiresAdvisorApproval,
        r.DecidedByUserId, r.DecidedAt, AdvRecoveryReason.ForRead(r.Status, r.Reason), r.CreatedAt, r.Version);
}
