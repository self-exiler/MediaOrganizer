using MediaOrganizer.Core.Analysis;
using MediaOrganizer.Core.Configuration;
using MediaOrganizer.Core.Execution;
using MediaOrganizer.Core.Models;
using MediaOrganizer.Core.Planning;
using MediaOrganizer.Core.Storage;

namespace MediaOrganizer.Core;









public sealed class OrganizeSession
{
    private readonly AppConfig _config;
    private readonly Func<Analyzer> _analyzerFactory;
    private readonly string _dataDir;
    private readonly object _sync = new();
    private AnalysisResult? _result;
    private string _outputRoot = "";
    private ClassificationLevel _level;
    private FileOperation _operation;
    private ExistAction _existAction;
    private bool _fixMtime;
    private ArchivePlan? _currentPlan;

    
    public event Action<ArchivePlan>? PlanChanged;

    public OrganizeSession(
        AppConfig config,
        Func<Analyzer> analyzerFactory,
        string dataDir,
        ClassificationLevel level = ClassificationLevel.Day,
        FileOperation operation = FileOperation.Copy,
        ExistAction existAction = ExistAction.Skip,
        bool fixMtime = false)
    {
        _config = config;
        _analyzerFactory = analyzerFactory;
        _dataDir = dataDir;
        _level = level;
        _operation = operation;
        _existAction = existAction;
        _fixMtime = fixMtime;
    }

    public ArchivePlan? CurrentPlan
    {
        get { lock (_sync) return _currentPlan; }
    }

    
    public string? LastReportText { get; private set; }

    public bool HasResult { get { lock (_sync) return _result is not null; } }

    
    public AnalysisResult? LastResult { get { lock (_sync) return _result; } }

    public ClassificationLevel Level
    {
        get { lock (_sync) return _level; }
        set
        {
            bool changed;
            lock (_sync) { changed = _level != value; if (changed) _level = value; }
            if (changed) RebuildPlan();
        }
    }

    public FileOperation Operation
    {
        get { lock (_sync) return _operation; }
        set
        {
            bool changed;
            lock (_sync) { changed = _operation != value; if (changed) _operation = value; }
            if (changed) NotifyPlanChanged();
        }
    }

    public ExistAction ExistAction
    {
        get { lock (_sync) return _existAction; }
        set
        {
            bool changed;
            lock (_sync) { changed = _existAction != value; if (changed) _existAction = value; }
            if (changed) NotifyPlanChanged();
        }
    }

    public bool FixMtime
    {
        get { lock (_sync) return _fixMtime; }
        set
        {
            bool changed;
            lock (_sync) { changed = _fixMtime != value; if (changed) _fixMtime = value; }
            if (changed) NotifyPlanChanged();
        }
    }

    
    public async Task<AnalysisResult> AnalyzeAsync(
        string sourceDir,
        string outputRoot,
        IProgress<AnalysisProgress>? progress = null,
        CancellationToken ct = default)
    {
        var analyzer = _analyzerFactory();
        var result = await analyzer.AnalyzeAsync(sourceDir, progress, ct);

        
        
        
        string reportText = "";
        await Task.Run(() =>
        {
            try
            {
                reportText = AnalysisReportGenerator.Generate(result, outputRoot);
                File.WriteAllText(Path.Combine(_dataDir, "analysis-report.txt"), reportText);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[OrganizeSession] 报告落盘失败: {ex.Message}");
            }
        }, ct);
        
        ct.ThrowIfCancellationRequested();
        LastReportText = reportText;

        SetResult(result, outputRoot);
        return result;
    }

    public void SetResult(AnalysisResult result, string outputRoot)
    {
        lock (_sync)
        {
            _result = result;
            _outputRoot = outputRoot;
        }
        RebuildPlan();
    }

    
    public void InvalidateResult()
    {
        lock (_sync)
        {
            _result = null;
            _currentPlan = null;
            LastReportText = null;
        }
    }

    private void RebuildPlan()
    {
        ArchivePlan? plan;
        ClassificationLevel level;
        int bufferDays;
        lock (_sync)
        {
            if (_result is null) return;
            level = _level;
            bufferDays = _config.Extraction.FutureDateBufferDays;
            
            
            _currentPlan = new ArchivePlanner(level, bufferDays).Plan(_result, _outputRoot);
            plan = _currentPlan;
        }
        PlanChanged?.Invoke(plan);
    }

    private void NotifyPlanChanged()
    {
        var plan = CurrentPlan;
        if (plan is not null) PlanChanged?.Invoke(plan);
    }

    
    public async Task<FileOperationResult> ExecuteAsync(IProgress<double>? progress = null, CancellationToken ct = default)
    {
        ArchivePlan? plan;
        FileOperation operation;
        ExistAction existAction;
        bool fixMtime;
        lock (_sync)
        {
            if (_result is null || _currentPlan is null)
                throw new InvalidOperationException("尚无计划，请先分析");
            plan = _currentPlan;
            operation = _operation;
            existAction = _existAction;
            fixMtime = _fixMtime;
        }

        
        using var storage = StorageFactory.CreateTarget(_config);
        var isNetwork = !string.IsNullOrEmpty(_config.Paths.OutputNetworkProfile);
        var parallelism = _config.Execute.MaxDegreeOfParallelism > 0
            ? _config.Execute.MaxDegreeOfParallelism
            : (isNetwork ? 4 : 2);
        var executor = new FileOperator(storage, operation, existAction, fixMtime, parallelism);
        
        
        return await Task.Run(() => executor.ExecuteAsync(plan, progress, ct));
    }
}
