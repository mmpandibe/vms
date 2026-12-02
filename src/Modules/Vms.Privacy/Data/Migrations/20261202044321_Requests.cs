using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Privacy.Data.Migrations
{
    /// <inheritdoc />
    public partial class Requests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ApprovedByUserId",
                schema: "privacy",
                table: "RetentionRule",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ChangedByUserId",
                schema: "privacy",
                table: "RetentionRule",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "AnswerEnc",
                schema: "privacy",
                table: "DataRequest",
                type: "varbinary(max)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "UserId",
                schema: "privacy",
                table: "DataRequest",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ApprovedByUserId",
                schema: "privacy",
                table: "RetentionRule");

            migrationBuilder.DropColumn(
                name: "ChangedByUserId",
                schema: "privacy",
                table: "RetentionRule");

            migrationBuilder.DropColumn(
                name: "AnswerEnc",
                schema: "privacy",
                table: "DataRequest");

            migrationBuilder.DropColumn(
                name: "UserId",
                schema: "privacy",
                table: "DataRequest");
        }
    }
}
