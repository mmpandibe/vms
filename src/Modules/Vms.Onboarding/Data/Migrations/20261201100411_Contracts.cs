using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Onboarding.Data.Migrations
{
    /// <inheritdoc />
    public partial class Contracts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Contract_VendorId_Kind_TemplateVersion",
                schema: "onboarding",
                table: "Contract");

            migrationBuilder.AddColumn<Guid>(
                name: "ApplicationId",
                schema: "onboarding",
                table: "Contract",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProposedByUserId",
                schema: "onboarding",
                table: "Contract",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SentAt",
                schema: "onboarding",
                table: "Contract",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SentByUserId",
                schema: "onboarding",
                table: "Contract",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WaitsFor",
                schema: "onboarding",
                table: "Application",
                type: "varchar(60)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CommercialTerm",
                schema: "onboarding",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContractId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UnitCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    RateEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: false),
                    CurrencyCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    BudgetHoursEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    PaymentTermEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: false),
                    ProposedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProposedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ApprovedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: true),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    IsReplaced = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommercialTerm", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CommercialTerm_Contract_ContractId",
                        column: x => x.ContractId,
                        principalSchema: "onboarding",
                        principalTable: "Contract",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Contract_ApplicationId",
                schema: "onboarding",
                table: "Contract",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_Contract_VendorId_Kind_TemplateVersion_ApplicationId",
                schema: "onboarding",
                table: "Contract",
                columns: new[] { "VendorId", "Kind", "TemplateVersion", "ApplicationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommercialTerm_ContractId",
                schema: "onboarding",
                table: "CommercialTerm",
                column: "ContractId",
                unique: true,
                filter: "[IsReplaced] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_CommercialTerm_SubjectId",
                schema: "onboarding",
                table: "CommercialTerm",
                column: "SubjectId");

            migrationBuilder.AddForeignKey(
                name: "FK_Contract_Application_ApplicationId",
                schema: "onboarding",
                table: "Contract",
                column: "ApplicationId",
                principalSchema: "onboarding",
                principalTable: "Application",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Earlier rows: only the direct route may go without contract and bank details.
            migrationBuilder.Sql("UPDATE [onboarding].[Application] SET [NeedsContract] = 1, [NeedsBank] = 1 WHERE [Route] <> 'direct'");
            migrationBuilder.Sql("UPDATE [onboarding].[Application] SET [WaitsFor] = CASE [State] WHEN 'Contracting' THEN 'BuHead' ELSE 'Vendor' END WHERE [State] IN ('Contracting', 'Onboarding')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Contract_Application_ApplicationId",
                schema: "onboarding",
                table: "Contract");

            migrationBuilder.DropTable(
                name: "CommercialTerm",
                schema: "onboarding");

            migrationBuilder.DropIndex(
                name: "IX_Contract_ApplicationId",
                schema: "onboarding",
                table: "Contract");

            migrationBuilder.DropIndex(
                name: "IX_Contract_VendorId_Kind_TemplateVersion_ApplicationId",
                schema: "onboarding",
                table: "Contract");

            migrationBuilder.DropColumn(
                name: "ApplicationId",
                schema: "onboarding",
                table: "Contract");

            migrationBuilder.DropColumn(
                name: "ProposedByUserId",
                schema: "onboarding",
                table: "Contract");

            migrationBuilder.DropColumn(
                name: "SentAt",
                schema: "onboarding",
                table: "Contract");

            migrationBuilder.DropColumn(
                name: "SentByUserId",
                schema: "onboarding",
                table: "Contract");

            migrationBuilder.DropColumn(
                name: "WaitsFor",
                schema: "onboarding",
                table: "Application");

            migrationBuilder.CreateIndex(
                name: "IX_Contract_VendorId_Kind_TemplateVersion",
                schema: "onboarding",
                table: "Contract",
                columns: new[] { "VendorId", "Kind", "TemplateVersion" },
                unique: true);
        }
    }
}
