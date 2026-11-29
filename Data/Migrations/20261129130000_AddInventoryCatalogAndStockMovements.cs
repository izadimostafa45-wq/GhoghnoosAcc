using GhoghnoosAcc.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GhoghnoosAcc.Data.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261129130000_AddInventoryCatalogAndStockMovements")]
public sealed class AddInventoryCatalogAndStockMovements : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "StockItems",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false).Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                Code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Unit = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Barcode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Category = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                PurchasePrice = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                SalePrice = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                MinimumStock = table.Column<decimal>(type: "numeric(18,3)", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StockItems", x => x.Id);
                table.UniqueConstraint("AK_StockItems_TenantId_Id", x => new { x.TenantId, x.Id });
                table.ForeignKey("FK_StockItems_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StockMovements",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false).Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                StockItemId = table.Column<int>(type: "integer", nullable: false),
                Kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                QuantityChange = table.Column<decimal>(type: "numeric(18,3)", nullable: false),
                InvoiceId = table.Column<int>(type: "integer", nullable: true),
                InvoiceLineId = table.Column<int>(type: "integer", nullable: true),
                Reference = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                Notes = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StockMovements", x => x.Id);
                table.ForeignKey("FK_StockMovements_StockItems_TenantId_StockItemId", x => new { x.TenantId, x.StockItemId }, "StockItems", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_StockMovements_Invoices_TenantId_InvoiceId", x => new { x.TenantId, x.InvoiceId }, "Invoices", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_StockMovements_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.AddColumn<int>(
            name: "StockItemId",
            table: "InvoiceLines",
            type: "integer",
            nullable: true);

        migrationBuilder.CreateIndex(name: "IX_StockItems_TenantId_Code", table: "StockItems", columns: new[] { "TenantId", "Code" }, unique: true);
        migrationBuilder.CreateIndex(name: "IX_StockItems_TenantId_Barcode", table: "StockItems", columns: new[] { "TenantId", "Barcode" });
        migrationBuilder.CreateIndex(name: "IX_StockMovements_TenantId_StockItemId_CreatedAtUtc", table: "StockMovements", columns: new[] { "TenantId", "StockItemId", "CreatedAtUtc" });
        migrationBuilder.CreateIndex(name: "IX_StockMovements_TenantId_InvoiceId", table: "StockMovements", columns: new[] { "TenantId", "InvoiceId" });
        migrationBuilder.CreateIndex(name: "IX_InvoiceLines_TenantId_StockItemId", table: "InvoiceLines", columns: new[] { "TenantId", "StockItemId" });
        migrationBuilder.AddForeignKey(name: "FK_InvoiceLines_StockItems_TenantId_StockItemId", table: "InvoiceLines", columns: new[] { "TenantId", "StockItemId" }, principalTable: "StockItems", principalColumns: new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(name: "FK_InvoiceLines_StockItems_TenantId_StockItemId", table: "InvoiceLines");
        migrationBuilder.DropTable(name: "StockMovements");
        migrationBuilder.DropTable(name: "StockItems");
        migrationBuilder.DropColumn(name: "StockItemId", table: "InvoiceLines");
    }
}
