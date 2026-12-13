using LangLab.BuildingBlocks.Domain.Helpers;
using LangLab.Content.Contracts;
using Microsoft.Extensions.Options;

namespace LangLab.Content.Application.Speech;

public enum SpeechProviderKind
{
    Disabled = 0,
    OpenAiCompatible = 1,
    AzureSpeech = 2
}
