using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Identity.Data.Migrations
{
    /// <inheritdoc />
    public partial class Roles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RoleRequest",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequestedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    State = table.Column<string>(type: "varchar(60)", nullable: false),
                    DecidedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecidedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoleRequest", x => x.Id);
                    table.CheckConstraint("CK_RoleRequest_TwoPeople", "[DecidedByUserId] IS NULL OR ([DecidedByUserId] <> [RequestedByUserId] AND [DecidedByUserId] <> [UserId])");
                    table.ForeignKey(
                        name: "FK_RoleRequest_BusinessUnit_BusinessUnitId",
                        column: x => x.BusinessUnitId,
                        principalSchema: "identity",
                        principalTable: "BusinessUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleRequest_Role_RoleCode",
                        column: x => x.RoleCode,
                        principalSchema: "identity",
                        principalTable: "Role",
                        principalColumn: "RoleCode",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleRequest_User_UserId",
                        column: x => x.UserId,
                        principalSchema: "identity",
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RoleRequest_BusinessUnitId",
                schema: "identity",
                table: "RoleRequest",
                column: "BusinessUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleRequest_RoleCode",
                schema: "identity",
                table: "RoleRequest",
                column: "RoleCode");

            migrationBuilder.CreateIndex(
                name: "IX_RoleRequest_State",
                schema: "identity",
                table: "RoleRequest",
                column: "State");

            migrationBuilder.CreateIndex(
                name: "IX_RoleRequest_UserId",
                schema: "identity",
                table: "RoleRequest",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RoleRequest",
                schema: "identity");
        }
    }
}
