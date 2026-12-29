using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class SpecialistPosts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ClientId",
                table: "SpecialistPosts",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "HiddenAt",
                table: "SpecialistPosts",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HiddenReason",
                table: "SpecialistPosts",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VideoUrl",
                table: "SpecialistPosts",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SpecialistPosts_ClientId",
                table: "SpecialistPosts",
                column: "ClientId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SpecialistPosts_ClientId",
                table: "SpecialistPosts");

            migrationBuilder.DropColumn(
                name: "ClientId",
                table: "SpecialistPosts");

            migrationBuilder.DropColumn(
                name: "HiddenAt",
                table: "SpecialistPosts");

            migrationBuilder.DropColumn(
                name: "HiddenReason",
                table: "SpecialistPosts");

            migrationBuilder.DropColumn(
                name: "VideoUrl",
                table: "SpecialistPosts");
        }
    }
}
