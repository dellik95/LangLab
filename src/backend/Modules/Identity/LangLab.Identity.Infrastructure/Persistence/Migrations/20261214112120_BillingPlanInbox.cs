using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LangLab.Identity.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214112120_BillingPlanInbox : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "BillingPlanRevision",
            schema: "identity",
            table: "Users",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM [identity].[Users] WHERE [BillingPlanRevision] > 0)
                THROW 51004, 'Preserve applied billing revisions. Roll back the application only.', 1;
            """);

        migrationBuilder.DropColumn(
            name: "BillingPlanRevision",
            schema: "identity",
            table: "Users");
    }
}
