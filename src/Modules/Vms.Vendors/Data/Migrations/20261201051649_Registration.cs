using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Vendors.Data.Migrations
{
    /// <inheritdoc />
    public partial class Registration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "TaxEnc",
                schema: "vendors",
                table: "RegistrationDraft",
                type: "varbinary(1000)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Vendor",
                schema: "vendors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordKey = table.Column<string>(type: "varchar(20)", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VendorKind = table.Column<string>(type: "varchar(60)", nullable: false),
                    CountryCode = table.Column<string>(type: "char(2)", nullable: false),
                    Route = table.Column<string>(type: "varchar(60)", nullable: false),
                    State = table.Column<string>(type: "varchar(60)", nullable: false),
                    WorkTypeCode = table.Column<string>(type: "varchar(60)", nullable: true),
                    ExperienceYears = table.Column<decimal>(type: "decimal(18,4)", nullable: true),
                    IsAdultConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    RegisteredAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Vendor", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Contact",
                schema: "vendors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PositionCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    NameEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: false),
                    EmailEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: false),
                    EmailFp = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    MobileEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Contact", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Contact_Vendor_VendorId",
                        column: x => x.VendorId,
                        principalSchema: "vendors",
                        principalTable: "Vendor",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Profile",
                schema: "vendors",
                columns: table => new
                {
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FirstNameEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    MiddleNameEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    LastNameEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    CompanyNameEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    WebsiteEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    AlternateEmailEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    MobileEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    MobileFp = table.Column<byte[]>(type: "binary(32)", nullable: true),
                    AddressEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    StateEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    CityEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    PinCodeEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    BirthDateEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    GenderEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    GenderSelfEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    PhotoDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TeamsIdEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    EducationEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    SummaryEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    AdditionalInfoEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Profile", x => x.VendorId);
                    table.ForeignKey(
                        name: "FK_Profile_Vendor_VendorId",
                        column: x => x.VendorId,
                        principalSchema: "vendors",
                        principalTable: "Vendor",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QuestionnaireAnswer",
                schema: "vendors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuestionCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    AnswerCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    AnsweredAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuestionnaireAnswer", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QuestionnaireAnswer_Vendor_VendorId",
                        column: x => x.VendorId,
                        principalSchema: "vendors",
                        principalTable: "Vendor",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TaxIdentity",
                schema: "vendors",
                columns: table => new
                {
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PanEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    PanFp = table.Column<byte[]>(type: "binary(32)", nullable: true),
                    PanTypeCode = table.Column<string>(type: "varchar(60)", nullable: true),
                    PanDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AadhaarMaskedEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    GstinEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    VerifiedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VerifiedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaxIdentity", x => x.VendorId);
                    table.ForeignKey(
                        name: "FK_TaxIdentity_Vendor_VendorId",
                        column: x => x.VendorId,
                        principalSchema: "vendors",
                        principalTable: "Vendor",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "VendorService",
                schema: "vendors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    State = table.Column<string>(type: "varchar(60)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VendorService", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VendorService_Vendor_VendorId",
                        column: x => x.VendorId,
                        principalSchema: "vendors",
                        principalTable: "Vendor",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "VendorSkill",
                schema: "vendors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ListCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    ItemCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    OtherTextEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VendorSkill", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VendorSkill_Vendor_VendorId",
                        column: x => x.VendorId,
                        principalSchema: "vendors",
                        principalTable: "Vendor",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Contact_EmailFp",
                schema: "vendors",
                table: "Contact",
                column: "EmailFp");

            migrationBuilder.CreateIndex(
                name: "IX_Contact_SubjectId",
                schema: "vendors",
                table: "Contact",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Contact_VendorId_PositionCode",
                schema: "vendors",
                table: "Contact",
                columns: new[] { "VendorId", "PositionCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Profile_MobileFp",
                schema: "vendors",
                table: "Profile",
                column: "MobileFp");

            migrationBuilder.CreateIndex(
                name: "IX_Profile_SubjectId",
                schema: "vendors",
                table: "Profile",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_QuestionnaireAnswer_VendorId_QuestionCode",
                schema: "vendors",
                table: "QuestionnaireAnswer",
                columns: new[] { "VendorId", "QuestionCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TaxIdentity_PanFp",
                schema: "vendors",
                table: "TaxIdentity",
                column: "PanFp",
                unique: true,
                filter: "[PanFp] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TaxIdentity_SubjectId",
                schema: "vendors",
                table: "TaxIdentity",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Vendor_RecordKey",
                schema: "vendors",
                table: "Vendor",
                column: "RecordKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Vendor_SubjectId",
                schema: "vendors",
                table: "Vendor",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Vendor_UserId",
                schema: "vendors",
                table: "Vendor",
                column: "UserId",
                unique: true,
                filter: "[UserId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_VendorService_VendorId_ServiceCode",
                schema: "vendors",
                table: "VendorService",
                columns: new[] { "VendorId", "ServiceCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VendorSkill_SubjectId",
                schema: "vendors",
                table: "VendorSkill",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_VendorSkill_VendorId_ListCode_ItemCode",
                schema: "vendors",
                table: "VendorSkill",
                columns: new[] { "VendorId", "ListCode", "ItemCode" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Contact",
                schema: "vendors");

            migrationBuilder.DropTable(
                name: "Profile",
                schema: "vendors");

            migrationBuilder.DropTable(
                name: "QuestionnaireAnswer",
                schema: "vendors");

            migrationBuilder.DropTable(
                name: "TaxIdentity",
                schema: "vendors");

            migrationBuilder.DropTable(
                name: "VendorService",
                schema: "vendors");

            migrationBuilder.DropTable(
                name: "VendorSkill",
                schema: "vendors");

            migrationBuilder.DropTable(
                name: "Vendor",
                schema: "vendors");

            migrationBuilder.DropColumn(
                name: "TaxEnc",
                schema: "vendors",
                table: "RegistrationDraft");
        }
    }
}
