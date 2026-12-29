using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class ContentLibrary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "BornFrom",
                table: "Vaccines",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsHidden",
                table: "Vaccines",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "NoteAr",
                table: "Vaccines",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NoteEn",
                table: "Vaccines",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsHidden",
                table: "Milestones",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "HowAr",
                table: "Activities",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HowEn",
                table: "Activities",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NeedsAr",
                table: "Activities",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NeedsEn",
                table: "Activities",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Skill",
                table: "Activities",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BornFrom",
                table: "Vaccines");

            migrationBuilder.DropColumn(
                name: "IsHidden",
                table: "Vaccines");

            migrationBuilder.DropColumn(
                name: "NoteAr",
                table: "Vaccines");

            migrationBuilder.DropColumn(
                name: "NoteEn",
                table: "Vaccines");

            migrationBuilder.DropColumn(
                name: "IsHidden",
                table: "Milestones");

            migrationBuilder.DropColumn(
                name: "HowAr",
                table: "Activities");

            migrationBuilder.DropColumn(
                name: "HowEn",
                table: "Activities");

            migrationBuilder.DropColumn(
                name: "NeedsAr",
                table: "Activities");

            migrationBuilder.DropColumn(
                name: "NeedsEn",
                table: "Activities");

            migrationBuilder.DropColumn(
                name: "Skill",
                table: "Activities");
        }
    }
}
