using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Knowledge.Domain.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LangLab.Knowledge.Infrastructure.Persistence;

public sealed class KnowledgeDbContextFactory : IDesignTimeDbContextFactory<KnowledgeDbContext>
{
    public KnowledgeDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? DatabaseConfiguration.DesignTimeConnectionString;

        var optionsBuilder = new DbContextOptionsBuilder<KnowledgeDbContext>();
        optionsBuilder.UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(KnowledgeSchema.MigrationsHistoryTable, KnowledgeSchema.Name));

        return new KnowledgeDbContext(optionsBuilder.Options);
    }
}
