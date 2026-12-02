using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Onboarding.Data.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "onboarding");

            migrationBuilder.CreateTable(
                name: "Application",
                schema: "onboarding",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordKey = table.Column<string>(type: "varchar(20)", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Route = table.Column<string>(type: "varchar(60)", nullable: false),
                    State = table.Column<string>(type: "varchar(60)", nullable: false),
                    StateSince = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    PriorityCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    AssigneeUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DueAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Application", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Contract",
                schema: "onboarding",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "varchar(60)", nullable: false),
                    TemplateVersion = table.Column<string>(type: "varchar(60)", nullable: false),
                    DocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    State = table.Column<string>(type: "varchar(60)", nullable: false),
                    SignedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    SignerIpEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    SignatureDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: true),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Contract", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StateChange",
                schema: "onboarding",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromState = table.Column<string>(type: "varchar(60)", nullable: false),
                    ToState = table.Column<string>(type: "varchar(60)", nullable: false),
                    ByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ReasonCode = table.Column<string>(type: "varchar(60)", nullable: true),
                    ReasonEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    AuthorizationDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StateChange", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StateChange_Application_ApplicationId",
                        column: x => x.ApplicationId,
                        principalSchema: "onboarding",
                        principalTable: "Application",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Application_RecordKey",
                schema: "onboarding",
                table: "Application",
                column: "RecordKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Application_State",
                schema: "onboarding",
                table: "Application",
                column: "State");

            migrationBuilder.CreateIndex(
                name: "IX_Application_SubjectId",
                schema: "onboarding",
                table: "Application",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Application_UserId",
                schema: "onboarding",
                table: "Application",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Application_VendorId_ServiceCode",
                schema: "onboarding",
                table: "Application",
                columns: new[] { "VendorId", "ServiceCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Contract_SubjectId",
                schema: "onboarding",
                table: "Contract",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Contract_VendorId_Kind_TemplateVersion",
                schema: "onboarding",
                table: "Contract",
                columns: new[] { "VendorId", "Kind", "TemplateVersion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StateChange_ApplicationId",
                schema: "onboarding",
                table: "StateChange",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_StateChange_SubjectId",
                schema: "onboarding",
                table: "StateChange",
                column: "SubjectId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Contract",
                schema: "onboarding");

            migrationBuilder.DropTable(
                name: "StateChange",
                schema: "onboarding");

            migrationBuilder.DropTable(
                name: "Application",
                schema: "onboarding");
        }
    }
}
