using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Onboarding.Data.Migrations
{
    /// <inheritdoc />
    public partial class Assessments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TestFile",
                schema: "onboarding",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNo = table.Column<int>(type: "int", nullable: false),
                    AttemptCount = table.Column<int>(type: "int", nullable: false),
                    ActiveFrom = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RetiredAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TestFile", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Assessment",
                schema: "onboarding",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TestFileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    DueAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    SubmittedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    SubmissionDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResultCode = table.Column<string>(type: "varchar(60)", nullable: true),
                    DecidedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecidedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RemarksEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    CorrectionsDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Assessment", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Assessment_Application_ApplicationId",
                        column: x => x.ApplicationId,
                        principalSchema: "onboarding",
                        principalTable: "Application",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Assessment_TestFile_TestFileId",
                        column: x => x.TestFileId,
                        principalSchema: "onboarding",
                        principalTable: "TestFile",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AssessmentRating",
                schema: "onboarding",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssessmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParameterCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    Rating = table.Column<byte>(type: "tinyint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssessmentRating", x => x.Id);
                    table.CheckConstraint("CK_AssessmentRating_Rating", "[Rating] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_AssessmentRating_Assessment_AssessmentId",
                        column: x => x.AssessmentId,
                        principalSchema: "onboarding",
                        principalTable: "Assessment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Assessment_ApplicationId",
                schema: "onboarding",
                table: "Assessment",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_Assessment_SubjectId",
                schema: "onboarding",
                table: "Assessment",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Assessment_TestFileId",
                schema: "onboarding",
                table: "Assessment",
                column: "TestFileId");

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentRating_AssessmentId_ParameterCode",
                schema: "onboarding",
                table: "AssessmentRating",
                columns: new[] { "AssessmentId", "ParameterCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentRating_SubjectId",
                schema: "onboarding",
                table: "AssessmentRating",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_TestFile_BusinessUnitId_ServiceCode",
                schema: "onboarding",
                table: "TestFile",
                columns: new[] { "BusinessUnitId", "ServiceCode" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AssessmentRating",
                schema: "onboarding");

            migrationBuilder.DropTable(
                name: "Assessment",
                schema: "onboarding");

            migrationBuilder.DropTable(
                name: "TestFile",
                schema: "onboarding");
        }
    }
}
