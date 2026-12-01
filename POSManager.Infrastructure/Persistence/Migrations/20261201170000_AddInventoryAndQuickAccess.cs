using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using POSManager.Infrastructure.Persistence;

#nullable disable

namespace POSManager.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261201170000_AddInventoryAndQuickAccess")]
public partial class AddInventoryAndQuickAccess : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IsQuickAccess",
            table: "Products",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "StockMovements",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                ProductId = table.Column<int>(type: "INTEGER", nullable: false),
                Type = table.Column<int>(type: "INTEGER", nullable: false),
                QuantityChange = table.Column<int>(type: "INTEGER", nullable: false),
                PreviousQuantity = table.Column<int>(type: "INTEGER", nullable: false),
                NewQuantity = table.Column<int>(type: "INTEGER", nullable: false),
                Note = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StockMovements", x => x.Id);
                table.CheckConstraint("CK_StockMovement_QuantityChange", "\"QuantityChange\" <> 0");
                table.CheckConstraint("CK_StockMovement_PreviousQuantity", "\"PreviousQuantity\" >= 0");
                table.CheckConstraint("CK_StockMovement_NewQuantity", "\"NewQuantity\" >= 0");
                table.ForeignKey(
                    name: "FK_StockMovements_Products_ProductId",
                    column: x => x.ProductId,
                    principalTable: "Products",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_ProductId",
            table: "StockMovements",
            column: "ProductId");

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_CreatedAt",
            table: "StockMovements",
            column: "CreatedAt");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "StockMovements");
        migrationBuilder.DropColumn(name: "IsQuickAccess", table: "Products");
    }
}
