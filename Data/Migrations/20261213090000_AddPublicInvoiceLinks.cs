using GhoghnoosAcc.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GhoghnoosAcc.Data.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261213090000_AddPublicInvoiceLinks")]
public sealed class AddPublicInvoiceLinks : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PublicInvoiceLinks",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Code = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                InvoiceId = table.Column<int>(type: "integer", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                RevokedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table => { table.PrimaryKey("PK_PublicInvoiceLinks", x => x.Id); });

        migrationBuilder.CreateIndex(
            name: "IX_PublicInvoiceLinks_Code",
            table: "PublicInvoiceLinks",
            column: "Code",
            unique: true);
        migrationBuilder.CreateIndex(
            name: "IX_PublicInvoiceLinks_TenantId_InvoiceId",
            table: "PublicInvoiceLinks",
            columns: new[] { "TenantId", "InvoiceId" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "PublicInvoiceLinks");
    }
}
