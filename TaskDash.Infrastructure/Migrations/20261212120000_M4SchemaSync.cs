using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TaskDash.Infrastructure.Data;

#nullable disable

namespace TaskDash.Infrastructure.Migrations;

/// <summary>
/// Brings the database from InitialCreate up to the full M3/M4 model.
/// Additive only; safe on empty DBs. Existing installs that already applied
/// ad-hoc ALTERs may need a one-time delete of taskdash.db (acceptable for M4).
/// </summary>
[DbContext(typeof(TaskDashDbContext))]
[Migration("20261212120000_M4SchemaSync")]
public partial class M4SchemaSync : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "EstimatedMinutes",
            table: "Tasks",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ActualMinutes",
            table: "TaskInstances",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "MonthlyMode",
            table: "RecurrenceRules",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "Weekday",
            table: "RecurrenceRules",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "LastTriggeredAt",
            table: "Reminders",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "SnoozeUntil",
            table: "Reminders",
            type: "TEXT",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "TaskDependencies",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                DependentTaskId = table.Column<Guid>(type: "TEXT", nullable: false),
                PrerequisiteTaskId = table.Column<Guid>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TaskDependencies", x => x.Id);
                table.ForeignKey(
                    name: "FK_TaskDependencies_Tasks_DependentTaskId",
                    column: x => x.DependentTaskId,
                    principalTable: "Tasks",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TaskDependencies_Tasks_PrerequisiteTaskId",
                    column: x => x.PrerequisiteTaskId,
                    principalTable: "Tasks",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_TaskDependencies_DependentTaskId_PrerequisiteTaskId",
            table: "TaskDependencies",
            columns: new[] { "DependentTaskId", "PrerequisiteTaskId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TaskDependencies_PrerequisiteTaskId",
            table: "TaskDependencies",
            column: "PrerequisiteTaskId");

        migrationBuilder.CreateTable(
            name: "AppSettings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                NotificationsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                QuietHoursEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                QuietHoursStartMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                QuietHoursEndMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                AutoBackupEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                AutoBackupRetainCount = table.Column<int>(type: "INTEGER", nullable: false),
                LastAutoBackupAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                ThemeId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                CalendarExpandRecurring = table.Column<bool>(type: "INTEGER", nullable: false),
                UiDensity = table.Column<string>(type: "TEXT", nullable: false),
                UseMicaBackdrop = table.Column<bool>(type: "INTEGER", nullable: false),
                AnimationsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                PageTransitionMs = table.Column<int>(type: "INTEGER", nullable: false),
                UiScalePercent = table.Column<int>(type: "INTEGER", nullable: false),
                ToastPosition = table.Column<string>(type: "TEXT", nullable: false),
                LastView = table.Column<string>(type: "TEXT", nullable: false),
                WindowWidth = table.Column<double>(type: "REAL", nullable: false),
                WindowHeight = table.Column<double>(type: "REAL", nullable: false),
                WindowLeft = table.Column<double>(type: "REAL", nullable: false),
                WindowTop = table.Column<double>(type: "REAL", nullable: false),
                WindowMaximized = table.Column<bool>(type: "INTEGER", nullable: false),
                TasksFilterJson = table.Column<string>(type: "TEXT", nullable: true),
                RestoreHotkey = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AppSettings", x => x.Id);
            });

        migrationBuilder.InsertData(
            table: "AppSettings",
            columns: new[]
            {
                "Id", "NotificationsEnabled", "QuietHoursEnabled", "QuietHoursStartMinutes", "QuietHoursEndMinutes",
                "AutoBackupEnabled", "AutoBackupRetainCount", "LastAutoBackupAt", "ThemeId", "CalendarExpandRecurring",
                "UiDensity", "UseMicaBackdrop", "AnimationsEnabled", "PageTransitionMs", "UiScalePercent",
                "ToastPosition", "LastView", "WindowWidth", "WindowHeight", "WindowLeft", "WindowTop",
                "WindowMaximized", "TasksFilterJson", "RestoreHotkey"
            },
            columnTypes: new[]
            {
                "TEXT", "INTEGER", "INTEGER", "INTEGER", "INTEGER",
                "INTEGER", "INTEGER", "TEXT", "TEXT", "INTEGER",
                "TEXT", "INTEGER", "INTEGER", "INTEGER", "INTEGER",
                "TEXT", "TEXT", "REAL", "REAL", "REAL", "REAL",
                "INTEGER", "TEXT", "TEXT"
            },
            values: new object[]
            {
                new Guid("00000000-0000-0000-0000-000000000001"),
                true, false, 1320, 420,
                true, 3, null, "midnight-indigo", false,
                "comfortable", true, true, 160, 100,
                "bottom-right", "Today", 1180.0, 720.0, 0.0, 0.0,
                false, null, "Ctrl+Shift+T"
            });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "AppSettings");
        migrationBuilder.DropTable(name: "TaskDependencies");
        migrationBuilder.DropColumn(name: "EstimatedMinutes", table: "Tasks");
        migrationBuilder.DropColumn(name: "ActualMinutes", table: "TaskInstances");
        migrationBuilder.DropColumn(name: "MonthlyMode", table: "RecurrenceRules");
        migrationBuilder.DropColumn(name: "Weekday", table: "RecurrenceRules");
        migrationBuilder.DropColumn(name: "LastTriggeredAt", table: "Reminders");
        migrationBuilder.DropColumn(name: "SnoozeUntil", table: "Reminders");
    }
}
