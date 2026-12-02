using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Audit.Data.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "audit");

            migrationBuilder.CreateTable(
                name: "ChainCheck",
                schema: "audit",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromEntryNo = table.Column<long>(type: "bigint", nullable: false),
                    ToEntryNo = table.Column<long>(type: "bigint", nullable: false),
                    IsIntact = table.Column<bool>(type: "bit", nullable: false),
                    CheckedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChainCheck", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Entry",
                schema: "audit",
                columns: table => new
                {
                    EntryNo = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EntryAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActionCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    RecordType = table.Column<string>(type: "varchar(60)", nullable: false),
                    RecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FieldGroups = table.Column<string>(type: "varchar(60)", nullable: true),
                    PurposeCode = table.Column<string>(type: "varchar(60)", nullable: true),
                    ResultCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreviousHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    EntryHash = table.Column<byte[]>(type: "binary(32)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Entry", x => x.EntryNo);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Entry_EntryAt",
                schema: "audit",
                table: "Entry",
                column: "EntryAt");

            migrationBuilder.CreateIndex(
                name: "IX_Entry_RecordType_RecordId",
                schema: "audit",
                table: "Entry",
                columns: new[] { "RecordType", "RecordId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChainCheck",
                schema: "audit");

            migrationBuilder.DropTable(
                name: "Entry",
                schema: "audit");
        }
    }
}
