using Microsoft.EntityFrameworkCore.Migrations;

namespace GhoghnoosAcc.Data.Migrations;

public sealed partial class AddDebtReminderSmsTemplate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "DebtReminderSmsTemplate",
            table: "Tenants",
            type: "character varying(2000)",
            maxLength: 2000,
            nullable: false,
            defaultValue: "مشتری گرامی {{نام_مشتری}}، مانده بدهی شما به شرکت {{نام_شرکت}} مبلغ {{مبلغ_بدهی}} تومان است. لطفاً نسبت به تسویه حساب اقدام فرمایید.");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "DebtReminderSmsTemplate", table: "Tenants");
    }
}
