using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Translation.Domain.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LangLab.Translation.Infrastructure.Persistence;

public sealed class TranslationDbContextFactory : IDesignTimeDbContextFactory<TranslationDbContext>
{
    public TranslationDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? DatabaseConfiguration.DesignTimeConnectionString;

        var optionsBuilder = new DbContextOptionsBuilder<TranslationDbContext>();
        optionsBuilder.UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(TranslationSchema.MigrationsHistoryTable, TranslationSchema.Name));

        return new TranslationDbContext(optionsBuilder.Options);
    }
}
