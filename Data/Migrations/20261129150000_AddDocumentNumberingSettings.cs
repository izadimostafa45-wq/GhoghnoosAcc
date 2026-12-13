using GhoghnoosAcc.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GhoghnoosAcc.Data.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261129150000_AddDocumentNumberingSettings")]
public sealed class AddDocumentNumberingSettings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "SalesInvoiceStartNumber", table: "Tenants", type: "integer",
            nullable: false, defaultValue: 1001);
        migrationBuilder.AddColumn<int>(
            name: "PurchaseInvoiceStartNumber", table: "Tenants", type: "integer",
            nullable: false, defaultValue: 1001);
        migrationBuilder.AddColumn<int>(
            name: "ReceiptStartNumber", table: "Tenants", type: "integer",
            nullable: false, defaultValue: 1001);
        migrationBuilder.AddColumn<int>(
            name: "PaymentStartNumber", table: "Tenants", type: "integer",
            nullable: false, defaultValue: 1001);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "SalesInvoiceStartNumber", table: "Tenants");
        migrationBuilder.DropColumn(name: "PurchaseInvoiceStartNumber", table: "Tenants");
        migrationBuilder.DropColumn(name: "ReceiptStartNumber", table: "Tenants");
        migrationBuilder.DropColumn(name: "PaymentStartNumber", table: "Tenants");
    }
}
