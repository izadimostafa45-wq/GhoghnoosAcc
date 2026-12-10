using GhoghnoosAcc.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GhoghnoosAcc.Data.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261210100000_AddAssistantAuditEvents")]
public sealed class AddAssistantAuditEvents : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AssistantAuditEvents",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                Operation = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                ObjectType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                ObjectId = table.Column<int>(type: "integer", nullable: true),
                IdempotencyKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Outcome = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                CorrelationId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                OccurredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssistantAuditEvents", x => x.Id);
                table.ForeignKey(
                    name: "FK_AssistantAuditEvents_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AssistantAuditEvents_TenantId_OccurredAtUtc",
            table: "AssistantAuditEvents",
            columns: new[] { "TenantId", "OccurredAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_AssistantAuditEvents_TenantId_UserId_OccurredAtUtc",
            table: "AssistantAuditEvents",
            columns: new[] { "TenantId", "UserId", "OccurredAtUtc" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "AssistantAuditEvents");
    }
}
