using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Privacy.Data.Migrations
{
    /// <inheritdoc />
    public partial class Roles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BodyText",
                schema: "privacy",
                table: "PolicyVersion",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Summary",
                schema: "privacy",
                table: "PolicyVersion",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BodyText",
                schema: "privacy",
                table: "PolicyVersion");

            migrationBuilder.DropColumn(
                name: "Summary",
                schema: "privacy",
                table: "PolicyVersion");
        }
    }
}
