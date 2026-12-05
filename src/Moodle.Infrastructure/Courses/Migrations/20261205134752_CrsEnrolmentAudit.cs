using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Moodle.Infrastructure.Courses.Migrations
{
    /// <inheritdoc />
    public partial class CrsEnrolmentAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EnrolledAt",
                table: "crs_enrolments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EnrolledBy",
                table: "crs_enrolments",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EnrolledAt",
                table: "crs_enrolments");

            migrationBuilder.DropColumn(
                name: "EnrolledBy",
                table: "crs_enrolments");
        }
    }
}
