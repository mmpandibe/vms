using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Documents.Data.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "documents");

            migrationBuilder.CreateTable(
                name: "Document",
                schema: "documents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerRecordType = table.Column<string>(type: "varchar(60)", nullable: false),
                    OwnerRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "varchar(60)", nullable: false),
                    GroupCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    StorageName = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FileNameEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: false),
                    ContentType = table.Column<string>(type: "varchar(100)", nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    ContentMac = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    ScanState = table.Column<string>(type: "varchar(60)", nullable: false),
                    ScannedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    FileKeyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UploadedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Document", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Document_OwnerRecordType_OwnerRecordId",
                schema: "documents",
                table: "Document",
                columns: new[] { "OwnerRecordType", "OwnerRecordId" });

            migrationBuilder.CreateIndex(
                name: "IX_Document_StorageName",
                schema: "documents",
                table: "Document",
                column: "StorageName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Document_SubjectId",
                schema: "documents",
                table: "Document",
                column: "SubjectId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Document",
                schema: "documents");
        }
    }
}
