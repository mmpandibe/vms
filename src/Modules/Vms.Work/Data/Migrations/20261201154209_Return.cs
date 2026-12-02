using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Work.Data.Migrations
{
    /// <inheritdoc />
    public partial class Return : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsQcNeeded",
                schema: "work",
                table: "Job",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "RoundNo",
                schema: "work",
                table: "Job",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "ThresholdState",
                schema: "work",
                table: "Job",
                type: "varchar(60)",
                nullable: false,
                defaultValue: "None");

            migrationBuilder.AddColumn<decimal>(
                name: "UnitsFinal",
                schema: "work",
                table: "Job",
                type: "decimal(18,4)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Submission",
                schema: "work",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobAssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoundNo = table.Column<int>(type: "int", nullable: false),
                    SubmittedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UnitsActual = table.Column<decimal>(type: "decimal(18,4)", nullable: false),
                    IsLate = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Submission", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Submission_JobAssignment_JobAssignmentId",
                        column: x => x.JobAssignmentId,
                        principalSchema: "work",
                        principalTable: "JobAssignment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Submission_Job_JobId",
                        column: x => x.JobId,
                        principalSchema: "work",
                        principalTable: "Job",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QcCheck",
                schema: "work",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubmissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResultCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    ByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CheckedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RemarkEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QcCheck", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QcCheck_Submission_SubmissionId",
                        column: x => x.SubmissionId,
                        principalSchema: "work",
                        principalTable: "Submission",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ThresholdRequest",
                schema: "work",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubmissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UnitCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    LimitValue = table.Column<decimal>(type: "decimal(18,4)", nullable: false),
                    RequestedValue = table.Column<decimal>(type: "decimal(18,4)", nullable: false),
                    ReasonEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    DecisionCode = table.Column<string>(type: "varchar(60)", nullable: true),
                    DecidedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecidedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RemarkEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ThresholdRequest", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ThresholdRequest_Job_JobId",
                        column: x => x.JobId,
                        principalSchema: "work",
                        principalTable: "Job",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ThresholdRequest_Submission_SubmissionId",
                        column: x => x.SubmissionId,
                        principalSchema: "work",
                        principalTable: "Submission",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_QcCheck_SubjectId",
                schema: "work",
                table: "QcCheck",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_QcCheck_SubmissionId",
                schema: "work",
                table: "QcCheck",
                column: "SubmissionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Submission_JobAssignmentId",
                schema: "work",
                table: "Submission",
                column: "JobAssignmentId");

            migrationBuilder.CreateIndex(
                name: "IX_Submission_JobId_RoundNo",
                schema: "work",
                table: "Submission",
                columns: new[] { "JobId", "RoundNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ThresholdRequest_JobId",
                schema: "work",
                table: "ThresholdRequest",
                column: "JobId",
                unique: true,
                filter: "[DecisionCode] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ThresholdRequest_SubjectId",
                schema: "work",
                table: "ThresholdRequest",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_ThresholdRequest_SubmissionId",
                schema: "work",
                table: "ThresholdRequest",
                column: "SubmissionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "QcCheck",
                schema: "work");

            migrationBuilder.DropTable(
                name: "ThresholdRequest",
                schema: "work");

            migrationBuilder.DropTable(
                name: "Submission",
                schema: "work");

            migrationBuilder.DropColumn(
                name: "IsQcNeeded",
                schema: "work",
                table: "Job");

            migrationBuilder.DropColumn(
                name: "RoundNo",
                schema: "work",
                table: "Job");

            migrationBuilder.DropColumn(
                name: "ThresholdState",
                schema: "work",
                table: "Job");

            migrationBuilder.DropColumn(
                name: "UnitsFinal",
                schema: "work",
                table: "Job");
        }
    }
}
