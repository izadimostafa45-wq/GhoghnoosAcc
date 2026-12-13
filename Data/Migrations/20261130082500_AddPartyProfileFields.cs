using GhoghnoosAcc.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GhoghnoosAcc.Data.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261130082500_AddPartyProfileFields")]
public sealed class AddPartyProfileFields : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "PartyGroup", table: "Parties", type: "character varying(100)", maxLength: 100, nullable: true);
        migrationBuilder.AddColumn<string>(name: "NationalId", table: "Parties", type: "character varying(20)", maxLength: 20, nullable: true);
        migrationBuilder.AddColumn<string>(name: "EconomicCode", table: "Parties", type: "character varying(30)", maxLength: 30, nullable: true);
        migrationBuilder.AddColumn<string>(name: "RegistrationNumber", table: "Parties", type: "character varying(30)", maxLength: 30, nullable: true);
        migrationBuilder.AddColumn<bool>(name: "WantsOfficialInvoice", table: "Parties", type: "boolean", nullable: false, defaultValue: false);
        migrationBuilder.AddColumn<string>(name: "ManagerFirstName", table: "Parties", type: "character varying(100)", maxLength: 100, nullable: true);
        migrationBuilder.AddColumn<string>(name: "ManagerLastName", table: "Parties", type: "character varying(100)", maxLength: 100, nullable: true);
        migrationBuilder.AddColumn<string>(name: "ManagerMobile", table: "Parties", type: "character varying(30)", maxLength: 30, nullable: true);
        migrationBuilder.AddColumn<string>(name: "ManagerEmail", table: "Parties", type: "character varying(256)", maxLength: 256, nullable: true);
        migrationBuilder.AddColumn<string>(name: "PostalCode", table: "Parties", type: "character varying(20)", maxLength: 20, nullable: true);
        migrationBuilder.AddColumn<string>(name: "Fax", table: "Parties", type: "character varying(30)", maxLength: 30, nullable: true);
        migrationBuilder.AddColumn<string>(name: "Website", table: "Parties", type: "character varying(200)", maxLength: 200, nullable: true);
        migrationBuilder.AddColumn<string>(name: "Email", table: "Parties", type: "character varying(256)", maxLength: 256, nullable: true);
        migrationBuilder.AddColumn<string>(name: "Notes", table: "Parties", type: "character varying(2000)", maxLength: 2000, nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "PartyGroup", table: "Parties");
        migrationBuilder.DropColumn(name: "NationalId", table: "Parties");
        migrationBuilder.DropColumn(name: "EconomicCode", table: "Parties");
        migrationBuilder.DropColumn(name: "RegistrationNumber", table: "Parties");
        migrationBuilder.DropColumn(name: "WantsOfficialInvoice", table: "Parties");
        migrationBuilder.DropColumn(name: "ManagerFirstName", table: "Parties");
        migrationBuilder.DropColumn(name: "ManagerLastName", table: "Parties");
        migrationBuilder.DropColumn(name: "ManagerMobile", table: "Parties");
        migrationBuilder.DropColumn(name: "ManagerEmail", table: "Parties");
        migrationBuilder.DropColumn(name: "PostalCode", table: "Parties");
        migrationBuilder.DropColumn(name: "Fax", table: "Parties");
        migrationBuilder.DropColumn(name: "Website", table: "Parties");
        migrationBuilder.DropColumn(name: "Email", table: "Parties");
        migrationBuilder.DropColumn(name: "Notes", table: "Parties");
    }
}