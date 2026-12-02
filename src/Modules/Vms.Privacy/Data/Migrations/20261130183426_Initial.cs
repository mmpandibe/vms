using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Privacy.Data.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "privacy");

            migrationBuilder.CreateTable(
                name: "BreachRecord",
                schema: "privacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordKey = table.Column<string>(type: "varchar(20)", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DetectedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    Severity = table.Column<string>(type: "varchar(60)", nullable: false),
                    State = table.Column<string>(type: "varchar(60)", nullable: false),
                    SummaryEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    AuthorityNotifiedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ClosedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BreachRecord", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DataRequest",
                schema: "privacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordKey = table.Column<string>(type: "varchar(20)", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestType = table.Column<string>(type: "varchar(60)", nullable: false),
                    State = table.Column<string>(type: "varchar(60)", nullable: false),
                    ReceivedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    DueAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    IdentityVerifiedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    DetailsEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    TrackingTokenHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    ApprovedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VerifiedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ClosedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DataRequest", x => x.Id);
                    table.CheckConstraint("CK_DataRequest_TwoPeople", "[VerifiedByUserId] IS NULL OR [ApprovedByUserId] IS NULL OR [VerifiedByUserId] <> [ApprovedByUserId]");
                });

            migrationBuilder.CreateTable(
                name: "LegalHold",
                schema: "privacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GroupCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    ReasonCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    HoldUntil = table.Column<DateOnly>(type: "date", nullable: false),
                    SetByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegalHold", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PolicyVersion",
                schema: "privacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "varchar(60)", nullable: false),
                    VersionNo = table.Column<string>(type: "varchar(60)", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    BodyDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PublishedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PolicyVersion", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RetentionRule",
                schema: "privacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GroupCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    RecordType = table.Column<string>(type: "varchar(60)", nullable: false),
                    TriggerCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    Months = table.Column<int>(type: "int", nullable: false),
                    LegalBasis = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ApprovedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    EffectiveFrom = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RetentionRule", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Subject",
                schema: "privacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectType = table.Column<string>(type: "varchar(60)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ErasedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Subject", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DataRequestStep",
                schema: "privacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StepCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    State = table.Column<string>(type: "varchar(60)", nullable: false),
                    DoneAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResultCode = table.Column<string>(type: "varchar(60)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DataRequestStep", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DataRequestStep_DataRequest_DataRequestId",
                        column: x => x.DataRequestId,
                        principalSchema: "privacy",
                        principalTable: "DataRequest",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Consent",
                schema: "privacy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PolicyVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Purpose = table.Column<string>(type: "varchar(60)", nullable: false),
                    IsGiven = table.Column<bool>(type: "bit", nullable: false),
                    GivenAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    WithdrawnAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    IpEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Consent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Consent_PolicyVersion_PolicyVersionId",
                        column: x => x.PolicyVersionId,
                        principalSchema: "privacy",
                        principalTable: "PolicyVersion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BreachRecord_RecordKey",
                schema: "privacy",
                table: "BreachRecord",
                column: "RecordKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BreachRecord_State",
                schema: "privacy",
                table: "BreachRecord",
                column: "State");

            migrationBuilder.CreateIndex(
                name: "IX_BreachRecord_SubjectId",
                schema: "privacy",
                table: "BreachRecord",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Consent_PolicyVersionId",
                schema: "privacy",
                table: "Consent",
                column: "PolicyVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_Consent_SubjectId",
                schema: "privacy",
                table: "Consent",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_DataRequest_RecordKey",
                schema: "privacy",
                table: "DataRequest",
                column: "RecordKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DataRequest_State",
                schema: "privacy",
                table: "DataRequest",
                column: "State");

            migrationBuilder.CreateIndex(
                name: "IX_DataRequest_SubjectId",
                schema: "privacy",
                table: "DataRequest",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_DataRequest_TrackingTokenHash",
                schema: "privacy",
                table: "DataRequest",
                column: "TrackingTokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DataRequestStep_DataRequestId",
                schema: "privacy",
                table: "DataRequestStep",
                column: "DataRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_DataRequestStep_State",
                schema: "privacy",
                table: "DataRequestStep",
                column: "State");

            migrationBuilder.CreateIndex(
                name: "IX_LegalHold_SubjectId",
                schema: "privacy",
                table: "LegalHold",
                column: "SubjectId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BreachRecord",
                schema: "privacy");

            migrationBuilder.DropTable(
                name: "Consent",
                schema: "privacy");

            migrationBuilder.DropTable(
                name: "DataRequestStep",
                schema: "privacy");

            migrationBuilder.DropTable(
                name: "LegalHold",
                schema: "privacy");

            migrationBuilder.DropTable(
                name: "RetentionRule",
                schema: "privacy");

            migrationBuilder.DropTable(
                name: "Subject",
                schema: "privacy");

            migrationBuilder.DropTable(
                name: "PolicyVersion",
                schema: "privacy");

            migrationBuilder.DropTable(
                name: "DataRequest",
                schema: "privacy");
        }
    }
}
