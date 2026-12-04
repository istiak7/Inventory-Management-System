using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inventory_Management_System.Migrations
{
    /// <inheritdoc />
    public partial class AddBranchToQuotation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BranchId",
                table: "Quotations",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Existing quotations predate the branch field. Give each a valid branch before the
            // foreign key is enforced: the branch of the sale it was converted into when there is
            // one, otherwise the lowest-numbered (head-office) branch.
            migrationBuilder.Sql(@"
                UPDATE ""Quotations"" q
                SET ""BranchId"" = COALESCE(
                    (SELECT cs.""BranchId"" FROM ""CustomerSales"" cs WHERE cs.""Id"" = q.""ConvertedSaleId""),
                    (SELECT MIN(b.""Id"") FROM ""Branches"" b))
                WHERE q.""BranchId"" = 0;");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_BranchId",
                table: "Quotations",
                column: "BranchId");

            migrationBuilder.AddForeignKey(
                name: "FK_Quotations_Branches_BranchId",
                table: "Quotations",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Quotations_Branches_BranchId",
                table: "Quotations");

            migrationBuilder.DropIndex(
                name: "IX_Quotations_BranchId",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "Quotations");
        }
    }
}
