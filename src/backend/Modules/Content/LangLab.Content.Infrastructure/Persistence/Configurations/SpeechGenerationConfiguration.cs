using LangLab.BuildingBlocks.Infrastructure.Persistence.Configurations;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class SpeechGenerationConfiguration() : PendingGenerationConfiguration("PendingSpeechGenerations");
