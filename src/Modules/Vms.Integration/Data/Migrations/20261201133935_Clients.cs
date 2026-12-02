using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Integration.Data.Migrations
{
    /// <inheritdoc />
    public partial class Clients : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "integration");

            migrationBuilder.CreateTable(
                name: "Client",
                schema: "integration",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    KeyId = table.Column<string>(type: "varchar(60)", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SecretEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: false),
                    OldSecretEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    OldSecretUntil = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    AllowedOperations = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    UnknownServiceCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    RatePerMinute = table.Column<int>(type: "int", nullable: false),
                    EventUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    State = table.Column<string>(type: "varchar(60)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Client", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CallLog",
                schema: "integration",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DirectionCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    OperationCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    ExternalId = table.Column<string>(type: "varchar(60)", nullable: true),
                    ResultCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    HttpStatus = table.Column<int>(type: "int", nullable: false),
                    DurationMs = table.Column<int>(type: "int", nullable: false),
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MaskedBodyEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    CalledAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CallLog", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CallLog_Client_ClientId",
                        column: x => x.ClientId,
                        principalSchema: "integration",
                        principalTable: "Client",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ClientCustomer",
                schema: "integration",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClientCustomer", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClientCustomer_Client_ClientId",
                        column: x => x.ClientId,
                        principalSchema: "integration",
                        principalTable: "Client",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "IdempotencyKey",
                schema: "integration",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KeyValue = table.Column<string>(type: "varchar(80)", nullable: false),
                    RequestHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    HttpStatus = table.Column<int>(type: "int", nullable: true),
                    ResponseEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IdempotencyKey", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IdempotencyKey_Client_ClientId",
                        column: x => x.ClientId,
                        principalSchema: "integration",
                        principalTable: "Client",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PartnerVendor",
                schema: "integration",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PartnerCode = table.Column<string>(type: "varchar(60)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartnerVendor", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PartnerVendor_Client_ClientId",
                        column: x => x.ClientId,
                        principalSchema: "integration",
                        principalTable: "Client",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UsedSignature",
                schema: "integration",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SignatureHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UsedSignature", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UsedSignature_Client_ClientId",
                        column: x => x.ClientId,
                        principalSchema: "integration",
                        principalTable: "Client",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CallLog_CalledAt",
                schema: "integration",
                table: "CallLog",
                column: "CalledAt");

            migrationBuilder.CreateIndex(
                name: "IX_CallLog_ClientId",
                schema: "integration",
                table: "CallLog",
                column: "ClientId");

            migrationBuilder.CreateIndex(
                name: "IX_CallLog_SubjectId",
                schema: "integration",
                table: "CallLog",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Client_KeyId",
                schema: "integration",
                table: "Client",
                column: "KeyId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Client_SubjectId",
                schema: "integration",
                table: "Client",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_ClientCustomer_ClientId_CustomerId",
                schema: "integration",
                table: "ClientCustomer",
                columns: new[] { "ClientId", "CustomerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IdempotencyKey_ClientId_KeyValue",
                schema: "integration",
                table: "IdempotencyKey",
                columns: new[] { "ClientId", "KeyValue" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IdempotencyKey_ExpiresAt",
                schema: "integration",
                table: "IdempotencyKey",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_IdempotencyKey_SubjectId",
                schema: "integration",
                table: "IdempotencyKey",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_PartnerVendor_ClientId_PartnerCode",
                schema: "integration",
                table: "PartnerVendor",
                columns: new[] { "ClientId", "PartnerCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PartnerVendor_ClientId_VendorId",
                schema: "integration",
                table: "PartnerVendor",
                columns: new[] { "ClientId", "VendorId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UsedSignature_ClientId_SignatureHash",
                schema: "integration",
                table: "UsedSignature",
                columns: new[] { "ClientId", "SignatureHash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UsedSignature_ExpiresAt",
                schema: "integration",
                table: "UsedSignature",
                column: "ExpiresAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CallLog",
                schema: "integration");

            migrationBuilder.DropTable(
                name: "ClientCustomer",
                schema: "integration");

            migrationBuilder.DropTable(
                name: "IdempotencyKey",
                schema: "integration");

            migrationBuilder.DropTable(
                name: "PartnerVendor",
                schema: "integration");

            migrationBuilder.DropTable(
                name: "UsedSignature",
                schema: "integration");

            migrationBuilder.DropTable(
                name: "Client",
                schema: "integration");
        }
    }
}
