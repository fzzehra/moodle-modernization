using Microsoft.EntityFrameworkCore;
using Moodle.Domain.Advising;

namespace Moodle.Infrastructure.Advising;

/// <summary>
/// YZ destekli (Claude Code): ADV veri modeli (WBS-2 §3.3.1; docs/ADV-Ortak-Sozlesmeler-v3.md §4, K6).
/// Ders ve kullanıcı kimlikleri CRS ve AUTH'a aittir; yabancı anahtar kurulmaz. Enum'lar sözleşmedeki sayısal
/// değerleriyle saklanır ve CHECK ile sınırlanır.
/// </summary>
public sealed class AdvDbContext(DbContextOptions<AdvDbContext> options) : DbContext(options)
{
    public const int ReasonMaxLength = 1000;
    public const int NoteMaxLength = 1000;

    public DbSet<PrerequisiteRule> PrerequisiteRules => Set<PrerequisiteRule>();
    public DbSet<CourseCapacity> CourseCapacities => Set<CourseCapacity>();
    public DbSet<CompletedCourse> CompletedCourses => Set<CompletedCourse>();
    public DbSet<EnrolmentRequest> EnrolmentRequests => Set<EnrolmentRequest>();
    public DbSet<AdvisorAssignment> AdvisorAssignments => Set<AdvisorAssignment>();

    internal DbSet<AdvCourseDeletionReceipt> CourseDeletionReceipts => Set<AdvCourseDeletionReceipt>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<PrerequisiteRule>(e =>
        {
            e.ToTable("adv_prerequisite_rules", t =>
            {
                t.HasCheckConstraint("CK_adv_prerequisite_rules_not_self", "\"CourseId\" <> \"RequiredCourseId\"");
                t.HasCheckConstraint("CK_adv_prerequisite_rules_ids", "\"CourseId\" > 0 AND \"RequiredCourseId\" > 0");
                t.HasCheckConstraint("CK_adv_prerequisite_rules_kind", "\"Kind\" IN (1, 2)");
            });
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.CourseId, x.RequiredCourseId }).IsUnique();
            e.HasIndex(x => x.RequiredCourseId);
            e.Property(x => x.Note).HasMaxLength(NoteMaxLength);
            e.Property(x => x.Version).IsConcurrencyToken();
        });

        model.Entity<CourseCapacity>(e =>
        {
            e.ToTable("adv_course_capacities", t =>
            {
                t.HasCheckConstraint("CK_adv_course_capacities_course", "\"CourseId\" > 0");
                t.HasCheckConstraint("CK_adv_course_capacities_max",
                    "\"MaxActiveStudents\" IS NULL OR \"MaxActiveStudents\" >= 1");
            });
            e.HasKey(x => x.CourseId);
            e.Property(x => x.CourseId).ValueGeneratedNever();
            // K5: ders bazlı, varsayılan false.
            e.Property(x => x.RequiresAdvisorApproval).HasDefaultValue(false);
            e.Property(x => x.Version).IsConcurrencyToken();
        });

        model.Entity<CompletedCourse>(e =>
        {
            e.ToTable("adv_completed_courses", t =>
            {
                t.HasCheckConstraint("CK_adv_completed_courses_ids", "\"StudentUserId\" > 0 AND \"CourseId\" > 0");
                t.HasCheckConstraint("CK_adv_completed_courses_source", "\"Source\" IN (1, 2)");
            });
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.StudentUserId, x.CourseId }).IsUnique();
        });

        model.Entity<EnrolmentRequest>(e =>
        {
            e.ToTable("adv_enrolment_requests", t =>
            {
                t.HasCheckConstraint("CK_adv_enrolment_requests_ids", "\"CourseId\" > 0 AND \"StudentUserId\" > 0");
                t.HasCheckConstraint("CK_adv_enrolment_requests_status", "\"Status\" IN (1, 2, 3, 4, 5)");
                // Pending and CourseDeleted do not carry a decision.
                t.HasCheckConstraint("CK_adv_enrolment_requests_decided_at",
                    "(\"Status\" IN (1, 5)) = (\"DecidedAt\" IS NULL)");
                // Approved/Rejected karar vereni taşır; Pending ve AutoApproved taşımaz (ADV-BR-01).
                t.HasCheckConstraint("CK_adv_enrolment_requests_decided_by",
                    "(\"Status\" IN (2, 3)) = (\"DecidedByUserId\" IS NOT NULL)");
                t.HasCheckConstraint("CK_adv_enrolment_requests_course_deleted",
                    "(\"Status\" <> 5 OR (\"CourseDeletedAt\" IS NOT NULL AND \"Reason\" IS NULL)) AND " +
                    "(\"Status\" <> 1 OR \"CourseDeletedAt\" IS NULL)");
                // Ret gerekçesi zorunludur.
                t.HasCheckConstraint("CK_adv_enrolment_requests_reject_reason",
                    "\"Status\" <> 3 OR (\"Reason\" IS NOT NULL AND btrim(\"Reason\") <> '')");
            });
            e.HasKey(x => x.Id);
            // Öğrenci başına derste en fazla bir bekleyen talep.
            e.HasIndex(x => new { x.CourseId, x.StudentUserId }).IsUnique()
                .HasFilter("\"Status\" = 1")
                .HasDatabaseName("IX_adv_enrolment_requests_pending");
            e.HasIndex(x => new { x.StudentUserId, x.Id });
            e.HasIndex(x => new { x.CourseId, x.Id });
            e.Property(x => x.Reason).HasMaxLength(ReasonMaxLength);
            e.Property(x => x.Version).IsConcurrencyToken();
        });

        model.Entity<AdvCourseDeletionReceipt>(e =>
        {
            e.ToTable("adv_course_deletion_receipts");
            e.HasKey(x => x.EventId);
            e.Property(x => x.EventId).ValueGeneratedNever();
        });

        model.Entity<AdvisorAssignment>(e =>
        {
            e.ToTable("adv_advisor_assignments", t =>
            {
                t.HasCheckConstraint("CK_adv_advisor_assignments_ids", "\"AdvisorUserId\" > 0 AND \"StudentUserId\" > 0");
                t.HasCheckConstraint("CK_adv_advisor_assignments_not_self", "\"AdvisorUserId\" <> \"StudentUserId\"");
            });
            e.HasKey(x => x.Id);
            // Öğrenci başına tek etkin danışman; geçmiş atamalar silinmez.
            e.HasIndex(x => x.StudentUserId).IsUnique()
                .HasFilter("\"Active\"")
                .HasDatabaseName("IX_adv_advisor_assignments_active_student");
            e.HasIndex(x => new { x.AdvisorUserId, x.Active });
        });
    }
}
