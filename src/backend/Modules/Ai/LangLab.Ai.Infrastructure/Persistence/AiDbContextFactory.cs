using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class AiDbContextFactory : IDesignTimeDbContextFactory<AiDbContext>
{
    public AiDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AiDbContext>();
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? DatabaseConfiguration.DesignTimeConnectionString;

        optionsBuilder.UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(AiSchema.MigrationsHistoryTable, AiSchema.Name));

        return new AiDbContext(optionsBuilder.Options);
    }
}
