using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace LangLab.Ai.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AiDbContext))]
[Migration("20261208190000_KnowledgeFullText")]
public sealed class KnowledgeFullText : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        IF FULLTEXTSERVICEPROPERTY('IsFullTextInstalled') = 1
        BEGIN
            IF NOT EXISTS (SELECT 1 FROM sys.fulltext_catalogs WHERE name = 'LangLabKnowledge')
                EXEC('CREATE FULLTEXT CATALOG LangLabKnowledge');
            IF NOT EXISTS (SELECT 1 FROM sys.fulltext_indexes WHERE object_id = OBJECT_ID('ai.KnowledgeChunks'))
                EXEC('CREATE FULLTEXT INDEX ON ai.KnowledgeChunks (Title LANGUAGE 0, ContentText LANGUAGE 0)
                      KEY INDEX PK_KnowledgeChunks ON LangLabKnowledge WITH CHANGE_TRACKING AUTO, STOPLIST = OFF');
        END
        """, suppressTransaction: true);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        IF EXISTS (SELECT 1 FROM sys.fulltext_indexes WHERE object_id = OBJECT_ID('ai.KnowledgeChunks'))
            EXEC('DROP FULLTEXT INDEX ON ai.KnowledgeChunks');
        IF EXISTS (SELECT 1 FROM sys.fulltext_catalogs WHERE name = 'LangLabKnowledge')
            EXEC('DROP FULLTEXT CATALOG LangLabKnowledge');
        """, suppressTransaction: true);
}
