using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Vendors.Data.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "vendors");

            migrationBuilder.CreateTable(
                name: "RegistrationDraft",
                schema: "vendors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StepCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    DraftEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrationDraft", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrationDraft_ExpiresAt",
                schema: "vendors",
                table: "RegistrationDraft",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrationDraft_SubjectId",
                schema: "vendors",
                table: "RegistrationDraft",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrationDraft_UserId",
                schema: "vendors",
                table: "RegistrationDraft",
                column: "UserId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RegistrationDraft",
                schema: "vendors");
        }
    }
}
