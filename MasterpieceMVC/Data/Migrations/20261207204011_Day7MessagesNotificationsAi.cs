using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class Day7MessagesNotificationsAi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Conversations_ChildId",
                table: "Conversations");

            migrationBuilder.DropIndex(
                name: "IX_CareConnections_ChildId",
                table: "CareConnections");

            migrationBuilder.AddColumn<int>(
                name: "ChildId",
                table: "Notifications",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClientId",
                table: "Notifications",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DataJson",
                table: "Notifications",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Type",
                table: "Notifications",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClientId",
                table: "Messages",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IntroRequestId",
                table: "Messages",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClientId",
                table: "Conversations",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DataJson",
                table: "Conversations",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "Conversations",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "DataJson",
                table: "CareConnections",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "CareConnections",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "PreferencesJson",
                table: "AspNetUsers",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClientId",
                table: "AiChatMessages",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "AiChatMessages",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_ChildId",
                table: "Notifications",
                column: "ChildId");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_ClientId",
                table: "Notifications",
                column: "ClientId",
                unique: true,
                filter: "[ClientId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Messages_ClientId",
                table: "Messages",
                column: "ClientId",
                unique: true,
                filter: "[ClientId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Conversations_ChildId_SpecialistId",
                table: "Conversations",
                columns: new[] { "ChildId", "SpecialistId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Conversations_ClientId",
                table: "Conversations",
                column: "ClientId",
                unique: true,
                filter: "[ClientId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CareConnections_ChildId_SpecialistId",
                table: "CareConnections",
                columns: new[] { "ChildId", "SpecialistId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AiChatMessages_ClientId",
                table: "AiChatMessages",
                column: "ClientId",
                unique: true,
                filter: "[ClientId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Notifications_Children_ChildId",
                table: "Notifications",
                column: "ChildId",
                principalTable: "Children",
                principalColumn: "ChildId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Notifications_Children_ChildId",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_ChildId",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_ClientId",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_Messages_ClientId",
                table: "Messages");

            migrationBuilder.DropIndex(
                name: "IX_Conversations_ChildId_SpecialistId",
                table: "Conversations");

            migrationBuilder.DropIndex(
                name: "IX_Conversations_ClientId",
                table: "Conversations");

            migrationBuilder.DropIndex(
                name: "IX_CareConnections_ChildId_SpecialistId",
                table: "CareConnections");

            migrationBuilder.DropIndex(
                name: "IX_AiChatMessages_ClientId",
                table: "AiChatMessages");

            migrationBuilder.DropColumn(
                name: "ChildId",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "ClientId",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "DataJson",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "Type",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "ClientId",
                table: "Messages");

            migrationBuilder.DropColumn(
                name: "IntroRequestId",
                table: "Messages");

            migrationBuilder.DropColumn(
                name: "ClientId",
                table: "Conversations");

            migrationBuilder.DropColumn(
                name: "DataJson",
                table: "Conversations");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "Conversations");

            migrationBuilder.DropColumn(
                name: "DataJson",
                table: "CareConnections");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "CareConnections");

            migrationBuilder.DropColumn(
                name: "PreferencesJson",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "ClientId",
                table: "AiChatMessages");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "AiChatMessages");

            migrationBuilder.CreateIndex(
                name: "IX_Conversations_ChildId",
                table: "Conversations",
                column: "ChildId");

            migrationBuilder.CreateIndex(
                name: "IX_CareConnections_ChildId",
                table: "CareConnections",
                column: "ChildId");
        }
    }
}
