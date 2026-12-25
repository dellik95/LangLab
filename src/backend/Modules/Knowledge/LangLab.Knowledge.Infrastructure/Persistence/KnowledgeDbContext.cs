using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Infrastructure.Persistence.Configurations;
using LangLab.Knowledge.Domain.Constants;
using LangLab.Knowledge.Domain.Entities;
using LangLab.Knowledge.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Knowledge.Infrastructure.Persistence;

public sealed class KnowledgeDbContext(DbContextOptions<KnowledgeDbContext> options) : DbContext(options)
{
    public DbSet<KnowledgeChunk> KnowledgeChunks => Set<KnowledgeChunk>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(KnowledgeSchema.Name);

        modelBuilder.ApplyConfiguration(new KnowledgeChunkConfiguration());
        modelBuilder.ApplyConfiguration(new DeletionReceiptConfiguration());
        modelBuilder.ConfigureOutboxTables(KnowledgeSchema.Name);
    }
}
