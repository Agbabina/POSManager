using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using POSManager.Infrastructure.Persistence;

#nullable disable

namespace POSManager.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261201150000_AddSales")]
public partial class AddSales : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Sales",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                ReceiptNumber = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                SoldAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                Subtotal = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                DiscountAmount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                TotalAmount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                AmountPaid = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                Change = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Sales", x => x.Id);
                table.CheckConstraint("CK_Sale_Subtotal", "\"Subtotal\" >= 0");
                table.CheckConstraint("CK_Sale_Discount", "\"DiscountAmount\" >= 0");
                table.CheckConstraint("CK_Sale_Total", "\"TotalAmount\" >= 0");
                table.CheckConstraint("CK_Sale_AmountPaid", "\"AmountPaid\" >= 0");
                table.CheckConstraint("CK_Sale_Change", "\"Change\" >= 0");
            });

        migrationBuilder.CreateTable(
            name: "SaleItems",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                SaleId = table.Column<int>(type: "INTEGER", nullable: false),
                ProductId = table.Column<int>(type: "INTEGER", nullable: false),
                ProductName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                Barcode = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                Quantity = table.Column<int>(type: "INTEGER", nullable: false),
                UnitPrice = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                UnitCost = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                LineTotal = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SaleItems", x => x.Id);
                table.CheckConstraint("CK_SaleItem_Quantity", "\"Quantity\" > 0");
                table.CheckConstraint("CK_SaleItem_UnitPrice", "\"UnitPrice\" >= 0");
                table.CheckConstraint("CK_SaleItem_UnitCost", "\"UnitCost\" >= 0");
                table.CheckConstraint("CK_SaleItem_LineTotal", "\"LineTotal\" >= 0");
                table.ForeignKey("FK_SaleItems_Sales_SaleId", x => x.SaleId,
                    "Sales", "Id", onDelete: ReferentialAction.Cascade);
                table.ForeignKey("FK_SaleItems_Products_ProductId", x => x.ProductId,
                    "Products", "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Payments",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                SaleId = table.Column<int>(type: "INTEGER", nullable: false),
                Method = table.Column<int>(type: "INTEGER", nullable: false),
                Amount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                Reference = table.Column<string>(type: "TEXT", maxLength: 150, nullable: true),
                PaidAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Payments", x => x.Id);
                table.CheckConstraint("CK_Payment_Amount", "\"Amount\" > 0");
                table.ForeignKey("FK_Payments_Sales_SaleId", x => x.SaleId,
                    "Sales", "Id", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Sales_ReceiptNumber", table: "Sales", column: "ReceiptNumber", unique: true);
        migrationBuilder.CreateIndex(
            name: "IX_Sales_SoldAt", table: "Sales", column: "SoldAt");
        migrationBuilder.CreateIndex(
            name: "IX_SaleItems_SaleId", table: "SaleItems", column: "SaleId");
        migrationBuilder.CreateIndex(
            name: "IX_SaleItems_ProductId", table: "SaleItems", column: "ProductId");
        migrationBuilder.CreateIndex(
            name: "IX_Payments_SaleId", table: "Payments", column: "SaleId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "Payments");
        migrationBuilder.DropTable(name: "SaleItems");
        migrationBuilder.DropTable(name: "Sales");
    }
}
