using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace NidusVision.Data.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261204130000_AddPersonDetectionModel")]
public sealed class AddPersonDetectionModel : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<string>("PersonDetectionModel", "AppSettings", "TEXT", nullable: true);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn("PersonDetectionModel", "AppSettings");
}
