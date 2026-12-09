using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LangLab.Identity.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206105219_AddWave6ScopedRolesAndSessionMetadata : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "DeviceSummary",
            schema: "identity",
            table: "RefreshSessions",
            type: "nvarchar(160)",
            maxLength: 160,
            nullable: false,
            defaultValue: "Web browser");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "LastActiveAtUtc",
            schema: "identity",
            table: "RefreshSessions",
            type: "datetimeoffset",
            nullable: false,
            defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

        migrationBuilder.AddColumn<string>(
            name: "MaskedIp",
            schema: "identity",
            table: "RefreshSessions",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.InsertData(
            schema: "identity",
            table: "Roles",
            columns: new[] { "Id", "Code", "Name" },
            values: new object[,]
            {
                { new Guid("01960000-0000-7000-8000-000000000003"), "Editor", "Content Editor" },
                { new Guid("01960000-0000-7000-8000-000000000004"), "Reviewer", "Content Reviewer" },
                { new Guid("01960000-0000-7000-8000-000000000005"), "Publisher", "Content Publisher" },
                { new Guid("01960000-0000-7000-8000-000000000006"), "Support", "Customer Support" }
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DeleteData(
            schema: "identity",
            table: "Roles",
            keyColumn: "Id",
            keyValue: new Guid("01960000-0000-7000-8000-000000000003"));

        migrationBuilder.DeleteData(
            schema: "identity",
            table: "Roles",
            keyColumn: "Id",
            keyValue: new Guid("01960000-0000-7000-8000-000000000004"));

        migrationBuilder.DeleteData(
            schema: "identity",
            table: "Roles",
            keyColumn: "Id",
            keyValue: new Guid("01960000-0000-7000-8000-000000000005"));

        migrationBuilder.DeleteData(
            schema: "identity",
            table: "Roles",
            keyColumn: "Id",
            keyValue: new Guid("01960000-0000-7000-8000-000000000006"));

        migrationBuilder.DropColumn(
            name: "DeviceSummary",
            schema: "identity",
            table: "RefreshSessions");

        migrationBuilder.DropColumn(
            name: "LastActiveAtUtc",
            schema: "identity",
            table: "RefreshSessions");

        migrationBuilder.DropColumn(
            name: "MaskedIp",
            schema: "identity",
            table: "RefreshSessions");
    }
}
