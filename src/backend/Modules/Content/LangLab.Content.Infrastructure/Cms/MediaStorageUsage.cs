using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace LangLab.Content.Infrastructure.Cms;

internal static class MediaStorageUsage
{
    private static readonly Meter Meter = new("LangLab.Api.Storage");
    private static readonly Histogram<double> ScanDuration = Meter.CreateHistogram<double>("langlab.media.scan.duration", "ms");
    private static readonly Histogram<long> ScanFiles = Meter.CreateHistogram<long>("langlab.media.scan.files");

    internal static (long Bytes, int Files) Measure(string mediaDir, CancellationToken ct)
    {
        var started = Stopwatch.GetTimestamp();
        long mediaBytes = 0;
        var mediaFiles = 0;
        if (Directory.Exists(mediaDir))
        {
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
                IgnoreInaccessible = false
            };
            foreach (var file in new DirectoryInfo(mediaDir).EnumerateFiles("*", options))
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    mediaBytes += file.Length;
                    mediaFiles++;
                }
                catch (FileNotFoundException)
                {
                    // A concurrent media deletion won the race with enumeration.
                }
            }
        }

        ScanDuration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        ScanFiles.Record(mediaFiles);
        return (mediaBytes, mediaFiles);
    }
}
