using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inventory_Management_System.Migrations
{
    /// <inheritdoc />
    public partial class BackfillQuotationBranch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Legacy quotations predate the branch field (BranchId left at the default 0, or pointing
            // at a branch that no longer exists). Give each the lowest-id (head-office / "smartIT")
            // branch so the document resolves a branch and prints the default letterhead. Idempotent:
            // re-running matches nothing once every quotation has a valid branch.
            migrationBuilder.Sql(@"
                UPDATE ""Quotations""
                SET ""BranchId"" = (SELECT MIN(""Id"") FROM ""Branches"")
                WHERE ""BranchId"" = 0
                   OR ""BranchId"" NOT IN (SELECT ""Id"" FROM ""Branches"");");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
