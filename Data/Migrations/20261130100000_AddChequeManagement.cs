using GhoghnoosAcc.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GhoghnoosAcc.Data.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261130100000_AddChequeManagement")]
public sealed class AddChequeManagement : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ChequeRecords",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer").Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                Number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Direction = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                IssueDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                DueDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                PartyId = table.Column<int>(type: "integer", nullable: false),
                BankAccountId = table.Column<int>(type: "integer", nullable: true),
                BankName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                BranchName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                SerialNumber = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                SayadId = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                AccountHolder = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                Notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                InvoiceId = table.Column<int>(type: "integer", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChequeRecords", x => x.Id);
                table.UniqueConstraint("AK_ChequeRecords_TenantId_Id", x => new { x.TenantId, x.Id });
                table.ForeignKey("FK_ChequeRecords_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_ChequeRecords_Parties_TenantId_PartyId", x => new { x.TenantId, x.PartyId }, "Parties", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_ChequeRecords_Accounts_TenantId_BankAccountId", x => new { x.TenantId, x.BankAccountId }, "Accounts", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_ChequeRecords_Invoices_TenantId_InvoiceId", x => new { x.TenantId, x.InvoiceId }, "Invoices", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex("IX_ChequeRecords_TenantId_Number", "ChequeRecords", new[] { "TenantId", "Number" }, unique: true);
        migrationBuilder.CreateIndex("IX_ChequeRecords_TenantId_DueDate_Status", "ChequeRecords", new[] { "TenantId", "DueDate", "Status" });
        migrationBuilder.CreateIndex("IX_ChequeRecords_TenantId_PartyId", "ChequeRecords", new[] { "TenantId", "PartyId" });
        migrationBuilder.CreateIndex("IX_ChequeRecords_TenantId_BankAccountId", "ChequeRecords", new[] { "TenantId", "BankAccountId" });
        migrationBuilder.CreateIndex("IX_ChequeRecords_TenantId_InvoiceId", "ChequeRecords", new[] { "TenantId", "InvoiceId" });

        migrationBuilder.CreateTable(
            name: "ChequeStatusHistories",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint").Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                ChequeRecordId = table.Column<int>(type: "integer", nullable: false),
                FromStatus = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                ToStatus = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                ChangedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Reason = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ChequeStatusHistories", x => x.Id);
                table.ForeignKey("FK_ChequeStatusHistories_Tenants_TenantId", x => x.TenantId, "Tenants", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_ChequeStatusHistories_ChequeRecords_TenantId_ChequeRecordId", x => new { x.TenantId, x.ChequeRecordId }, "ChequeRecords", new[] { "TenantId", "Id" }, onDelete: ReferentialAction.Cascade);
            });
        migrationBuilder.CreateIndex("IX_ChequeStatusHistories_TenantId_ChequeRecordId_ChangedAtUtc", "ChequeStatusHistories", new[] { "TenantId", "ChequeRecordId", "ChangedAtUtc" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "ChequeStatusHistories");
        migrationBuilder.DropTable(name: "ChequeRecords");
    }
}