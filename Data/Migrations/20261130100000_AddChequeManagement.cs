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
        migrationBuilder.AddColumn<string>(
            name: "PaymentMethod", table: "PaymentTransactions",
            type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Cash");
        migrationBuilder.AddColumn<string>(name: "BankName", table: "PaymentTransactions", type: "character varying(120)", maxLength: 120, nullable: true);
        migrationBuilder.AddColumn<string>(name: "TerminalNumber", table: "PaymentTransactions", type: "character varying(80)", maxLength: 80, nullable: true);
        migrationBuilder.AddColumn<string>(name: "ReferenceNumber", table: "PaymentTransactions", type: "character varying(120)", maxLength: 120, nullable: true);
        migrationBuilder.AddColumn<string>(name: "TransferTrackingNumber", table: "PaymentTransactions", type: "character varying(120)", maxLength: 120, nullable: true);
        migrationBuilder.AddColumn<int>(name: "ChequeRecordId", table: "PaymentTransactions", type: "integer", nullable: true);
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
        migrationBuilder.AddForeignKey(
            name: "FK_PaymentTransactions_ChequeRecords_TenantId_ChequeRecordId",
            table: "PaymentTransactions",
            columns: new[] { "TenantId", "ChequeRecordId" },
            principalTable: "ChequeRecords",
            principalColumns: new[] { "TenantId", "Id" },
            onDelete: ReferentialAction.Restrict);
        migrationBuilder.CreateIndex("IX_PaymentTransactions_TenantId_ChequeRecordId", "PaymentTransactions", new[] { "TenantId", "ChequeRecordId" });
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
        migrationBuilder.DropForeignKey(name: "FK_PaymentTransactions_ChequeRecords_TenantId_ChequeRecordId", table: "PaymentTransactions");
        migrationBuilder.DropIndex(name: "IX_PaymentTransactions_TenantId_ChequeRecordId", table: "PaymentTransactions");
        migrationBuilder.DropColumn(name: "PaymentMethod", table: "PaymentTransactions");
        migrationBuilder.DropColumn(name: "BankName", table: "PaymentTransactions");
        migrationBuilder.DropColumn(name: "TerminalNumber", table: "PaymentTransactions");
        migrationBuilder.DropColumn(name: "ReferenceNumber", table: "PaymentTransactions");
        migrationBuilder.DropColumn(name: "TransferTrackingNumber", table: "PaymentTransactions");
        migrationBuilder.DropColumn(name: "ChequeRecordId", table: "PaymentTransactions");
        migrationBuilder.DropTable(name: "ChequeStatusHistories");
        migrationBuilder.DropTable(name: "ChequeRecords");
    }
}