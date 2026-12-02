using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Catalog.Data.Migrations
{
    /// <inheritdoc />
    public partial class Setup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "catalog");

            migrationBuilder.CreateTable(
                name: "Customer",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "varchar(60)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Customer", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Title",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActivityCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    Code = table.Column<string>(type: "varchar(60)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ComplexityLevel = table.Column<byte>(type: "tinyint", nullable: false),
                    PmUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountManagerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ThresholdUnitCode = table.Column<string>(type: "varchar(60)", nullable: true),
                    ThresholdValue = table.Column<decimal>(type: "decimal(18,4)", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Title", x => x.Id);
                    table.CheckConstraint("CK_Title_Complexity", "[ComplexityLevel] BETWEEN 1 AND 3");
                    table.ForeignKey(
                        name: "FK_Title_Customer_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "catalog",
                        principalTable: "Customer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UploadRule",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NamePattern = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AllowedTypes = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    MaxBytes = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UploadRule", x => x.Id);
                    table.CheckConstraint("CK_UploadRule_MaxBytes", "[MaxBytes] > 0");
                    table.ForeignKey(
                        name: "FK_UploadRule_Customer_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "catalog",
                        principalTable: "Customer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "VendorCustomerScope",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    AddedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AddedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VendorCustomerScope", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VendorCustomerScope_Customer_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "catalog",
                        principalTable: "Customer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AllocationRule",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TitleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    ModeCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    PoolCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    MethodCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    QcModeCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    QcEvery = table.Column<int>(type: "int", nullable: true),
                    VersionNo = table.Column<int>(type: "int", nullable: false),
                    EffectiveFrom = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    EffectiveTo = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    SetByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AllocationRule", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AllocationRule_Title_TitleId",
                        column: x => x.TitleId,
                        principalSchema: "catalog",
                        principalTable: "Title",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InvoiceSetup",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TitleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CycleCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    AlertDaysBefore = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceSetup", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InvoiceSetup_Title_TitleId",
                        column: x => x.TitleId,
                        principalSchema: "catalog",
                        principalTable: "Title",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RuleVendor",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AllocationRuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RuleVendor", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RuleVendor_AllocationRule_AllocationRuleId",
                        column: x => x.AllocationRuleId,
                        principalSchema: "catalog",
                        principalTable: "AllocationRule",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AllocationRule_TitleId_ServiceCode_VersionNo",
                schema: "catalog",
                table: "AllocationRule",
                columns: new[] { "TitleId", "ServiceCode", "VersionNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_AllocationRule_Current",
                schema: "catalog",
                table: "AllocationRule",
                columns: new[] { "TitleId", "ServiceCode" },
                unique: true,
                filter: "[EffectiveTo] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Customer_BusinessUnitId",
                schema: "catalog",
                table: "Customer",
                column: "BusinessUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_Customer_Code",
                schema: "catalog",
                table: "Customer",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceSetup_TitleId",
                schema: "catalog",
                table: "InvoiceSetup",
                column: "TitleId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RuleVendor_AllocationRuleId_VendorId",
                schema: "catalog",
                table: "RuleVendor",
                columns: new[] { "AllocationRuleId", "VendorId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RuleVendor_VendorId",
                schema: "catalog",
                table: "RuleVendor",
                column: "VendorId");

            migrationBuilder.CreateIndex(
                name: "IX_Title_CustomerId_Code",
                schema: "catalog",
                table: "Title",
                columns: new[] { "CustomerId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Title_PmUserId",
                schema: "catalog",
                table: "Title",
                column: "PmUserId");

            migrationBuilder.CreateIndex(
                name: "IX_UploadRule_CustomerId",
                schema: "catalog",
                table: "UploadRule",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_UploadRule_ServiceCode_CustomerId",
                schema: "catalog",
                table: "UploadRule",
                columns: new[] { "ServiceCode", "CustomerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VendorCustomerScope_CustomerId_ServiceCode_VendorId",
                schema: "catalog",
                table: "VendorCustomerScope",
                columns: new[] { "CustomerId", "ServiceCode", "VendorId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VendorCustomerScope_VendorId",
                schema: "catalog",
                table: "VendorCustomerScope",
                column: "VendorId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InvoiceSetup",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "RuleVendor",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "UploadRule",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "VendorCustomerScope",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "AllocationRule",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "Title",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "Customer",
                schema: "catalog");
        }
    }
}
