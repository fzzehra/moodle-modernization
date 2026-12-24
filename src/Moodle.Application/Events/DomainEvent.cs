using System.Text.Json.Serialization;

namespace Moodle.Application.Events;

/// <summary>
/// YZ destekli (Claude Code). Modüller arası ortak olay (docs/NTF-Ortak-Olay-Sozlesmesi.md §3). Yalnız kimlik ve bayrak
/// taşır; puan, geri bildirim, gerekçe, ad veya e-posta yazılmaz. <c>ActorUserId</c> işlemi yapan kullanıcıdır.
/// Yeni tür eklenince <see cref="DomainEventTypes"/> listesine de eklenir.
/// </summary>
public abstract record DomainEvent(int ActorUserId)
{
    /// <summary>Kalıcı tür adı; değiştirilmez.</summary>
    [JsonIgnore] public abstract string Kind { get; }

    /// <summary>Var olan alan silinmez, anlamı değiştirilmez; gerekirse sürüm artar.</summary>
    [JsonIgnore] public virtual int Version => 1;
}

/// <summary>ASG: öğretmen "Öğrencilere bildir" seçeneğini işaretleyerek ödev oluşturdu.</summary>
public sealed record AssignmentCreated(int CourseId, int AssignmentId, int ActorUserId) : DomainEvent(ActorUserId)
{
    [JsonIgnore] public override string Kind => "asg.assignment.created";
}

/// <summary>ASG: teslim <c>submitted</c> durumunda kaydedildi. Taslakta yayınlanmaz.</summary>
public sealed record AssignmentSubmitted(int CourseId, int AssignmentId, int SubmissionId, int LearnerId, int ActorUserId)
    : DomainEvent(ActorUserId)
{
    [JsonIgnore] public override string Kind => "asg.assignment.submitted";
}

/// <summary>GRD: değerlendirmede öğrencinin gördüğü değişiklik. Sayısal değerler saklanır, değiştirilmez.</summary>
public enum GradeChange
{
    /// <summary>Bu denemede ilk kez puan verildi.</summary>
    FirstGrade = 1,
    /// <summary>Var olan puan değişti.</summary>
    GradeUpdated = 2,
    /// <summary>Puan aynı kaldı (ya da hiç verilmedi), geri bildirim yazıldı veya değişti.</summary>
    FeedbackOnly = 3,
}

/// <summary>GRD: öğrenciye görünen puan ya da geri bildirim kaydedildi.</summary>
public sealed record AssignmentGraded(int CourseId, int AssignmentId, int LearnerId, GradeChange Change, int ActorUserId)
    : DomainEvent(ActorUserId)
{
    [JsonIgnore] public override string Kind => "grd.assignment.graded";
}

/// <summary>ADV: danışman onayı isteyen kayıt talebi oluştu.</summary>
public sealed record EnrolmentRequestCreated(int CourseId, int RequestId, int StudentUserId, int ActorUserId)
    : DomainEvent(ActorUserId)
{
    [JsonIgnore] public override string Kind => "adv.enrolment_request.created";
}

/// <summary>ADV: danışman ya da yönetici talebe karar verdi. Gerekçe olayda taşınmaz.</summary>
public sealed record EnrolmentRequestDecided(int CourseId, int RequestId, int StudentUserId, bool Approved, int ActorUserId)
    : DomainEvent(ActorUserId)
{
    [JsonIgnore] public override string Kind => "adv.enrolment_request.decided";
}
