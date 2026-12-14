using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TaskDash.Infrastructure.Data;

#nullable disable

namespace TaskDash.Infrastructure.Migrations;

[DbContext(typeof(TaskDashDbContext))]
[Migration("20261213120000_M5SecurityAndReliability")]
public partial class M5SecurityAndReliability : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "CustomBackupFolder",
            table: "AppSettings",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "EncryptDatabaseAtRest",
            table: "AppSettings",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "CustomBackupFolder",
            table: "AppSettings");

        migrationBuilder.DropColumn(
            name: "EncryptDatabaseAtRest",
            table: "AppSettings");
    }
}
