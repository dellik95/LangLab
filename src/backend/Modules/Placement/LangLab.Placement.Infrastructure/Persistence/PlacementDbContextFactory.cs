using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Placement.Domain.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LangLab.Placement.Infrastructure.Persistence;

public sealed class PlacementDbContextFactory : IDesignTimeDbContextFactory<PlacementDbContext>
{
    public PlacementDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? DatabaseConfiguration.DesignTimeConnectionString;

        var optionsBuilder = new DbContextOptionsBuilder<PlacementDbContext>();
        optionsBuilder.UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(PlacementSchema.MigrationsHistoryTable, PlacementSchema.Name));

        return new PlacementDbContext(optionsBuilder.Options);
    }
}
