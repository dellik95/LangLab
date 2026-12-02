using LangLab.Content.Application.Exercises;
using LangLab.Content.Contracts;

namespace LangLab.Content.Infrastructure.Exercises;

public sealed class PrivatePracticeSessionLauncher(PracticeSessionHandler practiceSessionHandler)
    : IPrivatePracticeSessionLauncher
{
    public Task<Guid> StartPrivateSessionAsync(
        StartPrivatePracticeSessionCommand command,
        CancellationToken cancellationToken = default) =>
        practiceSessionHandler.CreatePrivateSessionFromSpecsAsync(
            command.UserId,
            command.TargetLanguage,
            command.Mode,
            command.Items,
            cancellationToken);
}
