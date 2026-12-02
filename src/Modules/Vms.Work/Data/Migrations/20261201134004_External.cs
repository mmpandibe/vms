using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vms.Work.Data.Migrations
{
    /// <inheritdoc />
    public partial class External : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Job_TitleId_ServiceCode_ArticleCode",
                schema: "work",
                table: "Job");

            migrationBuilder.AddColumn<Guid>(
                name: "ClientId",
                schema: "work",
                table: "Job",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalId",
                schema: "work",
                table: "Job",
                type: "varchar(60)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsPartnerAllocated",
                schema: "work",
                table: "Job",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_Job_ClientId_ExternalId",
                schema: "work",
                table: "Job",
                columns: new[] { "ClientId", "ExternalId" },
                unique: true,
                filter: "[ClientId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Job_TitleId_ServiceCode_ArticleCode",
                schema: "work",
                table: "Job",
                columns: new[] { "TitleId", "ServiceCode", "ArticleCode" },
                unique: true,
                filter: "[State] <> 'Withdrawn'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Job_ClientId_ExternalId",
                schema: "work",
                table: "Job");

            migrationBuilder.DropIndex(
                name: "IX_Job_TitleId_ServiceCode_ArticleCode",
                schema: "work",
                table: "Job");

            migrationBuilder.DropColumn(
                name: "ClientId",
                schema: "work",
                table: "Job");

            migrationBuilder.DropColumn(
                name: "ExternalId",
                schema: "work",
                table: "Job");

            migrationBuilder.DropColumn(
                name: "IsPartnerAllocated",
                schema: "work",
                table: "Job");

            migrationBuilder.CreateIndex(
                name: "IX_Job_TitleId_ServiceCode_ArticleCode",
                schema: "work",
                table: "Job",
                columns: new[] { "TitleId", "ServiceCode", "ArticleCode" },
                unique: true);
        }
    }
}
