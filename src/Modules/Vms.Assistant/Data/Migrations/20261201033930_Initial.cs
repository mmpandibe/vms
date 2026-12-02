using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Assistant.Data.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "assistant");

            migrationBuilder.CreateTable(
                name: "AgentRun",
                schema: "assistant",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PurposeCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    ProviderCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    ModelVersion = table.Column<string>(type: "varchar(60)", nullable: false),
                    PromptVersion = table.Column<string>(type: "varchar(60)", nullable: false),
                    RecordType = table.Column<string>(type: "varchar(60)", nullable: false),
                    RecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FieldsSent = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Removed = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    StartedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    EndedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    State = table.Column<string>(type: "varchar(60)", nullable: false),
                    ProblemCode = table.Column<string>(type: "varchar(60)", nullable: true),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    Cost = table.Column<decimal>(type: "decimal(18,4)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AgentRun", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProviderGate",
                schema: "assistant",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PurposeCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    ProviderCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    ChecklistJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ApprovedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProviderGate", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Suggestion",
                schema: "assistant",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AgentRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContentEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    State = table.Column<string>(type: "varchar(60)", nullable: false),
                    ReviewerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecidedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ChangedFields = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Suggestion", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Suggestion_AgentRun_AgentRunId",
                        column: x => x.AgentRunId,
                        principalSchema: "assistant",
                        principalTable: "AgentRun",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AgentRun_SubjectId_StartedAt",
                schema: "assistant",
                table: "AgentRun",
                columns: new[] { "SubjectId", "StartedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ProviderGate_PurposeCode_ProviderCode",
                schema: "assistant",
                table: "ProviderGate",
                columns: new[] { "PurposeCode", "ProviderCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Suggestion_AgentRunId",
                schema: "assistant",
                table: "Suggestion",
                column: "AgentRunId");

            migrationBuilder.CreateIndex(
                name: "IX_Suggestion_ExpiresAt",
                schema: "assistant",
                table: "Suggestion",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_Suggestion_SubjectId",
                schema: "assistant",
                table: "Suggestion",
                column: "SubjectId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProviderGate",
                schema: "assistant");

            migrationBuilder.DropTable(
                name: "Suggestion",
                schema: "assistant");

            migrationBuilder.DropTable(
                name: "AgentRun",
                schema: "assistant");
        }
    }
}
