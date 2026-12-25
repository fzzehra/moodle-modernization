using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Moodle.Infrastructure.Notifications.Migrations
{
    /// <inheritdoc />
    public partial class InitialNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ntf_notifications",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RecipientUserId = table.Column<int>(type: "integer", nullable: false),
                    SenderUserId = table.Column<int>(type: "integer", nullable: true),
                    Type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Url = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CourseId = table.Column<int>(type: "integer", nullable: false),
                    SourceEventId = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReadAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ntf_notifications", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ntf_notifications_CourseId",
                table: "ntf_notifications",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_ntf_notifications_CreatedAt",
                table: "ntf_notifications",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ntf_notifications_RecipientUserId_Id",
                table: "ntf_notifications",
                columns: new[] { "RecipientUserId", "Id" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_ntf_notifications_SourceEventId_RecipientUserId_Type",
                table: "ntf_notifications",
                columns: new[] { "SourceEventId", "RecipientUserId", "Type" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ntf_notifications_unread",
                table: "ntf_notifications",
                column: "RecipientUserId",
                filter: "\"ReadAt\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ntf_notifications");
        }
    }
}
