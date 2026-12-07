using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Moodle.Infrastructure.Advising.Migrations
{
    /// <inheritdoc />
    public partial class AdvCourseDeletionCleanup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_adv_enrolment_requests_decided_at",
                table: "adv_enrolment_requests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_adv_enrolment_requests_status",
                table: "adv_enrolment_requests");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CourseDeletedAt",
                table: "adv_enrolment_requests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "adv_course_deletion_receipts",
                columns: table => new
                {
                    EventId = table.Column<long>(type: "bigint", nullable: false),
                    CourseId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_adv_course_deletion_receipts", x => x.EventId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_adv_enrolment_requests_CourseId_Id",
                table: "adv_enrolment_requests",
                columns: new[] { "CourseId", "Id" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_adv_enrolment_requests_course_deleted",
                table: "adv_enrolment_requests",
                sql: "(\"Status\" <> 5 OR (\"CourseDeletedAt\" IS NOT NULL AND \"Reason\" IS NULL)) AND (\"Status\" <> 1 OR \"CourseDeletedAt\" IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_adv_enrolment_requests_decided_at",
                table: "adv_enrolment_requests",
                sql: "(\"Status\" IN (1, 5)) = (\"DecidedAt\" IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_adv_enrolment_requests_status",
                table: "adv_enrolment_requests",
                sql: "\"Status\" IN (1, 2, 3, 4, 5)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM adv_course_deletion_receipts)
                        OR EXISTS (SELECT 1 FROM adv_enrolment_requests WHERE "CourseDeletedAt" IS NOT NULL)
                    THEN
                        RAISE EXCEPTION 'Cannot downgrade ADV while course deletion history exists.';
                    END IF;
                END;
                $$;
                """);

            migrationBuilder.DropTable(
                name: "adv_course_deletion_receipts");

            migrationBuilder.DropIndex(
                name: "IX_adv_enrolment_requests_CourseId_Id",
                table: "adv_enrolment_requests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_adv_enrolment_requests_course_deleted",
                table: "adv_enrolment_requests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_adv_enrolment_requests_decided_at",
                table: "adv_enrolment_requests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_adv_enrolment_requests_status",
                table: "adv_enrolment_requests");

            migrationBuilder.DropColumn(
                name: "CourseDeletedAt",
                table: "adv_enrolment_requests");

            migrationBuilder.AddCheckConstraint(
                name: "CK_adv_enrolment_requests_decided_at",
                table: "adv_enrolment_requests",
                sql: "(\"Status\" = 1) = (\"DecidedAt\" IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_adv_enrolment_requests_status",
                table: "adv_enrolment_requests",
                sql: "\"Status\" IN (1, 2, 3, 4)");
        }
    }
}
