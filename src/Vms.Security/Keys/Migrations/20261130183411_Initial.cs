using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Security.Keys.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "keys");

            migrationBuilder.CreateTable(
                name: "DestroyLog",
                schema: "keys",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GroupCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    DataRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DestroyedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ApprovedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KeyBackupExpiresAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DestroyLog", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MasterKeyVersion",
                schema: "keys",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNo = table.Column<int>(type: "int", nullable: false),
                    StoreCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    StoreReference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RetiredAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MasterKeyVersion", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FileKey",
                schema: "keys",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GroupCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    WrappedKey = table.Column<byte[]>(type: "varbinary(1024)", nullable: false),
                    MasterKeyVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FileKey", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FileKey_MasterKeyVersion_MasterKeyVersionId",
                        column: x => x.MasterKeyVersionId,
                        principalSchema: "keys",
                        principalTable: "MasterKeyVersion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FingerprintKey",
                schema: "keys",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FieldType = table.Column<string>(type: "varchar(60)", nullable: false),
                    VersionNo = table.Column<int>(type: "int", nullable: false),
                    WrappedKey = table.Column<byte[]>(type: "varbinary(1024)", nullable: false),
                    MasterKeyVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FingerprintKey", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FingerprintKey_MasterKeyVersion_MasterKeyVersionId",
                        column: x => x.MasterKeyVersionId,
                        principalSchema: "keys",
                        principalTable: "MasterKeyVersion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubjectKey",
                schema: "keys",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GroupCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    WrappedKey = table.Column<byte[]>(type: "varbinary(1024)", nullable: false),
                    MasterKeyVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubjectKey", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SubjectKey_MasterKeyVersion_MasterKeyVersionId",
                        column: x => x.MasterKeyVersionId,
                        principalSchema: "keys",
                        principalTable: "MasterKeyVersion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FileKey_MasterKeyVersionId",
                schema: "keys",
                table: "FileKey",
                column: "MasterKeyVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_FingerprintKey_FieldType_VersionNo",
                schema: "keys",
                table: "FingerprintKey",
                columns: new[] { "FieldType", "VersionNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FingerprintKey_MasterKeyVersionId",
                schema: "keys",
                table: "FingerprintKey",
                column: "MasterKeyVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_MasterKeyVersion_VersionNo",
                schema: "keys",
                table: "MasterKeyVersion",
                column: "VersionNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubjectKey_MasterKeyVersionId",
                schema: "keys",
                table: "SubjectKey",
                column: "MasterKeyVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_SubjectKey_SubjectId_GroupCode",
                schema: "keys",
                table: "SubjectKey",
                columns: new[] { "SubjectId", "GroupCode" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DestroyLog",
                schema: "keys");

            migrationBuilder.DropTable(
                name: "FileKey",
                schema: "keys");

            migrationBuilder.DropTable(
                name: "FingerprintKey",
                schema: "keys");

            migrationBuilder.DropTable(
                name: "SubjectKey",
                schema: "keys");

            migrationBuilder.DropTable(
                name: "MasterKeyVersion",
                schema: "keys");
        }
    }
}
