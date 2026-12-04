using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inventory_Management_System.Migrations
{
    /// <inheritdoc />
    public partial class AddBranchToCompanySetting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BranchId",
                table: "CompanySettings",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CompanySettings_BranchId",
                table: "CompanySettings",
                column: "BranchId",
                unique: true,
                filter: "\"BranchId\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_CompanySettings_Branches_BranchId",
                table: "CompanySettings",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CompanySettings_Branches_BranchId",
                table: "CompanySettings");

            migrationBuilder.DropIndex(
                name: "IX_CompanySettings_BranchId",
                table: "CompanySettings");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "CompanySettings");
        }
    }
}
