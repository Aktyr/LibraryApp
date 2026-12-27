using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LibApp.Infrastructure.Db.EFCore.Migrations
{
    /// <inheritdoc />
    public partial class AddCompensationPaymentFieldsToDiscardedBook : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CompensationIsPaid",
                schema: "library",
                table: "DiscardedBooks",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "CompensationPaidAt",
                schema: "library",
                table: "DiscardedBooks",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CompensationIsPaid",
                schema: "library",
                table: "DiscardedBooks");

            migrationBuilder.DropColumn(
                name: "CompensationPaidAt",
                schema: "library",
                table: "DiscardedBooks");
        }
    }
}
