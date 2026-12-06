using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Moodle.Infrastructure.Advising.Migrations
{
    /// <inheritdoc />
    public partial class InitialAdv : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "adv_advisor_assignments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AdvisorUserId = table.Column<int>(type: "integer", nullable: false),
                    StudentUserId = table.Column<int>(type: "integer", nullable: false),
                    AssignedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_adv_advisor_assignments", x => x.Id);
                    table.CheckConstraint("CK_adv_advisor_assignments_ids", "\"AdvisorUserId\" > 0 AND \"StudentUserId\" > 0");
                    table.CheckConstraint("CK_adv_advisor_assignments_not_self", "\"AdvisorUserId\" <> \"StudentUserId\"");
                });

            migrationBuilder.CreateTable(
                name: "adv_completed_courses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    StudentUserId = table.Column<int>(type: "integer", nullable: false),
                    CourseId = table.Column<int>(type: "integer", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Source = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_adv_completed_courses", x => x.Id);
                    table.CheckConstraint("CK_adv_completed_courses_ids", "\"StudentUserId\" > 0 AND \"CourseId\" > 0");
                    table.CheckConstraint("CK_adv_completed_courses_source", "\"Source\" IN (1, 2)");
                });

            migrationBuilder.CreateTable(
                name: "adv_course_capacities",
                columns: table => new
                {
                    CourseId = table.Column<int>(type: "integer", nullable: false),
                    MaxActiveStudents = table.Column<int>(type: "integer", nullable: true),
                    RequiresAdvisorApproval = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_adv_course_capacities", x => x.CourseId);
                    table.CheckConstraint("CK_adv_course_capacities_course", "\"CourseId\" > 0");
                    table.CheckConstraint("CK_adv_course_capacities_max", "\"MaxActiveStudents\" IS NULL OR \"MaxActiveStudents\" >= 1");
                });

            migrationBuilder.CreateTable(
                name: "adv_enrolment_requests",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CourseId = table.Column<int>(type: "integer", nullable: false),
                    StudentUserId = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    RequiresAdvisorApproval = table.Column<bool>(type: "boolean", nullable: false),
                    DecidedByUserId = table.Column<int>(type: "integer", nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_adv_enrolment_requests", x => x.Id);
                    table.CheckConstraint("CK_adv_enrolment_requests_decided_at", "(\"Status\" = 1) = (\"DecidedAt\" IS NULL)");
                    table.CheckConstraint("CK_adv_enrolment_requests_decided_by", "(\"Status\" IN (2, 3)) = (\"DecidedByUserId\" IS NOT NULL)");
                    table.CheckConstraint("CK_adv_enrolment_requests_ids", "\"CourseId\" > 0 AND \"StudentUserId\" > 0");
                    table.CheckConstraint("CK_adv_enrolment_requests_reject_reason", "\"Status\" <> 3 OR (\"Reason\" IS NOT NULL AND btrim(\"Reason\") <> '')");
                    table.CheckConstraint("CK_adv_enrolment_requests_status", "\"Status\" IN (1, 2, 3, 4)");
                });

            migrationBuilder.CreateTable(
                name: "adv_prerequisite_rules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CourseId = table.Column<int>(type: "integer", nullable: false),
                    RequiredCourseId = table.Column<int>(type: "integer", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_adv_prerequisite_rules", x => x.Id);
                    table.CheckConstraint("CK_adv_prerequisite_rules_ids", "\"CourseId\" > 0 AND \"RequiredCourseId\" > 0");
                    table.CheckConstraint("CK_adv_prerequisite_rules_kind", "\"Kind\" IN (1, 2)");
                    table.CheckConstraint("CK_adv_prerequisite_rules_not_self", "\"CourseId\" <> \"RequiredCourseId\"");
                });

            migrationBuilder.CreateIndex(
                name: "IX_adv_advisor_assignments_active_student",
                table: "adv_advisor_assignments",
                column: "StudentUserId",
                unique: true,
                filter: "\"Active\"");

            migrationBuilder.CreateIndex(
                name: "IX_adv_advisor_assignments_AdvisorUserId_Active",
                table: "adv_advisor_assignments",
                columns: new[] { "AdvisorUserId", "Active" });

            migrationBuilder.CreateIndex(
                name: "IX_adv_completed_courses_StudentUserId_CourseId",
                table: "adv_completed_courses",
                columns: new[] { "StudentUserId", "CourseId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_adv_enrolment_requests_pending",
                table: "adv_enrolment_requests",
                columns: new[] { "CourseId", "StudentUserId" },
                unique: true,
                filter: "\"Status\" = 1");

            migrationBuilder.CreateIndex(
                name: "IX_adv_enrolment_requests_StudentUserId_Id",
                table: "adv_enrolment_requests",
                columns: new[] { "StudentUserId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_adv_prerequisite_rules_CourseId_RequiredCourseId",
                table: "adv_prerequisite_rules",
                columns: new[] { "CourseId", "RequiredCourseId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_adv_prerequisite_rules_RequiredCourseId",
                table: "adv_prerequisite_rules",
                column: "RequiredCourseId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "adv_advisor_assignments");

            migrationBuilder.DropTable(
                name: "adv_completed_courses");

            migrationBuilder.DropTable(
                name: "adv_course_capacities");

            migrationBuilder.DropTable(
                name: "adv_enrolment_requests");

            migrationBuilder.DropTable(
                name: "adv_prerequisite_rules");
        }
    }
}
