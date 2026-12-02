using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Vendors.Data.Migrations
{
    /// <inheritdoc />
    public partial class Invitations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Invitation",
                schema: "vendors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Route = table.Column<string>(type: "varchar(60)", nullable: false),
                    VendorKind = table.Column<string>(type: "varchar(60)", nullable: false),
                    NameEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: false),
                    EmailEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: false),
                    EmailFp = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    InviterUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TokenHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    ServiceCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsShortForm = table.Column<bool>(type: "bit", nullable: false),
                    NeedsContract = table.Column<bool>(type: "bit", nullable: false),
                    NeedsBank = table.Column<bool>(type: "bit", nullable: false),
                    State = table.Column<string>(type: "varchar(60)", nullable: false),
                    SentAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RespondedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Invitation", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StaffNote",
                schema: "vendors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NoteEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    AuthorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffNote", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StaffNote_Vendor_VendorId",
                        column: x => x.VendorId,
                        principalSchema: "vendors",
                        principalTable: "Vendor",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Invitation_BusinessUnitId",
                schema: "vendors",
                table: "Invitation",
                column: "BusinessUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_Invitation_EmailFp",
                schema: "vendors",
                table: "Invitation",
                column: "EmailFp");

            migrationBuilder.CreateIndex(
                name: "IX_Invitation_SubjectId",
                schema: "vendors",
                table: "Invitation",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_StaffNote_SubjectId",
                schema: "vendors",
                table: "StaffNote",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_StaffNote_VendorId",
                schema: "vendors",
                table: "StaffNote",
                column: "VendorId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Invitation",
                schema: "vendors");

            migrationBuilder.DropTable(
                name: "StaffNote",
                schema: "vendors");
        }
    }
}
