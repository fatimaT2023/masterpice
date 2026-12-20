using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class Day7bSupportAiContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AuthorRole",
                table: "TicketMessages",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ClientId",
                table: "SupportTickets",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Email",
                table: "SupportTickets",
                type: "nvarchar(254)",
                maxLength: 254,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "SupportTickets",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequesterRole",
                table: "SupportTickets",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PrimaryManagerId",
                table: "Children",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ResponsibilityHold",
                table: "Children",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<string>(
                name: "TriggerText",
                table: "AiSafetyRules",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(300)",
                oldMaxLength: 300);

            migrationBuilder.AddColumn<string>(
                name: "Action",
                table: "AiSafetyRules",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClientId",
                table: "AiSafetyRules",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "AiSafetyRules",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "DataJson",
                table: "AiSafetyRules",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Title",
                table: "AiSafetyRules",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "AiSafetyRules",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "AgeGroup",
                table: "AiKnowledgeEntries",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "AiKnowledgeEntries",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClientId",
                table: "AiKnowledgeEntries",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "AiKnowledgeEntries",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "DataJson",
                table: "AiKnowledgeEntries",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceLabel",
                table: "AiKnowledgeEntries",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "AiKnowledgeEntries",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.CreateIndex(
                name: "IX_SupportTickets_ClientId",
                table: "SupportTickets",
                column: "ClientId",
                unique: true,
                filter: "[ClientId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Children_PrimaryManagerId",
                table: "Children",
                column: "PrimaryManagerId");

            migrationBuilder.CreateIndex(
                name: "IX_AiSafetyRules_ClientId",
                table: "AiSafetyRules",
                column: "ClientId",
                unique: true,
                filter: "[ClientId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AiKnowledgeEntries_ClientId",
                table: "AiKnowledgeEntries",
                column: "ClientId",
                unique: true,
                filter: "[ClientId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Children_AspNetUsers_PrimaryManagerId",
                table: "Children",
                column: "PrimaryManagerId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Children_AspNetUsers_PrimaryManagerId",
                table: "Children");

            migrationBuilder.DropIndex(
                name: "IX_SupportTickets_ClientId",
                table: "SupportTickets");

            migrationBuilder.DropIndex(
                name: "IX_Children_PrimaryManagerId",
                table: "Children");

            migrationBuilder.DropIndex(
                name: "IX_AiSafetyRules_ClientId",
                table: "AiSafetyRules");

            migrationBuilder.DropIndex(
                name: "IX_AiKnowledgeEntries_ClientId",
                table: "AiKnowledgeEntries");

            migrationBuilder.DropColumn(
                name: "AuthorRole",
                table: "TicketMessages");

            migrationBuilder.DropColumn(
                name: "ClientId",
                table: "SupportTickets");

            migrationBuilder.DropColumn(
                name: "Email",
                table: "SupportTickets");

            migrationBuilder.DropColumn(
                name: "Name",
                table: "SupportTickets");

            migrationBuilder.DropColumn(
                name: "RequesterRole",
                table: "SupportTickets");

            migrationBuilder.DropColumn(
                name: "PrimaryManagerId",
                table: "Children");

            migrationBuilder.DropColumn(
                name: "ResponsibilityHold",
                table: "Children");

            migrationBuilder.DropColumn(
                name: "Action",
                table: "AiSafetyRules");

            migrationBuilder.DropColumn(
                name: "ClientId",
                table: "AiSafetyRules");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "AiSafetyRules");

            migrationBuilder.DropColumn(
                name: "DataJson",
                table: "AiSafetyRules");

            migrationBuilder.DropColumn(
                name: "Title",
                table: "AiSafetyRules");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "AiSafetyRules");

            migrationBuilder.DropColumn(
                name: "AgeGroup",
                table: "AiKnowledgeEntries");

            migrationBuilder.DropColumn(
                name: "Category",
                table: "AiKnowledgeEntries");

            migrationBuilder.DropColumn(
                name: "ClientId",
                table: "AiKnowledgeEntries");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "AiKnowledgeEntries");

            migrationBuilder.DropColumn(
                name: "DataJson",
                table: "AiKnowledgeEntries");

            migrationBuilder.DropColumn(
                name: "SourceLabel",
                table: "AiKnowledgeEntries");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "AiKnowledgeEntries");

            migrationBuilder.AlterColumn<string>(
                name: "TriggerText",
                table: "AiSafetyRules",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(2000)",
                oldMaxLength: 2000);
        }
    }
}
