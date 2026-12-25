using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Speech.Domain.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LangLab.Speech.Infrastructure.Persistence;

public sealed class SpeechDbContextFactory : IDesignTimeDbContextFactory<SpeechDbContext>
{
    public SpeechDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? DatabaseConfiguration.DesignTimeConnectionString;

        var optionsBuilder = new DbContextOptionsBuilder<SpeechDbContext>();
        optionsBuilder.UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(SpeechSchema.MigrationsHistoryTable, SpeechSchema.Name));

        return new SpeechDbContext(optionsBuilder.Options);
    }
}
