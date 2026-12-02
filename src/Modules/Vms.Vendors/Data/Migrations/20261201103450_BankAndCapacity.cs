using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Vendors.Data.Migrations
{
    /// <inheritdoc />
    public partial class BankAndCapacity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Availability",
                schema: "vendors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ToDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ReasonCode = table.Column<string>(type: "varchar(60)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Availability", x => x.Id);
                    table.CheckConstraint("CK_Availability_Dates", "[ToDate] >= [FromDate]");
                    table.ForeignKey(
                        name: "FK_Availability_Vendor_VendorId",
                        column: x => x.VendorId,
                        principalSchema: "vendors",
                        principalTable: "Vendor",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BankAccount",
                schema: "vendors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HolderNameEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: false),
                    BankNameEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    AccountNoEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    IfscEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    IbanEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    SwiftBicEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    RoutingNoEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    AbaNoEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    SortCodeEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    CurrencyCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    State = table.Column<string>(type: "varchar(60)", nullable: false),
                    RequestedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ApprovedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecidedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ReasonEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    EffectiveFrom = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    EffectiveTo = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankAccount", x => x.Id);
                    table.CheckConstraint("CK_BankAccount_TwoPeople", "[ApprovedByUserId] IS NULL OR [ApprovedByUserId] <> [RequestedByUserId]");
                    table.ForeignKey(
                        name: "FK_BankAccount_Vendor_VendorId",
                        column: x => x.VendorId,
                        principalSchema: "vendors",
                        principalTable: "Vendor",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Capacity",
                schema: "vendors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UnitCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    UnitsPerDay = table.Column<decimal>(type: "decimal(18,4)", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Capacity", x => x.Id);
                    table.CheckConstraint("CK_Capacity_UnitsPerDay", "[UnitsPerDay] > 0");
                    table.ForeignKey(
                        name: "FK_Capacity_VendorService_VendorServiceId",
                        column: x => x.VendorServiceId,
                        principalSchema: "vendors",
                        principalTable: "VendorService",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Availability_VendorId_ToDate",
                schema: "vendors",
                table: "Availability",
                columns: new[] { "VendorId", "ToDate" });

            migrationBuilder.CreateIndex(
                name: "IX_BankAccount_SubjectId",
                schema: "vendors",
                table: "BankAccount",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccount_VendorId_State",
                schema: "vendors",
                table: "BankAccount",
                columns: new[] { "VendorId", "State" },
                unique: true,
                filter: "[State] IN ('Waiting', 'Active')");

            migrationBuilder.CreateIndex(
                name: "IX_Capacity_VendorServiceId",
                schema: "vendors",
                table: "Capacity",
                column: "VendorServiceId",
                unique: true,
                filter: "[EffectiveTo] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Availability",
                schema: "vendors");

            migrationBuilder.DropTable(
                name: "BankAccount",
                schema: "vendors");

            migrationBuilder.DropTable(
                name: "Capacity",
                schema: "vendors");
        }
    }
}
