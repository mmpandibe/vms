using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Billing.Data.Migrations
{
    /// <inheritdoc />
    public partial class Billing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "billing");

            migrationBuilder.CreateTable(
                name: "Invoice",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordKey = table.Column<string>(type: "varchar(20)", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PmUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    UnitCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    PeriodFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    PeriodTo = table.Column<DateOnly>(type: "date", nullable: false),
                    AlertDays = table.Column<int>(type: "int", nullable: false),
                    RateSource = table.Column<string>(type: "varchar(60)", nullable: true),
                    CurrencyCode = table.Column<string>(type: "varchar(60)", nullable: true),
                    PaymentTermCode = table.Column<string>(type: "varchar(60)", nullable: true),
                    RateEnc = table.Column<byte[]>(type: "varbinary(1024)", nullable: true),
                    State = table.Column<string>(type: "varchar(60)", nullable: false),
                    StateSince = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    DueAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ApprovedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    PayBy = table.Column<DateOnly>(type: "date", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Invoice", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "InvoiceLine",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AgreedUnits = table.Column<decimal>(type: "decimal(18,4)", nullable: false),
                    SentUnits = table.Column<decimal>(type: "decimal(18,4)", nullable: false),
                    Units = table.Column<decimal>(type: "decimal(18,4)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceLine", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InvoiceLine_Invoice_InvoiceId",
                        column: x => x.InvoiceId,
                        principalSchema: "billing",
                        principalTable: "Invoice",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InvoiceStateChange",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromState = table.Column<string>(type: "varchar(60)", nullable: false),
                    ToState = table.Column<string>(type: "varchar(60)", nullable: false),
                    ActionCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    ByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ReasonEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceStateChange", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InvoiceStateChange_Invoice_InvoiceId",
                        column: x => x.InvoiceId,
                        principalSchema: "billing",
                        principalTable: "Invoice",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Payment",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaidOn = table.Column<DateOnly>(type: "date", nullable: false),
                    MarkedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MarkedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ReferenceEnc = table.Column<byte[]>(type: "varbinary(1024)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Payment", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Payment_Invoice_InvoiceId",
                        column: x => x.InvoiceId,
                        principalSchema: "billing",
                        principalTable: "Invoice",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Invoice_RecordKey",
                schema: "billing",
                table: "Invoice",
                column: "RecordKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Invoice_SubjectId",
                schema: "billing",
                table: "Invoice",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Invoice_VendorId_State",
                schema: "billing",
                table: "Invoice",
                columns: new[] { "VendorId", "State" });

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLine_InvoiceId",
                schema: "billing",
                table: "InvoiceLine",
                column: "InvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLine_JobId",
                schema: "billing",
                table: "InvoiceLine",
                column: "JobId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceStateChange_InvoiceId_ChangedAt",
                schema: "billing",
                table: "InvoiceStateChange",
                columns: new[] { "InvoiceId", "ChangedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceStateChange_SubjectId",
                schema: "billing",
                table: "InvoiceStateChange",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Payment_InvoiceId",
                schema: "billing",
                table: "Payment",
                column: "InvoiceId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Payment_SubjectId",
                schema: "billing",
                table: "Payment",
                column: "SubjectId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InvoiceLine",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "InvoiceStateChange",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "Payment",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "Invoice",
                schema: "billing");
        }
    }
}
