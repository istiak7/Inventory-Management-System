using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inventory_Management_System.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerPaymentReversalOf : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ReversalOfId",
                table: "CustomerPayments",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPayments_ReversalOfId",
                table: "CustomerPayments",
                column: "ReversalOfId");

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerPayments_CustomerPayments_ReversalOfId",
                table: "CustomerPayments",
                column: "ReversalOfId",
                principalTable: "CustomerPayments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CustomerPayments_CustomerPayments_ReversalOfId",
                table: "CustomerPayments");

            migrationBuilder.DropIndex(
                name: "IX_CustomerPayments_ReversalOfId",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "ReversalOfId",
                table: "CustomerPayments");
        }
    }
}
