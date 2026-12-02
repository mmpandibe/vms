using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Notifications.Data.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "notifications");

            migrationBuilder.CreateTable(
                name: "Chaser",
                schema: "notifications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    RecordType = table.Column<string>(type: "varchar(60)", nullable: false),
                    RecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DueAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    LevelNo = table.Column<int>(type: "int", nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    SentAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chaser", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Chaser_DueAt",
                schema: "notifications",
                table: "Chaser",
                column: "DueAt",
                filter: "[SentAt] IS NULL AND [CancelledAt] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Chaser_RecordId",
                schema: "notifications",
                table: "Chaser",
                column: "RecordId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Chaser",
                schema: "notifications");
        }
    }
}
