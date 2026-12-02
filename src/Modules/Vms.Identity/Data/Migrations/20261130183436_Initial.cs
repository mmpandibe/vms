using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Identity.Data.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "identity");

            migrationBuilder.CreateTable(
                name: "BusinessUnit",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "varchar(60)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    HeadUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessUnit", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EmailCode",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmailFp = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    CodeHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    Purpose = table.Column<string>(type: "varchar(60)", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    UsedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmailCode", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Role",
                schema: "identity",
                columns: table => new
                {
                    RoleCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsMfaRequired = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Role", x => x.RoleCode);
                });

            migrationBuilder.CreateTable(
                name: "User",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserType = table.Column<string>(type: "varchar(60)", nullable: false),
                    State = table.Column<string>(type: "varchar(60)", nullable: false),
                    EmailEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: false),
                    EmailFp = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    PasswordHash = table.Column<string>(type: "varchar(500)", nullable: false),
                    SecurityStamp = table.Column<string>(type: "varchar(60)", nullable: false),
                    IsMfaRequired = table.Column<bool>(type: "bit", nullable: false),
                    FailedCount = table.Column<int>(type: "int", nullable: false),
                    LockedUntil = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    LastSignInAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_User", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PermissionRule",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleKind = table.Column<string>(type: "varchar(60)", nullable: false),
                    ItemCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    RoleCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    AccessCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    ScopeCode = table.Column<string>(type: "varchar(60)", nullable: true),
                    VersionNo = table.Column<int>(type: "int", nullable: false),
                    ApprovedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EffectiveFrom = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    EffectiveTo = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PermissionRule", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PermissionRule_Role_RoleCode",
                        column: x => x.RoleCode,
                        principalSchema: "identity",
                        principalTable: "Role",
                        principalColumn: "RoleCode",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MfaMethod",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "varchar(60)", nullable: false),
                    SecretEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    CredentialIdHash = table.Column<byte[]>(type: "binary(32)", nullable: true),
                    PublicKey = table.Column<byte[]>(type: "varbinary(1024)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    LastUsedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MfaMethod", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MfaMethod_User_UserId",
                        column: x => x.UserId,
                        principalSchema: "identity",
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RecoveryCode",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CodeHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    UsedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecoveryCode", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecoveryCode_User_UserId",
                        column: x => x.UserId,
                        principalSchema: "identity",
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Session",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TokenHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    LastSeenAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    EndsAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    EndReason = table.Column<string>(type: "varchar(60)", nullable: true),
                    IpEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Session", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Session_User_UserId",
                        column: x => x.UserId,
                        principalSchema: "identity",
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SignInAttempt",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EmailFp = table.Column<byte[]>(type: "binary(32)", nullable: true),
                    AttemptAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ResultCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    IpEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SignInAttempt", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SignInAttempt_User_UserId",
                        column: x => x.UserId,
                        principalSchema: "identity",
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StaffProfile",
                schema: "identity",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NameEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: false),
                    WorkPhoneEnc = table.Column<byte[]>(type: "varbinary(1000)", nullable: true),
                    PhotoDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DepartmentCode = table.Column<string>(type: "varchar(60)", nullable: true),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffProfile", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_StaffProfile_BusinessUnit_BusinessUnitId",
                        column: x => x.BusinessUnitId,
                        principalSchema: "identity",
                        principalTable: "BusinessUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StaffProfile_User_UserId",
                        column: x => x.UserId,
                        principalSchema: "identity",
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserRole",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    GrantedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApprovedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GrantedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    EndedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserRole", x => x.Id);
                    table.CheckConstraint("CK_UserRole_TwoPeople", "[ApprovedByUserId] <> [GrantedByUserId]");
                    table.ForeignKey(
                        name: "FK_UserRole_BusinessUnit_BusinessUnitId",
                        column: x => x.BusinessUnitId,
                        principalSchema: "identity",
                        principalTable: "BusinessUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserRole_Role_RoleCode",
                        column: x => x.RoleCode,
                        principalSchema: "identity",
                        principalTable: "Role",
                        principalColumn: "RoleCode",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserRole_User_UserId",
                        column: x => x.UserId,
                        principalSchema: "identity",
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EmailCode_EmailFp",
                schema: "identity",
                table: "EmailCode",
                column: "EmailFp");

            migrationBuilder.CreateIndex(
                name: "IX_MfaMethod_SubjectId",
                schema: "identity",
                table: "MfaMethod",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_MfaMethod_UserId",
                schema: "identity",
                table: "MfaMethod",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_PermissionRule_RoleCode",
                schema: "identity",
                table: "PermissionRule",
                column: "RoleCode");

            migrationBuilder.CreateIndex(
                name: "IX_PermissionRule_RuleKind_ItemCode_RoleCode_VersionNo",
                schema: "identity",
                table: "PermissionRule",
                columns: new[] { "RuleKind", "ItemCode", "RoleCode", "VersionNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecoveryCode_UserId",
                schema: "identity",
                table: "RecoveryCode",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Session_SubjectId",
                schema: "identity",
                table: "Session",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Session_TokenHash",
                schema: "identity",
                table: "Session",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Session_UserId",
                schema: "identity",
                table: "Session",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_SignInAttempt_EmailFp",
                schema: "identity",
                table: "SignInAttempt",
                column: "EmailFp");

            migrationBuilder.CreateIndex(
                name: "IX_SignInAttempt_SubjectId",
                schema: "identity",
                table: "SignInAttempt",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_SignInAttempt_UserId",
                schema: "identity",
                table: "SignInAttempt",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_StaffProfile_BusinessUnitId",
                schema: "identity",
                table: "StaffProfile",
                column: "BusinessUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_StaffProfile_SubjectId",
                schema: "identity",
                table: "StaffProfile",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_User_EmailFp",
                schema: "identity",
                table: "User",
                column: "EmailFp",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_User_State",
                schema: "identity",
                table: "User",
                column: "State");

            migrationBuilder.CreateIndex(
                name: "IX_User_SubjectId",
                schema: "identity",
                table: "User",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_UserRole_BusinessUnitId",
                schema: "identity",
                table: "UserRole",
                column: "BusinessUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_UserRole_RoleCode",
                schema: "identity",
                table: "UserRole",
                column: "RoleCode");

            migrationBuilder.CreateIndex(
                name: "IX_UserRole_UserId",
                schema: "identity",
                table: "UserRole",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EmailCode",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "MfaMethod",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "PermissionRule",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "RecoveryCode",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "Session",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "SignInAttempt",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "StaffProfile",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "UserRole",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "BusinessUnit",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "Role",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "User",
                schema: "identity");
        }
    }
}
