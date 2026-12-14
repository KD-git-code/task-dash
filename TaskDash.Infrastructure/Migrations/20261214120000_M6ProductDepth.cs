using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TaskDash.Infrastructure.Data;

#nullable disable

namespace TaskDash.Infrastructure.Migrations;

[DbContext(typeof(TaskDashDbContext))]
[Migration("20261214120000_M6ProductDepth")]
public partial class M6ProductDepth : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "CarryIncompleteDailyToToday",
            table: "AppSettings",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<bool>(
            name: "StartWithWindows",
            table: "AppSettings",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<bool>(
            name: "KeepRunningInTrayOnClose",
            table: "AppSettings",
            type: "INTEGER",
            nullable: false,
            defaultValue: true);

        migrationBuilder.AddColumn<bool>(
            name: "HasCompletedOnboarding",
            table: "AppSettings",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateIndex(
            name: "IX_TaskInstances_ScheduledDate_Status",
            table: "TaskInstances",
            columns: new[] { "ScheduledDate", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_Tasks_IsArchived_CreatedAt",
            table: "Tasks",
            columns: new[] { "IsArchived", "CreatedAt" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_TaskInstances_ScheduledDate_Status", table: "TaskInstances");
        migrationBuilder.DropIndex(name: "IX_Tasks_IsArchived_CreatedAt", table: "Tasks");
        migrationBuilder.DropColumn(name: "CarryIncompleteDailyToToday", table: "AppSettings");
        migrationBuilder.DropColumn(name: "StartWithWindows", table: "AppSettings");
        migrationBuilder.DropColumn(name: "KeepRunningInTrayOnClose", table: "AppSettings");
        migrationBuilder.DropColumn(name: "HasCompletedOnboarding", table: "AppSettings");
    }
}
