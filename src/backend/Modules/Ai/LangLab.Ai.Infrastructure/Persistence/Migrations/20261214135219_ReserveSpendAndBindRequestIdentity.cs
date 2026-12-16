using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Ai.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214135219_ReserveSpendAndBindRequestIdentity : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "RequestHash",
            schema: "ai",
            table: "UsageReservations",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "ReservedUsd",
            schema: "ai",
            table: "UsageReservations",
            type: "decimal(10,6)",
            precision: 10,
            scale: 6,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "ReservedUsd",
            schema: "ai",
            table: "AiQuotas",
            type: "decimal(10,6)",
            precision: 10,
            scale: 6,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.CreateIndex(
            name: "IX_UsageReservations_State_UpdatedAtUtc",
            schema: "ai",
            table: "UsageReservations",
            columns: new[] { "State", "UpdatedAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_UsageReservations_State_UpdatedAtUtc",
            schema: "ai",
            table: "UsageReservations");

        migrationBuilder.DropColumn(
            name: "RequestHash",
            schema: "ai",
            table: "UsageReservations");

        migrationBuilder.DropColumn(
            name: "ReservedUsd",
            schema: "ai",
            table: "UsageReservations");

        migrationBuilder.DropColumn(
            name: "ReservedUsd",
            schema: "ai",
            table: "AiQuotas");
    }
}
