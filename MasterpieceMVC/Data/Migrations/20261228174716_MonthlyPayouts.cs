using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class MonthlyPayouts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PayPalEmail",
                table: "Specialists",
                type: "nvarchar(127)",
                maxLength: 127,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PayoutStatementId",
                table: "Payments",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PayoutStatements",
                columns: table => new
                {
                    PayoutStatementId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ClientId = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Month = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(10,2)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Answer = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    AnsweredAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Method = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Dollars = table.Column<decimal>(type: "decimal(10,2)", nullable: true),
                    SentTo = table.Column<string>(type: "nvarchar(127)", maxLength: 127, nullable: true),
                    Attempt = table.Column<int>(type: "int", nullable: false),
                    BatchId = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    Detail = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SentAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PaidAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SpecialistId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayoutStatements", x => x.PayoutStatementId);
                    table.ForeignKey(
                        name: "FK_PayoutStatements_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PayoutStatements_Specialists_SpecialistId",
                        column: x => x.SpecialistId,
                        principalTable: "Specialists",
                        principalColumn: "SpecialistId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TeamMessages",
                columns: table => new
                {
                    TeamMessageId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ClientId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Body = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    FromTeam = table.Column<bool>(type: "bit", nullable: false),
                    SentAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReadAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SpecialistId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    PayoutStatementId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeamMessages", x => x.TeamMessageId);
                    table.ForeignKey(
                        name: "FK_TeamMessages_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TeamMessages_PayoutStatements_PayoutStatementId",
                        column: x => x.PayoutStatementId,
                        principalTable: "PayoutStatements",
                        principalColumn: "PayoutStatementId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TeamMessages_Specialists_SpecialistId",
                        column: x => x.SpecialistId,
                        principalTable: "Specialists",
                        principalColumn: "SpecialistId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_PayoutStatementId",
                table: "Payments",
                column: "PayoutStatementId");

            migrationBuilder.CreateIndex(
                name: "IX_PayoutStatements_ClientId",
                table: "PayoutStatements",
                column: "ClientId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PayoutStatements_SpecialistId_Month",
                table: "PayoutStatements",
                columns: new[] { "SpecialistId", "Month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PayoutStatements_UserId",
                table: "PayoutStatements",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_TeamMessages_ClientId",
                table: "TeamMessages",
                column: "ClientId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TeamMessages_PayoutStatementId",
                table: "TeamMessages",
                column: "PayoutStatementId");

            migrationBuilder.CreateIndex(
                name: "IX_TeamMessages_SpecialistId",
                table: "TeamMessages",
                column: "SpecialistId");

            migrationBuilder.CreateIndex(
                name: "IX_TeamMessages_UserId",
                table: "TeamMessages",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_PayoutStatements_PayoutStatementId",
                table: "Payments",
                column: "PayoutStatementId",
                principalTable: "PayoutStatements",
                principalColumn: "PayoutStatementId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Payments_PayoutStatements_PayoutStatementId",
                table: "Payments");

            migrationBuilder.DropTable(
                name: "TeamMessages");

            migrationBuilder.DropTable(
                name: "PayoutStatements");

            migrationBuilder.DropIndex(
                name: "IX_Payments_PayoutStatementId",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "PayPalEmail",
                table: "Specialists");

            migrationBuilder.DropColumn(
                name: "PayoutStatementId",
                table: "Payments");
        }
    }
}
