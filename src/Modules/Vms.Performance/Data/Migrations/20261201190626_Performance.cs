using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Performance.Data.Migrations
{
    /// <inheritdoc />
    public partial class Performance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "performance");

            migrationBuilder.CreateTable(
                name: "RatingSet",
                schema: "performance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    ProcessCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    SuggestionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConfirmedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConfirmedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RemarkEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    RemovedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RemovedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RatingSet", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ScoreRule",
                schema: "performance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNo = table.Column<int>(type: "int", nullable: false),
                    PeriodDays = table.Column<int>(type: "int", nullable: false),
                    MinFiles = table.Column<int>(type: "int", nullable: false),
                    OwnFilesOnly = table.Column<bool>(type: "bit", nullable: false),
                    WeightTat = table.Column<decimal>(type: "decimal(5,2)", nullable: false),
                    WeightPositive = table.Column<decimal>(type: "decimal(5,2)", nullable: false),
                    WeightNegative = table.Column<decimal>(type: "decimal(5,2)", nullable: false),
                    WeightCustomerNegative = table.Column<decimal>(type: "decimal(5,2)", nullable: false),
                    EffectiveFrom = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScoreRule", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MicroRating",
                schema: "performance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RatingSetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParameterCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    Rating = table.Column<byte>(type: "tinyint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MicroRating", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MicroRating_RatingSet_RatingSetId",
                        column: x => x.RatingSetId,
                        principalSchema: "performance",
                        principalTable: "RatingSet",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "VendorScore",
                schema: "performance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    ComplexityLevel = table.Column<byte>(type: "tinyint", nullable: false),
                    PeriodFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    PeriodTo = table.Column<DateOnly>(type: "date", nullable: false),
                    Files = table.Column<int>(type: "int", nullable: false),
                    FilesSampled = table.Column<int>(type: "int", nullable: false),
                    AvailabilityPct = table.Column<decimal>(type: "decimal(7,2)", nullable: false),
                    TatPct = table.Column<decimal>(type: "decimal(7,2)", nullable: false),
                    PositivePct = table.Column<decimal>(type: "decimal(7,2)", nullable: false),
                    NegativePct = table.Column<decimal>(type: "decimal(7,2)", nullable: false),
                    CustomerNegativePct = table.Column<decimal>(type: "decimal(7,2)", nullable: false),
                    TotalScore = table.Column<decimal>(type: "decimal(7,2)", nullable: true),
                    ScoreRuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CalculatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VendorScore", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VendorScore_ScoreRule_ScoreRuleId",
                        column: x => x.ScoreRuleId,
                        principalSchema: "performance",
                        principalTable: "ScoreRule",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Contest",
                schema: "performance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordKey = table.Column<string>(type: "varchar(20)", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    KindCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    ComplexityLevel = table.Column<byte>(type: "tinyint", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VendorScoreId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RatingSetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    State = table.Column<string>(type: "varchar(60)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ReasonEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    DecidedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecidedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    AnswerEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Contest", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Contest_RatingSet_RatingSetId",
                        column: x => x.RatingSetId,
                        principalSchema: "performance",
                        principalTable: "RatingSet",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Contest_VendorScore_VendorScoreId",
                        column: x => x.VendorScoreId,
                        principalSchema: "performance",
                        principalTable: "VendorScore",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LeftOutFile",
                schema: "performance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LeftOutAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeftOutFile", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LeftOutFile_Contest_ContestId",
                        column: x => x.ContestId,
                        principalSchema: "performance",
                        principalTable: "Contest",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Contest_RatingSetId",
                schema: "performance",
                table: "Contest",
                column: "RatingSetId");

            migrationBuilder.CreateIndex(
                name: "IX_Contest_RecordKey",
                schema: "performance",
                table: "Contest",
                column: "RecordKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Contest_SubjectId",
                schema: "performance",
                table: "Contest",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Contest_VendorScoreId",
                schema: "performance",
                table: "Contest",
                column: "VendorScoreId");

            migrationBuilder.CreateIndex(
                name: "UX_Contest_Open",
                schema: "performance",
                table: "Contest",
                columns: new[] { "VendorId", "ServiceCode", "KindCode", "ComplexityLevel", "CustomerId", "RatingSetId" },
                unique: true,
                filter: "[State] = 'Open'");

            migrationBuilder.CreateIndex(
                name: "IX_LeftOutFile_ContestId",
                schema: "performance",
                table: "LeftOutFile",
                column: "ContestId");

            migrationBuilder.CreateIndex(
                name: "IX_LeftOutFile_VendorId_JobId",
                schema: "performance",
                table: "LeftOutFile",
                columns: new[] { "VendorId", "JobId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MicroRating_RatingSetId_ParameterCode",
                schema: "performance",
                table: "MicroRating",
                columns: new[] { "RatingSetId", "ParameterCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RatingSet_SubjectId",
                schema: "performance",
                table: "RatingSet",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_RatingSet_VendorId_ServiceCode",
                schema: "performance",
                table: "RatingSet",
                columns: new[] { "VendorId", "ServiceCode" });

            migrationBuilder.CreateIndex(
                name: "IX_ScoreRule_CustomerId_VersionNo",
                schema: "performance",
                table: "ScoreRule",
                columns: new[] { "CustomerId", "VersionNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VendorScore_ScoreRuleId",
                schema: "performance",
                table: "VendorScore",
                column: "ScoreRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_VendorScore_SubjectId",
                schema: "performance",
                table: "VendorScore",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_VendorScore_VendorId",
                schema: "performance",
                table: "VendorScore",
                column: "VendorId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LeftOutFile",
                schema: "performance");

            migrationBuilder.DropTable(
                name: "MicroRating",
                schema: "performance");

            migrationBuilder.DropTable(
                name: "Contest",
                schema: "performance");

            migrationBuilder.DropTable(
                name: "RatingSet",
                schema: "performance");

            migrationBuilder.DropTable(
                name: "VendorScore",
                schema: "performance");

            migrationBuilder.DropTable(
                name: "ScoreRule",
                schema: "performance");
        }
    }
}
