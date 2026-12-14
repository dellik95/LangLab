namespace LangLab.Api.Configuration;

/// <summary>
/// Loads non-empty Docker secret files from a mounted directory (default: /run/secrets)
/// into ASP.NET Core configuration, translating "__" into ":" and trimming trailing newlines.
/// Empty placeholder files are skipped so they never blank out environment defaults.
/// </summary>
public static class DockerSecretsConfigurationExtensions
{
    public const string DefaultSecretsDirectory = "/run/secrets";

    public static IConfigurationBuilder AddDockerSecrets(
        this IConfigurationBuilder builder,
        string directoryPath = DefaultSecretsDirectory)
    {
        if (!Directory.Exists(directoryPath))
        {
            return builder;
        }

        var loaded = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var filePath in Directory.EnumerateFiles(directoryPath))
        {
            var fileName = Path.GetFileName(filePath);
            if (string.IsNullOrWhiteSpace(fileName) || fileName.StartsWith('.'))
            {
                continue;
            }

            var value = File.ReadAllText(filePath).Trim();
            if (string.IsNullOrEmpty(value))
            {
                continue;
            }

            var configKey = fileName.Replace("__", ":", StringComparison.Ordinal);
            loaded[configKey] = value;
        }

        if (loaded.Count > 0)
        {
            builder.AddInMemoryCollection(loaded);
        }

        return builder;
    }
}
