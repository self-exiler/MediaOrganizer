using MediaOrganizer.Core.Analysis;
using MediaOrganizer.Core.Configuration;
using MediaOrganizer.Core.Extraction;
using MediaOrganizer.Core.Platforms;
using MediaOrganizer.Core.Scanning;

namespace MediaOrganizer.Core;



public static class CoreFactory
{
    public static Analyzer CreateAnalyzer(
        AppConfig config,
        IReadOnlyList<PatternDefinition> patterns,
        IFileScanner? scanner = null,
        IExifReader? exifReader = null)
        => new(scanner ?? FileScanner.FromConfig(config),
            ExtractorChain.FromConfig(config.Extraction, patterns, exifReader),
            config.Scan.MaxDegreeOfParallelism, config.Scan.ProgressInterval);
}
