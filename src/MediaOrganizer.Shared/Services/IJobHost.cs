using MediaOrganizer.Core;
using MediaOrganizer.Core.Analysis;
using MediaOrganizer.Core.Execution;
using MediaOrganizer.Core.Models;

namespace MediaOrganizer.Shared.Services;


public interface IJobHost
{
    Task<AnalysisResult> AnalyzeAsync(OrganizeSession session, string sourceDir, string outputRoot,
        IProgress<AnalysisProgress> progress);

    Task<FileOperationResult> ExecuteAsync(OrganizeSession session, IProgress<double> progress);

    void Cancel();
}
