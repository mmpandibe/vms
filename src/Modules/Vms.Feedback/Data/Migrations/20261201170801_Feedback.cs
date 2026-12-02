using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Feedback.Data.Migrations
{
    /// <inheritdoc />
    public partial class Feedback : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "feedback");

            migrationBuilder.CreateTable(
                name: "Thread",
                schema: "feedback",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordKey = table.Column<string>(type: "varchar(20)", nullable: false),
                    JobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TypeCode = table.Column<string>(type: "varchar(60)", nullable: false),
                    State = table.Column<string>(type: "varchar(60)", nullable: false),
                    OpenedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OpenedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ClosedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ClosedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    DueAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Thread", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Message",
                schema: "feedback",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ThreadId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsVendor = table.Column<bool>(type: "bit", nullable: false),
                    SentAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    BodyEnc = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Message", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Message_Thread_ThreadId",
                        column: x => x.ThreadId,
                        principalSchema: "feedback",
                        principalTable: "Thread",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Message_SubjectId",
                schema: "feedback",
                table: "Message",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Message_ThreadId_SentAt",
                schema: "feedback",
                table: "Message",
                columns: new[] { "ThreadId", "SentAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Thread_RecordKey",
                schema: "feedback",
                table: "Thread",
                column: "RecordKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Thread_SubjectId",
                schema: "feedback",
                table: "Thread",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Thread_VendorId_State",
                schema: "feedback",
                table: "Thread",
                columns: new[] { "VendorId", "State" });

            migrationBuilder.CreateIndex(
                name: "UX_Thread_Open",
                schema: "feedback",
                table: "Thread",
                column: "JobId",
                unique: true,
                filter: "[State] <> 'Closed'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Message",
                schema: "feedback");

            migrationBuilder.DropTable(
                name: "Thread",
                schema: "feedback");
        }
    }
}
