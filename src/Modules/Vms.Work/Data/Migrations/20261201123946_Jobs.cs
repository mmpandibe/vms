using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Work.Data.Migrations
{
    /// <inheritdoc />
    public partial class Jobs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "work");

            migrationBuilder.CreateTable(
                name: "Job",
                schema: "work",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordKey = table.Column<string>(type: "varchar(20)", nullable: false),
                    TitleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    ArticleCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    ComplexityLevel = table.Column<byte>(type: "tinyint", nullable: false),
                    Units = table.Column<decimal>(type: "decimal(18,4)", nullable: false),
                    UnitCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    State = table.Column<string>(type: "varchar(60)", nullable: false),
                    NeedCode = table.Column<string>(type: "varchar(60)", nullable: true),
                    PriorityCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AllocationRuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DueOn = table.Column<DateOnly>(type: "date", nullable: false),
                    DueAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Job", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AllocationLog",
                schema: "work",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleVersion = table.Column<int>(type: "int", nullable: false),
                    CandidatesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ChosenVendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecidedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AllocationLog", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AllocationLog_Job_JobId",
                        column: x => x.JobId,
                        principalSchema: "work",
                        principalTable: "Job",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "JobAssignment",
                schema: "work",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModeCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    AllocationRuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssignedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    EndedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    EndReasonCode = table.Column<string>(type: "varchar(60)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobAssignment", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JobAssignment_Job_JobId",
                        column: x => x.JobId,
                        principalSchema: "work",
                        principalTable: "Job",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "JobFile",
                schema: "work",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DirectionCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    RoundNo = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobFile", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JobFile_Job_JobId",
                        column: x => x.JobId,
                        principalSchema: "work",
                        principalTable: "Job",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "JobStateChange",
                schema: "work",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromState = table.Column<string>(type: "varchar(60)", nullable: false),
                    ToState = table.Column<string>(type: "varchar(60)", nullable: false),
                    ByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ReasonCode = table.Column<string>(type: "varchar(60)", nullable: true),
                    ReasonEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobStateChange", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JobStateChange_Job_JobId",
                        column: x => x.JobId,
                        principalSchema: "work",
                        principalTable: "Job",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CapacityReservation",
                schema: "work",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobAssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    WorkDate = table.Column<DateOnly>(type: "date", nullable: false),
                    UnitsReserved = table.Column<decimal>(type: "decimal(18,4)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapacityReservation", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CapacityReservation_JobAssignment_JobAssignmentId",
                        column: x => x.JobAssignmentId,
                        principalSchema: "work",
                        principalTable: "JobAssignment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AllocationLog_JobId",
                schema: "work",
                table: "AllocationLog",
                column: "JobId");

            migrationBuilder.CreateIndex(
                name: "IX_CapacityReservation_JobAssignmentId_WorkDate",
                schema: "work",
                table: "CapacityReservation",
                columns: new[] { "JobAssignmentId", "WorkDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CapacityReservation_VendorId_ServiceCode_WorkDate",
                schema: "work",
                table: "CapacityReservation",
                columns: new[] { "VendorId", "ServiceCode", "WorkDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Job_RecordKey",
                schema: "work",
                table: "Job",
                column: "RecordKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Job_State_DueAt",
                schema: "work",
                table: "Job",
                columns: new[] { "State", "DueAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Job_TitleId_ServiceCode_ArticleCode",
                schema: "work",
                table: "Job",
                columns: new[] { "TitleId", "ServiceCode", "ArticleCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Job_VendorId_State",
                schema: "work",
                table: "Job",
                columns: new[] { "VendorId", "State" });

            migrationBuilder.CreateIndex(
                name: "IX_JobAssignment_JobId",
                schema: "work",
                table: "JobAssignment",
                column: "JobId",
                unique: true,
                filter: "[EndedAt] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_JobAssignment_SubjectId",
                schema: "work",
                table: "JobAssignment",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_JobAssignment_VendorId_AssignedAt",
                schema: "work",
                table: "JobAssignment",
                columns: new[] { "VendorId", "AssignedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_JobFile_DocumentId",
                schema: "work",
                table: "JobFile",
                column: "DocumentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JobFile_JobId",
                schema: "work",
                table: "JobFile",
                column: "JobId");

            migrationBuilder.CreateIndex(
                name: "IX_JobStateChange_JobId",
                schema: "work",
                table: "JobStateChange",
                column: "JobId");

            migrationBuilder.CreateIndex(
                name: "IX_JobStateChange_SubjectId",
                schema: "work",
                table: "JobStateChange",
                column: "SubjectId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AllocationLog",
                schema: "work");

            migrationBuilder.DropTable(
                name: "CapacityReservation",
                schema: "work");

            migrationBuilder.DropTable(
                name: "JobFile",
                schema: "work");

            migrationBuilder.DropTable(
                name: "JobStateChange",
                schema: "work");

            migrationBuilder.DropTable(
                name: "JobAssignment",
                schema: "work");

            migrationBuilder.DropTable(
                name: "Job",
                schema: "work");
        }
    }
}
