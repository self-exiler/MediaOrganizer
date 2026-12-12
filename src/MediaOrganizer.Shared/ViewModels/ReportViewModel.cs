using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaOrganizer.Core.Analysis;
using MediaOrganizer.Core.Models;
using MediaOrganizer.Shared.Services;

namespace MediaOrganizer.Shared.ViewModels;




public partial class ReportViewModel : ViewModelBase
{
    private readonly IFileSaver _fileSaver;

    [ObservableProperty]
    private string _reportText = "尚未生成报告。请先在工作台完成一次分析。";

    [ObservableProperty]
    private string _reportMeta = "";

    public ReportViewModel(IFileSaver fileSaver)
    {
        _fileSaver = fileSaver;
    }

    public void Set(AnalysisResult result, string outputDir, string? pregenerated = null)
    {
        
        ReportText = pregenerated is { Length: > 0 }
            ? pregenerated
            : AnalysisReportGenerator.Generate(result, outputDir);
        ReportMeta = $"{result.SourceDir} · {result.AnalyzedAt:yyyy-MM-dd HH:mm:ss}";
    }

    
    [RelayCommand]
    private async Task SaveReport()
    {
        await _fileSaver.SaveTextAsync("analysis-report.txt", ReportText);
    }

    
    [RelayCommand]
    private Task ShareReport()
        => _fileSaver.ShareTextAsync("MediaOrganizer 分析报告", ReportText);
}
