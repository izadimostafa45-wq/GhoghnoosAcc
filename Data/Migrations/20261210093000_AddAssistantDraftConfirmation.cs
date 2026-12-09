using GhoghnoosAcc.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GhoghnoosAcc.Data.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261210093000_AddAssistantDraftConfirmation")]
public sealed class AddAssistantDraftConfirmation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "ConfirmationExpiresAtUtc",
            table: "AssistantWriteOperations",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ConfirmationIdempotencyKey",
            table: "AssistantWriteOperations",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "ConfirmedAtUtc",
            table: "AssistantWriteOperations",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ConfirmationTokenSha256",
            table: "AssistantWriteOperations",
            type: "character varying(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_AssistantWriteOperations_TenantId_UserId_ConfirmationIdempotencyKey",
            table: "AssistantWriteOperations",
            columns: new[] { "TenantId", "UserId", "ConfirmationIdempotencyKey" },
            unique: true,
            filter: "\"ConfirmationIdempotencyKey\" IS NOT NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_AssistantWriteOperations_TenantId_UserId_ConfirmationIdempotencyKey",
            table: "AssistantWriteOperations");

        migrationBuilder.DropColumn(name: "ConfirmationExpiresAtUtc", table: "AssistantWriteOperations");
        migrationBuilder.DropColumn(name: "ConfirmationIdempotencyKey", table: "AssistantWriteOperations");
        migrationBuilder.DropColumn(name: "ConfirmedAtUtc", table: "AssistantWriteOperations");
        migrationBuilder.DropColumn(name: "ConfirmationTokenSha256", table: "AssistantWriteOperations");
    }
}
