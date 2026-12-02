using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Identity.Data.Migrations
{
    /// <inheritdoc />
    public partial class SignIn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "SignUpDetailsEnc",
                schema: "identity",
                table: "User",
                type: "varbinary(1000)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StageCode",
                schema: "identity",
                table: "Session",
                type: "varchar(60)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "StrongAt",
                schema: "identity",
                table: "Session",
                type: "datetime2(3)",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<long>(
                name: "LastStep",
                schema: "identity",
                table: "MfaMethod",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "UserId",
                schema: "identity",
                table: "EmailCode",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PendingSignUp",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmailEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: false),
                    EmailFp = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    PasswordHash = table.Column<string>(type: "varchar(500)", nullable: false),
                    DetailsEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: false),
                    IpEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    CodeHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PendingSignUp", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PendingSignUp_EmailFp",
                schema: "identity",
                table: "PendingSignUp",
                column: "EmailFp");

            migrationBuilder.CreateIndex(
                name: "IX_PendingSignUp_ExpiresAt",
                schema: "identity",
                table: "PendingSignUp",
                column: "ExpiresAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PendingSignUp",
                schema: "identity");

            migrationBuilder.DropColumn(
                name: "SignUpDetailsEnc",
                schema: "identity",
                table: "User");

            migrationBuilder.DropColumn(
                name: "StageCode",
                schema: "identity",
                table: "Session");

            migrationBuilder.DropColumn(
                name: "StrongAt",
                schema: "identity",
                table: "Session");

            migrationBuilder.DropColumn(
                name: "LastStep",
                schema: "identity",
                table: "MfaMethod");

            migrationBuilder.DropColumn(
                name: "UserId",
                schema: "identity",
                table: "EmailCode");
        }
    }
}
