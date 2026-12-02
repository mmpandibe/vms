using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Catalog.Data.Migrations
{
    /// <inheritdoc />
    public partial class Lists : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CodeItem",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ListCode = table.Column<string>(type: "varchar(80)", nullable: false),
                    ItemCode = table.Column<string>(type: "varchar(80)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CodeItem", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Holiday",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HolidayDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Holiday", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CodeItem_ListCode_ItemCode",
                schema: "catalog",
                table: "CodeItem",
                columns: new[] { "ListCode", "ItemCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Holiday_HolidayDate",
                schema: "catalog",
                table: "Holiday",
                column: "HolidayDate",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CodeItem",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "Holiday",
                schema: "catalog");
        }
    }
}
