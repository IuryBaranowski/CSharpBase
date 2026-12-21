using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Repository.Migrations;

/// <inheritdoc />
public partial class _20261218170649_AddEntityAudit : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "CreatedAt",
            table: "Users",
            type: "timestamp with time zone",
            nullable: false,
            defaultValueSql: "CURRENT_TIMESTAMP");

        migrationBuilder.AddColumn<string>(
            name: "CreatedBy",
            table: "Users",
            type: "text",
            nullable: false,
            defaultValue: "migration");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "DeletedAt",
            table: "Users",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "UpdatedAt",
            table: "Users",
            type: "timestamp with time zone",
            nullable: false,
            defaultValueSql: "CURRENT_TIMESTAMP");

        migrationBuilder.AddColumn<string>(
            name: "UpdatedBy",
            table: "Users",
            type: "text",
            nullable: false,
            defaultValue: "migration");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "CreatedAt",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "CreatedBy",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "DeletedAt",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "UpdatedAt",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "UpdatedBy",
            table: "Users");
    }
}
