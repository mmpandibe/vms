using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Onboarding.Data.Migrations
{
    /// <inheritdoc />
    public partial class Review : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsShortForm",
                schema: "onboarding",
                table: "Application",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "NeedsBank",
                schema: "onboarding",
                table: "Application",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "NeedsContract",
                schema: "onboarding",
                table: "Application",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReopenAllowedAt",
                schema: "onboarding",
                table: "Application",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReopenAllowedByUserId",
                schema: "onboarding",
                table: "Application",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ServiceUnit",
                schema: "onboarding",
                columns: table => new
                {
                    ServiceCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceUnit", x => x.ServiceCode);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ServiceUnit",
                schema: "onboarding");

            migrationBuilder.DropColumn(
                name: "IsShortForm",
                schema: "onboarding",
                table: "Application");

            migrationBuilder.DropColumn(
                name: "NeedsBank",
                schema: "onboarding",
                table: "Application");

            migrationBuilder.DropColumn(
                name: "NeedsContract",
                schema: "onboarding",
                table: "Application");

            migrationBuilder.DropColumn(
                name: "ReopenAllowedAt",
                schema: "onboarding",
                table: "Application");

            migrationBuilder.DropColumn(
                name: "ReopenAllowedByUserId",
                schema: "onboarding",
                table: "Application");
        }
    }
}
