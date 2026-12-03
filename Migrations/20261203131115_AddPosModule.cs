using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Inventory_Management_System.Migrations
{
    /// <inheritdoc />
    public partial class AddPosModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IdempotencyKey",
                table: "CustomerSales",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "CustomerSales",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Standard");

            migrationBuilder.CreateTable(
                name: "PosHeldSales",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BranchId = table.Column<int>(type: "integer", nullable: false),
                    CustomerId = table.Column<int>(type: "integer", nullable: true),
                    CustomerName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ItemCount = table.Column<int>(type: "integer", nullable: false),
                    TotalAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CartJson = table.Column<string>(type: "jsonb", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpDatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedById = table.Column<int>(type: "integer", nullable: true),
                    UpdatedById = table.Column<int>(type: "integer", nullable: true),
                    IsActive = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PosHeldSales", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PosHeldSales_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PosHeldSales_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "PosSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    DefaultBranchId = table.Column<int>(type: "integer", nullable: true),
                    DefaultCustomerId = table.Column<int>(type: "integer", nullable: true),
                    AllowDiscount = table.Column<bool>(type: "boolean", nullable: false),
                    MaxDiscountPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    DefaultTaxPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    EnableBarcodeScan = table.Column<bool>(type: "boolean", nullable: false),
                    EnableSerialSelection = table.Column<bool>(type: "boolean", nullable: false),
                    AllowCreditSale = table.Column<bool>(type: "boolean", nullable: false),
                    AllowHold = table.Column<bool>(type: "boolean", nullable: false),
                    DefaultPaymentMethod = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    PaymentMethods = table.Column<List<string>>(type: "text[]", nullable: false),
                    InvoicePrefix = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    InvoiceIncludeYear = table.Column<bool>(type: "boolean", nullable: false),
                    InvoiceNumberDigits = table.Column<int>(type: "integer", nullable: false),
                    ReceiptPaperWidth = table.Column<int>(type: "integer", nullable: false),
                    ReceiptHeader = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    ReceiptFooter = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    ReceiptShowLogo = table.Column<bool>(type: "boolean", nullable: false),
                    AutoPrintReceipt = table.Column<bool>(type: "boolean", nullable: false),
                    DefaultPrintFormat = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpDatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedById = table.Column<int>(type: "integer", nullable: true),
                    UpdatedById = table.Column<int>(type: "integer", nullable: true),
                    IsActive = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PosSettings", x => x.Id);
                    table.CheckConstraint("CK_PosSettings_DefaultTaxPercent", "\"DefaultTaxPercent\" >= 0 AND \"DefaultTaxPercent\" <= 100");
                    table.CheckConstraint("CK_PosSettings_MaxDiscountPercent", "\"MaxDiscountPercent\" >= 0 AND \"MaxDiscountPercent\" <= 100");
                    table.ForeignKey(
                        name: "FK_PosSettings_Branches_DefaultBranchId",
                        column: x => x.DefaultBranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PosSettings_Customers_DefaultCustomerId",
                        column: x => x.DefaultCustomerId,
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerSales_IdempotencyKey",
                table: "CustomerSales",
                column: "IdempotencyKey",
                unique: true,
                filter: "\"IdempotencyKey\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PosHeldSales_BranchId",
                table: "PosHeldSales",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_PosHeldSales_CustomerId",
                table: "PosHeldSales",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_PosSettings_DefaultBranchId",
                table: "PosSettings",
                column: "DefaultBranchId");

            migrationBuilder.CreateIndex(
                name: "IX_PosSettings_DefaultCustomerId",
                table: "PosSettings",
                column: "DefaultCustomerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PosHeldSales");

            migrationBuilder.DropTable(
                name: "PosSettings");

            migrationBuilder.DropIndex(
                name: "IX_CustomerSales_IdempotencyKey",
                table: "CustomerSales");

            migrationBuilder.DropColumn(
                name: "IdempotencyKey",
                table: "CustomerSales");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "CustomerSales");
        }
    }
}
