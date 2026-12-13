using GhoghnoosAcc.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GhoghnoosAcc.Data.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261213220000_AddExpenseManagement")]
public sealed class AddExpenseManagement : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ExpenseCategories",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                AccountId = table.Column<int>(type: "integer", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExpenseCategories", x => x.Id);
                table.UniqueConstraint("AK_ExpenseCategories_TenantId_Id", x => new { x.TenantId, x.Id });
                table.ForeignKey("FK_ExpenseCategories_Accounts_TenantId_AccountId", x => new { x.TenantId, x.AccountId }, "Accounts", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_ExpenseCategories_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ExpenseEntries",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                Number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                CategoryId = table.Column<int>(type: "integer", nullable: false),
                CategoryNameSnapshot = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                PaidAmount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                ExpenseDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                PaymentMethod = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                CashAccountId = table.Column<int>(type: "integer", nullable: true),
                PayableAccountId = table.Column<int>(type: "integer", nullable: true),
                Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                ReferenceNumber = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                ReceiptDataUrl = table.Column<string>(type: "text", nullable: true),
                JournalEntryId = table.Column<int>(type: "integer", nullable: false),
                ReversalJournalEntryId = table.Column<int>(type: "integer", nullable: true),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                CancelledAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                CancellationReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExpenseEntries", x => x.Id);
                table.ForeignKey("FK_ExpenseEntries_Accounts_TenantId_CashAccountId", x => new { x.TenantId, x.CashAccountId }, "Accounts", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_ExpenseEntries_Accounts_TenantId_PayableAccountId", x => new { x.TenantId, x.PayableAccountId }, "Accounts", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_ExpenseEntries_ExpenseCategories_TenantId_CategoryId", x => new { x.TenantId, x.CategoryId }, "ExpenseCategories", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_ExpenseEntries_JournalEntries_TenantId_JournalEntryId", x => new { x.TenantId, x.JournalEntryId }, "JournalEntries", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_ExpenseEntries_JournalEntries_TenantId_ReversalJournalEntryId", x => new { x.TenantId, x.ReversalJournalEntryId }, "JournalEntries", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_ExpenseEntries_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(name: "IX_ExpenseCategories_TenantId_Name", table: "ExpenseCategories", columns: new[] { "TenantId", "Name" }, unique: true);
        migrationBuilder.CreateIndex(name: "IX_ExpenseCategories_TenantId_AccountId", table: "ExpenseCategories", columns: new[] { "TenantId", "AccountId" });
        migrationBuilder.CreateIndex(name: "IX_ExpenseEntries_TenantId_Number", table: "ExpenseEntries", columns: new[] { "TenantId", "Number" }, unique: true);
        migrationBuilder.CreateIndex(name: "IX_ExpenseEntries_TenantId_ExpenseDate", table: "ExpenseEntries", columns: new[] { "TenantId", "ExpenseDate" });
        migrationBuilder.CreateIndex(name: "IX_ExpenseEntries_TenantId_CategoryId", table: "ExpenseEntries", columns: new[] { "TenantId", "CategoryId" });
        migrationBuilder.CreateIndex(name: "IX_ExpenseEntries_TenantId_Status", table: "ExpenseEntries", columns: new[] { "TenantId", "Status" });
        migrationBuilder.CreateIndex(name: "IX_ExpenseEntries_TenantId_CashAccountId", table: "ExpenseEntries", columns: new[] { "TenantId", "CashAccountId" });
        migrationBuilder.CreateIndex(name: "IX_ExpenseEntries_TenantId_PayableAccountId", table: "ExpenseEntries", columns: new[] { "TenantId", "PayableAccountId" });
        migrationBuilder.CreateIndex(name: "IX_ExpenseEntries_TenantId_JournalEntryId", table: "ExpenseEntries", columns: new[] { "TenantId", "JournalEntryId" }, unique: true);
        migrationBuilder.CreateIndex(name: "IX_ExpenseEntries_TenantId_ReversalJournalEntryId", table: "ExpenseEntries", columns: new[] { "TenantId", "ReversalJournalEntryId" }, unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "ExpenseEntries");
        migrationBuilder.DropTable(name: "ExpenseCategories");
    }
}
