using LangLab.BuildingBlocks.Infrastructure.Persistence.Configurations;

namespace LangLab.Translation.Infrastructure.Persistence.Configurations;

internal sealed class TranslationGenerationConfiguration() : PendingGenerationConfiguration("PendingTranslationGenerations");
