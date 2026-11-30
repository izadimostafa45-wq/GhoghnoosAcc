using GhoghnoosAcc.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GhoghnoosAcc.Data.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261130130000_AddTenantCompanyProfile")]
public sealed class AddTenantCompanyProfile : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(name: "IsOfficialInvoices", table: "Tenants", type: "boolean", nullable: false, defaultValue: false);
        migrationBuilder.AddColumn<string>(
            name: "EconomicCode", table: "Tenants",
            type: "character varying(30)", maxLength: 30, nullable: true);
        migrationBuilder.AddColumn<string>(
            name: "NationalId", table: "Tenants",
            type: "character varying(20)", maxLength: 20, nullable: true);
        migrationBuilder.AddColumn<string>(
            name: "Address", table: "Tenants",
            type: "character varying(300)", maxLength: 300, nullable: true);
        migrationBuilder.AddColumn<string>(
            name: "LogoDataUrl", table: "Tenants",
            type: "text", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "IsOfficialInvoices", table: "Tenants");
        migrationBuilder.DropColumn(name: "EconomicCode", table: "Tenants");
        migrationBuilder.DropColumn(name: "NationalId", table: "Tenants");
        migrationBuilder.DropColumn(name: "Address", table: "Tenants");
        migrationBuilder.DropColumn(name: "LogoDataUrl", table: "Tenants");
    }
}
