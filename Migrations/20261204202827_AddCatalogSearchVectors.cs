using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace Inventory_Management_System.Migrations
{
    /// <inheritdoc />
    public partial class AddCatalogSearchVectors : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<NpgsqlTsVector>(
                name: "SearchVector",
                table: "UnitOfMeasures",
                type: "tsvector",
                nullable: false,
                computedColumnSql: "setweight(to_tsvector('simple', coalesce(\"Name\", '')), 'A') || setweight(to_tsvector('simple', coalesce(\"ShortName\", '')), 'B') || setweight(to_tsvector('simple', coalesce(\"Description\", '')), 'B')",
                stored: true);

            migrationBuilder.AddColumn<NpgsqlTsVector>(
                name: "SearchVector",
                table: "ProductSubCategories",
                type: "tsvector",
                nullable: false,
                computedColumnSql: "setweight(to_tsvector('simple', coalesce(\"SubCategoryName\", '')), 'A') || setweight(to_tsvector('simple', coalesce(\"Code\", '')), 'B') || setweight(to_tsvector('simple', coalesce(\"Description\", '')), 'B')",
                stored: true);

            migrationBuilder.AddColumn<NpgsqlTsVector>(
                name: "SearchVector",
                table: "ProductCategories",
                type: "tsvector",
                nullable: false,
                computedColumnSql: "setweight(to_tsvector('simple', coalesce(\"CategoryName\", '')), 'A') || setweight(to_tsvector('simple', coalesce(\"Code\", '')), 'B') || setweight(to_tsvector('simple', coalesce(\"Description\", '')), 'B')",
                stored: true);

            migrationBuilder.AddColumn<NpgsqlTsVector>(
                name: "SearchVector",
                table: "Brands",
                type: "tsvector",
                nullable: false,
                computedColumnSql: "setweight(to_tsvector('simple', coalesce(\"Name\", '')), 'A') || setweight(to_tsvector('simple', coalesce(\"Description\", '')), 'B')",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "IX_UnitOfMeasures_SearchVector",
                table: "UnitOfMeasures",
                column: "SearchVector")
                .Annotation("Npgsql:IndexMethod", "GIN");

            migrationBuilder.CreateIndex(
                name: "IX_ProductSubCategories_SearchVector",
                table: "ProductSubCategories",
                column: "SearchVector")
                .Annotation("Npgsql:IndexMethod", "GIN");

            migrationBuilder.CreateIndex(
                name: "IX_ProductCategories_SearchVector",
                table: "ProductCategories",
                column: "SearchVector")
                .Annotation("Npgsql:IndexMethod", "GIN");

            migrationBuilder.CreateIndex(
                name: "IX_Brands_SearchVector",
                table: "Brands",
                column: "SearchVector")
                .Annotation("Npgsql:IndexMethod", "GIN");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UnitOfMeasures_SearchVector",
                table: "UnitOfMeasures");

            migrationBuilder.DropIndex(
                name: "IX_ProductSubCategories_SearchVector",
                table: "ProductSubCategories");

            migrationBuilder.DropIndex(
                name: "IX_ProductCategories_SearchVector",
                table: "ProductCategories");

            migrationBuilder.DropIndex(
                name: "IX_Brands_SearchVector",
                table: "Brands");

            migrationBuilder.DropColumn(
                name: "SearchVector",
                table: "UnitOfMeasures");

            migrationBuilder.DropColumn(
                name: "SearchVector",
                table: "ProductSubCategories");

            migrationBuilder.DropColumn(
                name: "SearchVector",
                table: "ProductCategories");

            migrationBuilder.DropColumn(
                name: "SearchVector",
                table: "Brands");
        }
    }
}
