using System.Collections.Concurrent;
using MediaOrganizer.Core.Extraction;
using MediaOrganizer.Core.Models;
using MediaOrganizer.Core.Scanning;

namespace MediaOrganizer.Core.Analysis;

public sealed record AnalysisProgress(int Processed, int Total, int Succeeded, int Failed);


public sealed class Analyzer
{
    private readonly IFileScanner _scanner;
    private readonly ExtractorChain _chain;
    private readonly int _maxDegreeOfParallelism;
    private readonly int _progressInterval;

    public Analyzer(IFileScanner scanner, ExtractorChain chain, int maxDegreeOfParallelism = 0, int progressInterval = 10)
    {
        _scanner = scanner;
        _chain = chain;
        _maxDegreeOfParallelism = maxDegreeOfParallelism <= 0 ? Environment.ProcessorCount : maxDegreeOfParallelism;
        _progressInterval = Math.Max(1, progressInterval);
    }

    public async Task<AnalysisResult> AnalyzeAsync(string sourceDir, IProgress<AnalysisProgress>? progress = null, CancellationToken ct = default)
    {
        
        var files = await Task.Run(() => _scanner.Scan(sourceDir, ct), ct);
        var parsed = new ConcurrentQueue<ParsedFile>();
        var unparsed = new ConcurrentQueue<UnparsedFile>();
        long processed = 0;
        int parsedCount = 0, unparsedCount = 0;
        var total = files.Count;

        var options = new ParallelOptions { MaxDegreeOfParallelism = _maxDegreeOfParallelism, CancellationToken = ct };
        await Parallel.ForEachAsync(files, options, (file, token) =>
        {
            token.ThrowIfCancellationRequested();
            var result = _chain.TryExtract(file);
            if (result is not null)
            {
                parsed.Enqueue(new ParsedFile(file, result.Date, result.Source));
                Interlocked.Increment(ref parsedCount);
            }
            else
            {
                unparsed.Enqueue(new UnparsedFile(file, "NoValidDate"));
                Interlocked.Increment(ref unparsedCount);
            }

            var done = Interlocked.Increment(ref processed);
            if (progress is not null && (done % _progressInterval == 0 || done == total))
            {
                
                progress.Report(new AnalysisProgress((int)done, total, parsedCount, unparsedCount));
            }
            return ValueTask.CompletedTask;
        });

        
        
        return new AnalysisResult(sourceDir, DateTimeOffset.Now,
            parsed.OrderBy(p => p.File.Path, StringComparer.Ordinal).ToArray(),
            unparsed.OrderBy(u => u.File.Path, StringComparer.Ordinal).ToArray());
    }
}
