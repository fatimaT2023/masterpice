using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class PayPal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ChargedAmount",
                table: "PaymentAttempts",
                type: "decimal(10,2)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChargedCurrency",
                table: "PaymentAttempts",
                type: "nvarchar(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Method",
                table: "PaymentAttempts",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "cliq");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ChargedAmount",
                table: "PaymentAttempts");

            migrationBuilder.DropColumn(
                name: "ChargedCurrency",
                table: "PaymentAttempts");

            migrationBuilder.DropColumn(
                name: "Method",
                table: "PaymentAttempts");
        }
    }
}
