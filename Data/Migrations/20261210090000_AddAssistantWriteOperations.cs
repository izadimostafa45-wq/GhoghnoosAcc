using GhoghnoosAcc.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GhoghnoosAcc.Data.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261210090000_AddAssistantWriteOperations")]
public sealed class AddAssistantWriteOperations : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AssistantWriteOperations",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                IdempotencyKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                PayloadSha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                OperationType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                InvoiceId = table.Column<int>(type: "integer", nullable: true),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssistantWriteOperations", x => x.Id);
                table.ForeignKey(
                    name: "FK_AssistantWriteOperations_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AssistantWriteOperations_Invoices_TenantId_InvoiceId",
                    columns: x => new { x.TenantId, x.InvoiceId },
                    principalTable: "Invoices",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AssistantWriteOperations_TenantId_CreatedAtUtc",
            table: "AssistantWriteOperations",
            columns: new[] { "TenantId", "CreatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_AssistantWriteOperations_TenantId_InvoiceId",
            table: "AssistantWriteOperations",
            columns: new[] { "TenantId", "InvoiceId" });

        migrationBuilder.CreateIndex(
            name: "IX_AssistantWriteOperations_TenantId_UserId_IdempotencyKey",
            table: "AssistantWriteOperations",
            columns: new[] { "TenantId", "UserId", "IdempotencyKey" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "AssistantWriteOperations");
    }
}
