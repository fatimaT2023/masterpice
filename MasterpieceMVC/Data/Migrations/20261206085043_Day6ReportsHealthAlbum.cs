using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class Day6ReportsHealthAlbum : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ReportFollowUps_ReportId",
                table: "ReportFollowUps");

            migrationBuilder.DropIndex(
                name: "IX_ChildMilestones_ChildId",
                table: "ChildMilestones");

            migrationBuilder.AddColumn<string>(
                name: "DataJson",
                table: "Reports",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Note",
                table: "ReportFollowUps",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(1000)",
                oldMaxLength: 1000,
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClientId",
                table: "Observations",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "DataJson",
                table: "Observations",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "Observations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "Observations",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "MilestoneKey",
                table: "Milestones",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ClientId",
                table: "HealthNotes",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "DataJson",
                table: "HealthNotes",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "HealthNotes",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "HealthNotes",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "ClientId",
                table: "GrowthMeasurements",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "DataJson",
                table: "GrowthMeasurements",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "GrowthMeasurements",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "GrowthMeasurements",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AlterColumn<int>(
                name: "VaccineId",
                table: "ChildVaccinations",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<string>(
                name: "ClientId",
                table: "ChildVaccinations",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "DataJson",
                table: "ChildVaccinations",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "ChildVaccinations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "ChildVaccinations",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "VaccineName",
                table: "ChildVaccinations",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ClientId",
                table: "ChildActivities",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ClientId",
                table: "AlbumPhotos",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ContentType",
                table: "AlbumPhotos",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "FileName",
                table: "AlbumPhotos",
                type: "nvarchar(260)",
                maxLength: 260,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "SizeBytes",
                table: "AlbumPhotos",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<string>(
                name: "Title",
                table: "AlbumPhotos",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "UploadedByName",
                table: "AlbumPhotos",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UploadedByUserId",
                table: "AlbumPhotos",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ActivityKey",
                table: "Activities",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_Vaccines_ScheduleKey",
                table: "Vaccines",
                column: "ScheduleKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReportFollowUps_ReportId",
                table: "ReportFollowUps",
                column: "ReportId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Observations_ClientId",
                table: "Observations",
                column: "ClientId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Milestones_MilestoneKey",
                table: "Milestones",
                column: "MilestoneKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HealthNotes_ClientId",
                table: "HealthNotes",
                column: "ClientId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GrowthMeasurements_ClientId",
                table: "GrowthMeasurements",
                column: "ClientId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChildVaccinations_ClientId",
                table: "ChildVaccinations",
                column: "ClientId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChildMilestones_ChildId_MilestoneId",
                table: "ChildMilestones",
                columns: new[] { "ChildId", "MilestoneId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChildActivities_ClientId",
                table: "ChildActivities",
                column: "ClientId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AlbumPhotos_ClientId",
                table: "AlbumPhotos",
                column: "ClientId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Activities_ActivityKey",
                table: "Activities",
                column: "ActivityKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Vaccines_ScheduleKey",
                table: "Vaccines");

            migrationBuilder.DropIndex(
                name: "IX_ReportFollowUps_ReportId",
                table: "ReportFollowUps");

            migrationBuilder.DropIndex(
                name: "IX_Observations_ClientId",
                table: "Observations");

            migrationBuilder.DropIndex(
                name: "IX_Milestones_MilestoneKey",
                table: "Milestones");

            migrationBuilder.DropIndex(
                name: "IX_HealthNotes_ClientId",
                table: "HealthNotes");

            migrationBuilder.DropIndex(
                name: "IX_GrowthMeasurements_ClientId",
                table: "GrowthMeasurements");

            migrationBuilder.DropIndex(
                name: "IX_ChildVaccinations_ClientId",
                table: "ChildVaccinations");

            migrationBuilder.DropIndex(
                name: "IX_ChildMilestones_ChildId_MilestoneId",
                table: "ChildMilestones");

            migrationBuilder.DropIndex(
                name: "IX_ChildActivities_ClientId",
                table: "ChildActivities");

            migrationBuilder.DropIndex(
                name: "IX_AlbumPhotos_ClientId",
                table: "AlbumPhotos");

            migrationBuilder.DropIndex(
                name: "IX_Activities_ActivityKey",
                table: "Activities");

            migrationBuilder.DropColumn(
                name: "DataJson",
                table: "Reports");

            migrationBuilder.DropColumn(
                name: "ClientId",
                table: "Observations");

            migrationBuilder.DropColumn(
                name: "DataJson",
                table: "Observations");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "Observations");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "Observations");

            migrationBuilder.DropColumn(
                name: "MilestoneKey",
                table: "Milestones");

            migrationBuilder.DropColumn(
                name: "ClientId",
                table: "HealthNotes");

            migrationBuilder.DropColumn(
                name: "DataJson",
                table: "HealthNotes");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "HealthNotes");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "HealthNotes");

            migrationBuilder.DropColumn(
                name: "ClientId",
                table: "GrowthMeasurements");

            migrationBuilder.DropColumn(
                name: "DataJson",
                table: "GrowthMeasurements");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "GrowthMeasurements");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "GrowthMeasurements");

            migrationBuilder.DropColumn(
                name: "ClientId",
                table: "ChildVaccinations");

            migrationBuilder.DropColumn(
                name: "DataJson",
                table: "ChildVaccinations");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "ChildVaccinations");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "ChildVaccinations");

            migrationBuilder.DropColumn(
                name: "VaccineName",
                table: "ChildVaccinations");

            migrationBuilder.DropColumn(
                name: "ClientId",
                table: "ChildActivities");

            migrationBuilder.DropColumn(
                name: "ClientId",
                table: "AlbumPhotos");

            migrationBuilder.DropColumn(
                name: "ContentType",
                table: "AlbumPhotos");

            migrationBuilder.DropColumn(
                name: "FileName",
                table: "AlbumPhotos");

            migrationBuilder.DropColumn(
                name: "SizeBytes",
                table: "AlbumPhotos");

            migrationBuilder.DropColumn(
                name: "Title",
                table: "AlbumPhotos");

            migrationBuilder.DropColumn(
                name: "UploadedByName",
                table: "AlbumPhotos");

            migrationBuilder.DropColumn(
                name: "UploadedByUserId",
                table: "AlbumPhotos");

            migrationBuilder.DropColumn(
                name: "ActivityKey",
                table: "Activities");

            migrationBuilder.AlterColumn<string>(
                name: "Note",
                table: "ReportFollowUps",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(2000)",
                oldMaxLength: 2000,
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "VaccineId",
                table: "ChildVaccinations",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReportFollowUps_ReportId",
                table: "ReportFollowUps",
                column: "ReportId");

            migrationBuilder.CreateIndex(
                name: "IX_ChildMilestones_ChildId",
                table: "ChildMilestones",
                column: "ChildId");
        }
    }
}
