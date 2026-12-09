using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class Day4SpecialistsAdmin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SpecialtyKey",
                table: "Specialties",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ClientId",
                table: "Specialists",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "Specialists",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "ProfileJson",
                table: "Specialists",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewJson",
                table: "Specialists",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "Specialists",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "DetailsJson",
                table: "AdminActions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TargetUserId",
                table: "AdminActions",
                type: "nvarchar(450)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AppSettings",
                columns: table => new
                {
                    SettingKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppSettings", x => x.SettingKey);
                });

            // Give existing rows their keys before the unique indexes are created.
            migrationBuilder.Sql(@"UPDATE Specialties SET SpecialtyKey = CASE NameEn WHEN 'Pediatrician' THEN 'pediatrician' WHEN 'Speech therapist' THEN 'speech' WHEN 'Child psychologist' THEN 'psychology' WHEN 'Occupational therapist' THEN 'occupational' WHEN 'Child development specialist' THEN 'development' ELSE CONCAT('specialty_', SpecialtyId) END");
            migrationBuilder.Sql(@"UPDATE Specialists SET ClientId = CONCAT('specialist_', SpecialistId)");
            migrationBuilder.CreateIndex(
                name: "IX_Specialties_SpecialtyKey",
                table: "Specialties",
                column: "SpecialtyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Specialists_ClientId",
                table: "Specialists",
                column: "ClientId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AdminActions_TargetUserId",
                table: "AdminActions",
                column: "TargetUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_AdminActions_AspNetUsers_TargetUserId",
                table: "AdminActions",
                column: "TargetUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AdminActions_AspNetUsers_TargetUserId",
                table: "AdminActions");

            migrationBuilder.DropTable(
                name: "AppSettings");

            migrationBuilder.DropIndex(
                name: "IX_Specialties_SpecialtyKey",
                table: "Specialties");

            migrationBuilder.DropIndex(
                name: "IX_Specialists_ClientId",
                table: "Specialists");

            migrationBuilder.DropIndex(
                name: "IX_AdminActions_TargetUserId",
                table: "AdminActions");

            migrationBuilder.DropColumn(
                name: "SpecialtyKey",
                table: "Specialties");

            migrationBuilder.DropColumn(
                name: "ClientId",
                table: "Specialists");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "Specialists");

            migrationBuilder.DropColumn(
                name: "ProfileJson",
                table: "Specialists");

            migrationBuilder.DropColumn(
                name: "ReviewJson",
                table: "Specialists");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "Specialists");

            migrationBuilder.DropColumn(
                name: "DetailsJson",
                table: "AdminActions");

            migrationBuilder.DropColumn(
                name: "TargetUserId",
                table: "AdminActions");
        }
    }
}
