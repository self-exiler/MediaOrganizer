using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using MediaOrganizer.Core.Logging;
using MediaOrganizer.Shared.ViewModels;
using System.Collections.ObjectModel;

namespace MediaOrganizer.Desktop.ViewModels;


public partial class LogsViewModel : ViewModelBase
{
    private readonly AppLogger _logger;

    public ObservableCollection<LogEntry> Entries { get; } = [];

    public LogsViewModel(AppLogger logger)
    {
        _logger = logger;
        foreach (var e in logger.Snapshot()) Entries.Add(e);
        logger.EntryAdded += OnEntryAdded;
    }

    private void OnEntryAdded(LogEntry entry)
    {
        
        if (Dispatcher.UIThread.CheckAccess()) Append(entry);
        else Dispatcher.UIThread.Post(() => Append(entry));
    }

    private void Append(LogEntry entry)
    {
        Entries.Add(entry);
        
        var excess = Entries.Count - _logger.Capacity;
        while (excess-- > 0) Entries.RemoveAt(0);
    }

    [RelayCommand]
    private void ClearLog()
    {
        _logger.Clear();
        Entries.Clear();
    }
}
