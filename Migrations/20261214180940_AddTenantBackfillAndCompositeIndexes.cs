using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inventory_Management_System.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantBackfillAndCompositeIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ----------------------------------------------------------------------------------
            // DATA BACKFILL (runs first, before the composite unique indexes below).
            // Moves ALL existing rows into one "Default Organization" tenant so that, after this,
            // every business row belongs to a tenant and (TenantId, X) uniqueness holds.
            // Platform-global tables (menus, permissions, seed history, refresh tokens) keep
            // TenantId = null; they have NO foreign key to "Tenants", which is how the loop in
            // step 5 tells them apart from tenant-owned tables.
            // ----------------------------------------------------------------------------------
            migrationBuilder.Sql(
                """
                -- 1) The default/legacy tenant (fixed id, Active).
                INSERT INTO "Tenants" ("Id", "Name", "Code", "Status", "CreatedAt", "UpdatedAt")
                VALUES ('11111111-1111-1111-1111-111111111111', 'Default Organization', 'DEFAULT', 0, now(), now())
                ON CONFLICT ("Id") DO NOTHING;

                -- 2) Roles: every role except the platform SuperAdmin joins the default tenant.
                UPDATE "Roles" SET "TenantId" = '11111111-1111-1111-1111-111111111111'
                WHERE "TenantId" IS NULL AND "Name" <> 'SuperAdmin';

                -- 3) Users: everyone except SuperAdmin-role users joins the default tenant
                --    (SuperAdmin is a platform user and stays TenantId = null).
                UPDATE "Users" SET "TenantId" = '11111111-1111-1111-1111-111111111111'
                WHERE "TenantId" IS NULL
                  AND "RoleId" NOT IN (SELECT "Id" FROM "Roles" WHERE "Name" = 'SuperAdmin');

                -- 4) Access-control child rows follow their parent role / user.
                UPDATE "RolePermissions" rp SET "TenantId" = r."TenantId"
                FROM "Roles" r WHERE rp."RoleId" = r."Id" AND rp."TenantId" IS NULL;

                UPDATE "RoleMenuActions" rma SET "TenantId" = r."TenantId"
                FROM "Roles" r WHERE rma."RoleId" = r."Id" AND rma."TenantId" IS NULL;

                UPDATE "UserPermissions" up SET "TenantId" = u."TenantId"
                FROM "Users" u WHERE up."UserId" = u."Id" AND up."TenantId" IS NULL;

                -- 5) Every other tenant-owned table (those with a FK to "Tenants"): null -> default.
                DO $$
                DECLARE r record;
                BEGIN
                  FOR r IN
                    SELECT DISTINCT tc.table_name
                    FROM information_schema.table_constraints tc
                    JOIN information_schema.constraint_column_usage ccu
                      ON tc.constraint_name = ccu.constraint_name AND tc.table_schema = ccu.table_schema
                    WHERE tc.constraint_type = 'FOREIGN KEY'
                      AND tc.table_schema = 'public'
                      AND ccu.table_name = 'Tenants'
                      AND tc.table_name NOT IN ('Users','Roles','RolePermissions','RoleMenuActions','UserPermissions')
                  LOOP
                    EXECUTE format(
                      'UPDATE %I SET "TenantId" = ''11111111-1111-1111-1111-111111111111'' WHERE "TenantId" IS NULL',
                      r.table_name);
                  END LOOP;
                END $$;
                """);

            migrationBuilder.DropIndex(
                name: "IX_WarrantyClaims_ClaimNumber",
                table: "WarrantyClaims");

            migrationBuilder.DropIndex(
                name: "IX_UnitOfMeasures_Name",
                table: "UnitOfMeasures");

            migrationBuilder.DropIndex(
                name: "IX_UnitOfMeasures_ShortName",
                table: "UnitOfMeasures");

            migrationBuilder.DropIndex(
                name: "IX_Suppliers_Email",
                table: "Suppliers");

            migrationBuilder.DropIndex(
                name: "IX_SupplierPurchases_InvoiceNumber",
                table: "SupplierPurchases");

            migrationBuilder.DropIndex(
                name: "IX_StockTransfers_Reference",
                table: "StockTransfers");

            migrationBuilder.DropIndex(
                name: "IX_Stocks_BranchId_ProductVariantId",
                table: "Stocks");

            migrationBuilder.DropIndex(
                name: "IX_SalesReturns_ReturnNumber",
                table: "SalesReturns");

            migrationBuilder.DropIndex(
                name: "IX_Quotations_QuotationNumber",
                table: "Quotations");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseReturns_ReturnNumber",
                table: "PurchaseReturns");

            migrationBuilder.DropIndex(
                name: "IX_ProductVariants_SKU",
                table: "ProductVariants");

            migrationBuilder.DropIndex(
                name: "IX_ProductSerials_SerialNumber",
                table: "ProductSerials");

            migrationBuilder.DropIndex(
                name: "IX_LabelTemplates_Name",
                table: "LabelTemplates");

            migrationBuilder.DropIndex(
                name: "IX_CustomerSales_InvoiceNumber",
                table: "CustomerSales");

            migrationBuilder.DropIndex(
                name: "IX_Customers_PhoneNumber",
                table: "Customers");

            migrationBuilder.DropIndex(
                name: "IX_CompanySettings_BranchId",
                table: "CompanySettings");

            migrationBuilder.CreateIndex(
                name: "IX_WarrantyClaims_TenantId_ClaimNumber",
                table: "WarrantyClaims",
                columns: new[] { "TenantId", "ClaimNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UnitOfMeasures_TenantId_Name",
                table: "UnitOfMeasures",
                columns: new[] { "TenantId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UnitOfMeasures_TenantId_ShortName",
                table: "UnitOfMeasures",
                columns: new[] { "TenantId", "ShortName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_TenantId_Email",
                table: "Suppliers",
                columns: new[] { "TenantId", "Email" },
                unique: true,
                filter: "\"Email\" <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPurchases_TenantId_InvoiceNumber",
                table: "SupplierPurchases",
                columns: new[] { "TenantId", "InvoiceNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_TenantId_Reference",
                table: "StockTransfers",
                columns: new[] { "TenantId", "Reference" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Stocks_BranchId",
                table: "Stocks",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_Stocks_TenantId_BranchId_ProductVariantId",
                table: "Stocks",
                columns: new[] { "TenantId", "BranchId", "ProductVariantId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesReturns_TenantId_ReturnNumber",
                table: "SalesReturns",
                columns: new[] { "TenantId", "ReturnNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_TenantId_QuotationNumber",
                table: "Quotations",
                columns: new[] { "TenantId", "QuotationNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturns_TenantId_ReturnNumber",
                table: "PurchaseReturns",
                columns: new[] { "TenantId", "ReturnNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductVariants_TenantId_SKU",
                table: "ProductVariants",
                columns: new[] { "TenantId", "SKU" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductSerials_TenantId_SerialNumber",
                table: "ProductSerials",
                columns: new[] { "TenantId", "SerialNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LabelTemplates_TenantId_Name",
                table: "LabelTemplates",
                columns: new[] { "TenantId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerSales_TenantId_InvoiceNumber",
                table: "CustomerSales",
                columns: new[] { "TenantId", "InvoiceNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Customers_TenantId_PhoneNumber",
                table: "Customers",
                columns: new[] { "TenantId", "PhoneNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CompanySettings_BranchId",
                table: "CompanySettings",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_CompanySettings_TenantId_BranchId",
                table: "CompanySettings",
                columns: new[] { "TenantId", "BranchId" },
                unique: true,
                filter: "\"BranchId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WarrantyClaims_TenantId_ClaimNumber",
                table: "WarrantyClaims");

            migrationBuilder.DropIndex(
                name: "IX_UnitOfMeasures_TenantId_Name",
                table: "UnitOfMeasures");

            migrationBuilder.DropIndex(
                name: "IX_UnitOfMeasures_TenantId_ShortName",
                table: "UnitOfMeasures");

            migrationBuilder.DropIndex(
                name: "IX_Suppliers_TenantId_Email",
                table: "Suppliers");

            migrationBuilder.DropIndex(
                name: "IX_SupplierPurchases_TenantId_InvoiceNumber",
                table: "SupplierPurchases");

            migrationBuilder.DropIndex(
                name: "IX_StockTransfers_TenantId_Reference",
                table: "StockTransfers");

            migrationBuilder.DropIndex(
                name: "IX_Stocks_BranchId",
                table: "Stocks");

            migrationBuilder.DropIndex(
                name: "IX_Stocks_TenantId_BranchId_ProductVariantId",
                table: "Stocks");

            migrationBuilder.DropIndex(
                name: "IX_SalesReturns_TenantId_ReturnNumber",
                table: "SalesReturns");

            migrationBuilder.DropIndex(
                name: "IX_Quotations_TenantId_QuotationNumber",
                table: "Quotations");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseReturns_TenantId_ReturnNumber",
                table: "PurchaseReturns");

            migrationBuilder.DropIndex(
                name: "IX_ProductVariants_TenantId_SKU",
                table: "ProductVariants");

            migrationBuilder.DropIndex(
                name: "IX_ProductSerials_TenantId_SerialNumber",
                table: "ProductSerials");

            migrationBuilder.DropIndex(
                name: "IX_LabelTemplates_TenantId_Name",
                table: "LabelTemplates");

            migrationBuilder.DropIndex(
                name: "IX_CustomerSales_TenantId_InvoiceNumber",
                table: "CustomerSales");

            migrationBuilder.DropIndex(
                name: "IX_Customers_TenantId_PhoneNumber",
                table: "Customers");

            migrationBuilder.DropIndex(
                name: "IX_CompanySettings_BranchId",
                table: "CompanySettings");

            migrationBuilder.DropIndex(
                name: "IX_CompanySettings_TenantId_BranchId",
                table: "CompanySettings");

            migrationBuilder.CreateIndex(
                name: "IX_WarrantyClaims_ClaimNumber",
                table: "WarrantyClaims",
                column: "ClaimNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UnitOfMeasures_Name",
                table: "UnitOfMeasures",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UnitOfMeasures_ShortName",
                table: "UnitOfMeasures",
                column: "ShortName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_Email",
                table: "Suppliers",
                column: "Email",
                unique: true,
                filter: "\"Email\" <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPurchases_InvoiceNumber",
                table: "SupplierPurchases",
                column: "InvoiceNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_Reference",
                table: "StockTransfers",
                column: "Reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Stocks_BranchId_ProductVariantId",
                table: "Stocks",
                columns: new[] { "BranchId", "ProductVariantId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesReturns_ReturnNumber",
                table: "SalesReturns",
                column: "ReturnNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_QuotationNumber",
                table: "Quotations",
                column: "QuotationNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturns_ReturnNumber",
                table: "PurchaseReturns",
                column: "ReturnNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductVariants_SKU",
                table: "ProductVariants",
                column: "SKU",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductSerials_SerialNumber",
                table: "ProductSerials",
                column: "SerialNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LabelTemplates_Name",
                table: "LabelTemplates",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerSales_InvoiceNumber",
                table: "CustomerSales",
                column: "InvoiceNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Customers_PhoneNumber",
                table: "Customers",
                column: "PhoneNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CompanySettings_BranchId",
                table: "CompanySettings",
                column: "BranchId",
                unique: true,
                filter: "\"BranchId\" IS NOT NULL");
        }
    }
}
