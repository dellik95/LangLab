using LangLab.BuildingBlocks.Infrastructure.Persistence.Configurations;

namespace LangLab.Speech.Infrastructure.Persistence.Configurations;

internal sealed class SpeechGenerationConfiguration() : PendingGenerationConfiguration("PendingSpeechGenerations");
