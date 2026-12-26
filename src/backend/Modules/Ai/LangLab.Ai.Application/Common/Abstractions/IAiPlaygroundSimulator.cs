using LangLab.Ai.Contracts;

namespace LangLab.Ai.Application.Common.Abstractions;

public interface IAiPlaygroundSimulator
{
    IAiChatProvider Provider { get; }
}
