using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inventory_Management_System.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantIdToEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "WarrantyClaims",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "UserRefreshTokens",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "UserPermissions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "UnitOfMeasures",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "SupplierTransactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Suppliers",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "SupplierPurchases",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "SupplierPurchasePayments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "SupplierPurchaseDetails",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "SupplierPayments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Submodules",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "StockTransfers",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "StockTransferDetails",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Stocks",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "SeedHistory",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "SalesReturns",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "SalesReturnLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "SaleEdits",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "SaleDetails",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "SaleCustomerPayments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Roles",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "RolePermissions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "RoleMenuActions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Quotations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "QuotationDetails",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "PurchaseReturnSerials",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "PurchaseReturns",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "PurchaseReturnLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "PurchaseEdits",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "ProductVariants",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "ProductSubCategories",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "ProductSerials",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Products",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "ProductCategories",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "PosSettings",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "PosHeldSales",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Permissions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "PartySettlements",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Modules",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Menus",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "MenuActions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "LabelTemplates",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "LabelPrintJobs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "InventoryTransactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Expenses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "ExpenseCategories",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Designations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Departments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "CustomerTransactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "CustomerSales",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Customers",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "CustomerPayments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "CompanySettings",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Brands",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Branches",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "BarcodeSettings",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_WarrantyClaims_TenantId",
                table: "WarrantyClaims",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_UserPermissions_TenantId",
                table: "UserPermissions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitOfMeasures_TenantId",
                table: "UnitOfMeasures",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierTransactions_TenantId",
                table: "SupplierTransactions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_TenantId",
                table: "Suppliers",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPurchases_TenantId",
                table: "SupplierPurchases",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPurchasePayments_TenantId",
                table: "SupplierPurchasePayments",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPurchaseDetails_TenantId",
                table: "SupplierPurchaseDetails",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_TenantId",
                table: "SupplierPayments",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_TenantId",
                table: "StockTransfers",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransferDetails_TenantId",
                table: "StockTransferDetails",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Stocks_TenantId",
                table: "Stocks",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesReturns_TenantId",
                table: "SalesReturns",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesReturnLines_TenantId",
                table: "SalesReturnLines",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_SaleEdits_TenantId",
                table: "SaleEdits",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_SaleDetails_TenantId",
                table: "SaleDetails",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_SaleCustomerPayments_TenantId",
                table: "SaleCustomerPayments",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_TenantId",
                table: "Roles",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_TenantId",
                table: "RolePermissions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleMenuActions_TenantId",
                table: "RoleMenuActions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_TenantId",
                table: "Quotations",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_QuotationDetails_TenantId",
                table: "QuotationDetails",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturnSerials_TenantId",
                table: "PurchaseReturnSerials",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturns_TenantId",
                table: "PurchaseReturns",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturnLines_TenantId",
                table: "PurchaseReturnLines",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseEdits_TenantId",
                table: "PurchaseEdits",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductVariants_TenantId",
                table: "ProductVariants",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductSubCategories_TenantId",
                table: "ProductSubCategories",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductSerials_TenantId",
                table: "ProductSerials",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_TenantId",
                table: "Products",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductCategories_TenantId",
                table: "ProductCategories",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_PosSettings_TenantId",
                table: "PosSettings",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_PosHeldSales_TenantId",
                table: "PosHeldSales",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_PartySettlements_TenantId",
                table: "PartySettlements",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_LabelTemplates_TenantId",
                table: "LabelTemplates",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_LabelPrintJobs_TenantId",
                table: "LabelPrintJobs",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryTransactions_TenantId",
                table: "InventoryTransactions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_TenantId",
                table: "Expenses",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseCategories_TenantId",
                table: "ExpenseCategories",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Designations_TenantId",
                table: "Designations",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Departments_TenantId",
                table: "Departments",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerTransactions_TenantId",
                table: "CustomerTransactions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerSales_TenantId",
                table: "CustomerSales",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Customers_TenantId",
                table: "Customers",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerPayments_TenantId",
                table: "CustomerPayments",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CompanySettings_TenantId",
                table: "CompanySettings",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Brands_TenantId",
                table: "Brands",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Branches_TenantId",
                table: "Branches",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_BarcodeSettings_TenantId",
                table: "BarcodeSettings",
                column: "TenantId");

            migrationBuilder.AddForeignKey(
                name: "FK_BarcodeSettings_Tenants_TenantId",
                table: "BarcodeSettings",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Branches_Tenants_TenantId",
                table: "Branches",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Brands_Tenants_TenantId",
                table: "Brands",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CompanySettings_Tenants_TenantId",
                table: "CompanySettings",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerPayments_Tenants_TenantId",
                table: "CustomerPayments",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Customers_Tenants_TenantId",
                table: "Customers",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerSales_Tenants_TenantId",
                table: "CustomerSales",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerTransactions_Tenants_TenantId",
                table: "CustomerTransactions",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Departments_Tenants_TenantId",
                table: "Departments",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Designations_Tenants_TenantId",
                table: "Designations",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ExpenseCategories_Tenants_TenantId",
                table: "ExpenseCategories",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Expenses_Tenants_TenantId",
                table: "Expenses",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryTransactions_Tenants_TenantId",
                table: "InventoryTransactions",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LabelPrintJobs_Tenants_TenantId",
                table: "LabelPrintJobs",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LabelTemplates_Tenants_TenantId",
                table: "LabelTemplates",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PartySettlements_Tenants_TenantId",
                table: "PartySettlements",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PosHeldSales_Tenants_TenantId",
                table: "PosHeldSales",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PosSettings_Tenants_TenantId",
                table: "PosSettings",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductCategories_Tenants_TenantId",
                table: "ProductCategories",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_Tenants_TenantId",
                table: "Products",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductSerials_Tenants_TenantId",
                table: "ProductSerials",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductSubCategories_Tenants_TenantId",
                table: "ProductSubCategories",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductVariants_Tenants_TenantId",
                table: "ProductVariants",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseEdits_Tenants_TenantId",
                table: "PurchaseEdits",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseReturnLines_Tenants_TenantId",
                table: "PurchaseReturnLines",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseReturns_Tenants_TenantId",
                table: "PurchaseReturns",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseReturnSerials_Tenants_TenantId",
                table: "PurchaseReturnSerials",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_QuotationDetails_Tenants_TenantId",
                table: "QuotationDetails",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Quotations_Tenants_TenantId",
                table: "Quotations",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RoleMenuActions_Tenants_TenantId",
                table: "RoleMenuActions",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RolePermissions_Tenants_TenantId",
                table: "RolePermissions",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Roles_Tenants_TenantId",
                table: "Roles",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SaleCustomerPayments_Tenants_TenantId",
                table: "SaleCustomerPayments",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SaleDetails_Tenants_TenantId",
                table: "SaleDetails",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SaleEdits_Tenants_TenantId",
                table: "SaleEdits",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesReturnLines_Tenants_TenantId",
                table: "SalesReturnLines",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesReturns_Tenants_TenantId",
                table: "SalesReturns",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Stocks_Tenants_TenantId",
                table: "Stocks",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockTransferDetails_Tenants_TenantId",
                table: "StockTransferDetails",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockTransfers_Tenants_TenantId",
                table: "StockTransfers",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierPayments_Tenants_TenantId",
                table: "SupplierPayments",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierPurchaseDetails_Tenants_TenantId",
                table: "SupplierPurchaseDetails",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierPurchasePayments_Tenants_TenantId",
                table: "SupplierPurchasePayments",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierPurchases_Tenants_TenantId",
                table: "SupplierPurchases",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Suppliers_Tenants_TenantId",
                table: "Suppliers",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierTransactions_Tenants_TenantId",
                table: "SupplierTransactions",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_UnitOfMeasures_Tenants_TenantId",
                table: "UnitOfMeasures",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_UserPermissions_Tenants_TenantId",
                table: "UserPermissions",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WarrantyClaims_Tenants_TenantId",
                table: "WarrantyClaims",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BarcodeSettings_Tenants_TenantId",
                table: "BarcodeSettings");

            migrationBuilder.DropForeignKey(
                name: "FK_Branches_Tenants_TenantId",
                table: "Branches");

            migrationBuilder.DropForeignKey(
                name: "FK_Brands_Tenants_TenantId",
                table: "Brands");

            migrationBuilder.DropForeignKey(
                name: "FK_CompanySettings_Tenants_TenantId",
                table: "CompanySettings");

            migrationBuilder.DropForeignKey(
                name: "FK_CustomerPayments_Tenants_TenantId",
                table: "CustomerPayments");

            migrationBuilder.DropForeignKey(
                name: "FK_Customers_Tenants_TenantId",
                table: "Customers");

            migrationBuilder.DropForeignKey(
                name: "FK_CustomerSales_Tenants_TenantId",
                table: "CustomerSales");

            migrationBuilder.DropForeignKey(
                name: "FK_CustomerTransactions_Tenants_TenantId",
                table: "CustomerTransactions");

            migrationBuilder.DropForeignKey(
                name: "FK_Departments_Tenants_TenantId",
                table: "Departments");

            migrationBuilder.DropForeignKey(
                name: "FK_Designations_Tenants_TenantId",
                table: "Designations");

            migrationBuilder.DropForeignKey(
                name: "FK_ExpenseCategories_Tenants_TenantId",
                table: "ExpenseCategories");

            migrationBuilder.DropForeignKey(
                name: "FK_Expenses_Tenants_TenantId",
                table: "Expenses");

            migrationBuilder.DropForeignKey(
                name: "FK_InventoryTransactions_Tenants_TenantId",
                table: "InventoryTransactions");

            migrationBuilder.DropForeignKey(
                name: "FK_LabelPrintJobs_Tenants_TenantId",
                table: "LabelPrintJobs");

            migrationBuilder.DropForeignKey(
                name: "FK_LabelTemplates_Tenants_TenantId",
                table: "LabelTemplates");

            migrationBuilder.DropForeignKey(
                name: "FK_PartySettlements_Tenants_TenantId",
                table: "PartySettlements");

            migrationBuilder.DropForeignKey(
                name: "FK_PosHeldSales_Tenants_TenantId",
                table: "PosHeldSales");

            migrationBuilder.DropForeignKey(
                name: "FK_PosSettings_Tenants_TenantId",
                table: "PosSettings");

            migrationBuilder.DropForeignKey(
                name: "FK_ProductCategories_Tenants_TenantId",
                table: "ProductCategories");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_Tenants_TenantId",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_ProductSerials_Tenants_TenantId",
                table: "ProductSerials");

            migrationBuilder.DropForeignKey(
                name: "FK_ProductSubCategories_Tenants_TenantId",
                table: "ProductSubCategories");

            migrationBuilder.DropForeignKey(
                name: "FK_ProductVariants_Tenants_TenantId",
                table: "ProductVariants");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseEdits_Tenants_TenantId",
                table: "PurchaseEdits");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseReturnLines_Tenants_TenantId",
                table: "PurchaseReturnLines");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseReturns_Tenants_TenantId",
                table: "PurchaseReturns");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseReturnSerials_Tenants_TenantId",
                table: "PurchaseReturnSerials");

            migrationBuilder.DropForeignKey(
                name: "FK_QuotationDetails_Tenants_TenantId",
                table: "QuotationDetails");

            migrationBuilder.DropForeignKey(
                name: "FK_Quotations_Tenants_TenantId",
                table: "Quotations");

            migrationBuilder.DropForeignKey(
                name: "FK_RoleMenuActions_Tenants_TenantId",
                table: "RoleMenuActions");

            migrationBuilder.DropForeignKey(
                name: "FK_RolePermissions_Tenants_TenantId",
                table: "RolePermissions");

            migrationBuilder.DropForeignKey(
                name: "FK_Roles_Tenants_TenantId",
                table: "Roles");

            migrationBuilder.DropForeignKey(
                name: "FK_SaleCustomerPayments_Tenants_TenantId",
                table: "SaleCustomerPayments");

            migrationBuilder.DropForeignKey(
                name: "FK_SaleDetails_Tenants_TenantId",
                table: "SaleDetails");

            migrationBuilder.DropForeignKey(
                name: "FK_SaleEdits_Tenants_TenantId",
                table: "SaleEdits");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesReturnLines_Tenants_TenantId",
                table: "SalesReturnLines");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesReturns_Tenants_TenantId",
                table: "SalesReturns");

            migrationBuilder.DropForeignKey(
                name: "FK_Stocks_Tenants_TenantId",
                table: "Stocks");

            migrationBuilder.DropForeignKey(
                name: "FK_StockTransferDetails_Tenants_TenantId",
                table: "StockTransferDetails");

            migrationBuilder.DropForeignKey(
                name: "FK_StockTransfers_Tenants_TenantId",
                table: "StockTransfers");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierPayments_Tenants_TenantId",
                table: "SupplierPayments");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierPurchaseDetails_Tenants_TenantId",
                table: "SupplierPurchaseDetails");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierPurchasePayments_Tenants_TenantId",
                table: "SupplierPurchasePayments");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierPurchases_Tenants_TenantId",
                table: "SupplierPurchases");

            migrationBuilder.DropForeignKey(
                name: "FK_Suppliers_Tenants_TenantId",
                table: "Suppliers");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierTransactions_Tenants_TenantId",
                table: "SupplierTransactions");

            migrationBuilder.DropForeignKey(
                name: "FK_UnitOfMeasures_Tenants_TenantId",
                table: "UnitOfMeasures");

            migrationBuilder.DropForeignKey(
                name: "FK_UserPermissions_Tenants_TenantId",
                table: "UserPermissions");

            migrationBuilder.DropForeignKey(
                name: "FK_WarrantyClaims_Tenants_TenantId",
                table: "WarrantyClaims");

            migrationBuilder.DropIndex(
                name: "IX_WarrantyClaims_TenantId",
                table: "WarrantyClaims");

            migrationBuilder.DropIndex(
                name: "IX_UserPermissions_TenantId",
                table: "UserPermissions");

            migrationBuilder.DropIndex(
                name: "IX_UnitOfMeasures_TenantId",
                table: "UnitOfMeasures");

            migrationBuilder.DropIndex(
                name: "IX_SupplierTransactions_TenantId",
                table: "SupplierTransactions");

            migrationBuilder.DropIndex(
                name: "IX_Suppliers_TenantId",
                table: "Suppliers");

            migrationBuilder.DropIndex(
                name: "IX_SupplierPurchases_TenantId",
                table: "SupplierPurchases");

            migrationBuilder.DropIndex(
                name: "IX_SupplierPurchasePayments_TenantId",
                table: "SupplierPurchasePayments");

            migrationBuilder.DropIndex(
                name: "IX_SupplierPurchaseDetails_TenantId",
                table: "SupplierPurchaseDetails");

            migrationBuilder.DropIndex(
                name: "IX_SupplierPayments_TenantId",
                table: "SupplierPayments");

            migrationBuilder.DropIndex(
                name: "IX_StockTransfers_TenantId",
                table: "StockTransfers");

            migrationBuilder.DropIndex(
                name: "IX_StockTransferDetails_TenantId",
                table: "StockTransferDetails");

            migrationBuilder.DropIndex(
                name: "IX_Stocks_TenantId",
                table: "Stocks");

            migrationBuilder.DropIndex(
                name: "IX_SalesReturns_TenantId",
                table: "SalesReturns");

            migrationBuilder.DropIndex(
                name: "IX_SalesReturnLines_TenantId",
                table: "SalesReturnLines");

            migrationBuilder.DropIndex(
                name: "IX_SaleEdits_TenantId",
                table: "SaleEdits");

            migrationBuilder.DropIndex(
                name: "IX_SaleDetails_TenantId",
                table: "SaleDetails");

            migrationBuilder.DropIndex(
                name: "IX_SaleCustomerPayments_TenantId",
                table: "SaleCustomerPayments");

            migrationBuilder.DropIndex(
                name: "IX_Roles_TenantId",
                table: "Roles");

            migrationBuilder.DropIndex(
                name: "IX_RolePermissions_TenantId",
                table: "RolePermissions");

            migrationBuilder.DropIndex(
                name: "IX_RoleMenuActions_TenantId",
                table: "RoleMenuActions");

            migrationBuilder.DropIndex(
                name: "IX_Quotations_TenantId",
                table: "Quotations");

            migrationBuilder.DropIndex(
                name: "IX_QuotationDetails_TenantId",
                table: "QuotationDetails");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseReturnSerials_TenantId",
                table: "PurchaseReturnSerials");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseReturns_TenantId",
                table: "PurchaseReturns");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseReturnLines_TenantId",
                table: "PurchaseReturnLines");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseEdits_TenantId",
                table: "PurchaseEdits");

            migrationBuilder.DropIndex(
                name: "IX_ProductVariants_TenantId",
                table: "ProductVariants");

            migrationBuilder.DropIndex(
                name: "IX_ProductSubCategories_TenantId",
                table: "ProductSubCategories");

            migrationBuilder.DropIndex(
                name: "IX_ProductSerials_TenantId",
                table: "ProductSerials");

            migrationBuilder.DropIndex(
                name: "IX_Products_TenantId",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_ProductCategories_TenantId",
                table: "ProductCategories");

            migrationBuilder.DropIndex(
                name: "IX_PosSettings_TenantId",
                table: "PosSettings");

            migrationBuilder.DropIndex(
                name: "IX_PosHeldSales_TenantId",
                table: "PosHeldSales");

            migrationBuilder.DropIndex(
                name: "IX_PartySettlements_TenantId",
                table: "PartySettlements");

            migrationBuilder.DropIndex(
                name: "IX_LabelTemplates_TenantId",
                table: "LabelTemplates");

            migrationBuilder.DropIndex(
                name: "IX_LabelPrintJobs_TenantId",
                table: "LabelPrintJobs");

            migrationBuilder.DropIndex(
                name: "IX_InventoryTransactions_TenantId",
                table: "InventoryTransactions");

            migrationBuilder.DropIndex(
                name: "IX_Expenses_TenantId",
                table: "Expenses");

            migrationBuilder.DropIndex(
                name: "IX_ExpenseCategories_TenantId",
                table: "ExpenseCategories");

            migrationBuilder.DropIndex(
                name: "IX_Designations_TenantId",
                table: "Designations");

            migrationBuilder.DropIndex(
                name: "IX_Departments_TenantId",
                table: "Departments");

            migrationBuilder.DropIndex(
                name: "IX_CustomerTransactions_TenantId",
                table: "CustomerTransactions");

            migrationBuilder.DropIndex(
                name: "IX_CustomerSales_TenantId",
                table: "CustomerSales");

            migrationBuilder.DropIndex(
                name: "IX_Customers_TenantId",
                table: "Customers");

            migrationBuilder.DropIndex(
                name: "IX_CustomerPayments_TenantId",
                table: "CustomerPayments");

            migrationBuilder.DropIndex(
                name: "IX_CompanySettings_TenantId",
                table: "CompanySettings");

            migrationBuilder.DropIndex(
                name: "IX_Brands_TenantId",
                table: "Brands");

            migrationBuilder.DropIndex(
                name: "IX_Branches_TenantId",
                table: "Branches");

            migrationBuilder.DropIndex(
                name: "IX_BarcodeSettings_TenantId",
                table: "BarcodeSettings");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "WarrantyClaims");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "UserRefreshTokens");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "UserPermissions");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "UnitOfMeasures");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "SupplierTransactions");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "SupplierPurchases");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "SupplierPurchasePayments");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "SupplierPurchaseDetails");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "SupplierPayments");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Submodules");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "StockTransfers");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "StockTransferDetails");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Stocks");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "SeedHistory");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "SalesReturns");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "SalesReturnLines");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "SaleEdits");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "SaleDetails");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "SaleCustomerPayments");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Roles");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "RolePermissions");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "RoleMenuActions");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "QuotationDetails");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "PurchaseReturnSerials");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "PurchaseReturns");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "PurchaseReturnLines");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "PurchaseEdits");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "ProductVariants");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "ProductSubCategories");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "ProductSerials");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "ProductCategories");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "PosSettings");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "PosHeldSales");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Permissions");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "PartySettlements");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Modules");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Menus");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "MenuActions");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "LabelTemplates");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "LabelPrintJobs");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "InventoryTransactions");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "ExpenseCategories");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Designations");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Departments");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "CustomerTransactions");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "CustomerSales");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "CustomerPayments");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "CompanySettings");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Brands");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "BarcodeSettings");
        }
    }
}
