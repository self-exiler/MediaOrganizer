using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaOrganizer.Core;
using MediaOrganizer.Core.Configuration;
using MediaOrganizer.Core.Execution;
using MediaOrganizer.Core.Logging;
using MediaOrganizer.Core.Models;
using MediaOrganizer.Core.Patterns;
using MediaOrganizer.Shared.Services;
using System.ComponentModel;

namespace MediaOrganizer.Shared.ViewModels;


public partial class FailedItem : ObservableObject
{
    public FailedItem(UnparsedFile file, string? fingerprint = null)
    {
        File = file;
        
        Fingerprint = fingerprint ?? StructureFingerprint.Compute(file.File.FileName);
    }

    public UnparsedFile File { get; }
    public string Name => File.File.FileName;
    public string Path => File.File.Path;
    public long Size => File.File.Size;
    public string Fingerprint { get; }
    public string Reason => File.Reason;

    [ObservableProperty]
    private bool _isChecked;
}






public partial class FailedFilesViewModel : ViewModelBase
{
    private readonly AppConfig _config;
    private readonly AppLogger _logger;
    private readonly IConfirmDialog _confirm;
    private readonly ISystemFileOpener _opener;
    private readonly IImageLoader? _imageLoader;

    public event Action<IEnumerable<string>>? NavigateToMagic;

    
    public Avalonia.Collections.AvaloniaList<FailedItem> Items { get; } = [];

    [ObservableProperty]
    private FailedItem? _selected;

    [ObservableProperty]
    private Bitmap? _preview;

    [ObservableProperty]
    private string _previewInfo = "选择文件查看预览";

    [ObservableProperty]
    private bool _isMoving;

    [ObservableProperty]
    private double _moveProgress;

    [ObservableProperty]
    private string _moveHint = "";

    
    [ObservableProperty]
    private string _selectAllText = "全选";

    public FailedFilesViewModel(
        AppState state,
        AppLogger logger,
        IConfirmDialog confirm,
        ISystemFileOpener opener,
        IImageLoader? imageLoader = null)
    {
        _config = state.Config;
        _logger = logger;
        _confirm = confirm;
        _opener = opener;
        _imageLoader = imageLoader;
    }

    private int _revision;

    public void Refresh(AnalysisResult? result)
    {
        _revision++;
        
        foreach (var old in Items) old.PropertyChanged -= OnItemPropertyChanged;
        _checked.Clear();
        Selected = null;
        PreviewInfo = "选择文件查看预览";
        Items.Clear();
        ReplacePreview(null);
        SelectAllText = "全选";
        MoveHint = "";
        if (result is null) return;
        
        var items = result.Unparsed
            .Select(u => (Item: u, Fp: StructureFingerprint.Compute(u.File.FileName)))
            .OrderBy(x => x.Fp)
            .ThenBy(x => x.Item.File.FileName)
            .Select(x => new FailedItem(x.Item, x.Fp))
            .ToArray();
        Items.AddRange(items); 
        foreach (var item in items)
            item.PropertyChanged += OnItemPropertyChanged; 
        UpdateSelectAllText();
        _logger.Info($"失败文件列表已刷新：{Items.Count} 个（按指纹聚类排序）");
    }

    
    private bool _batchChecking;
    
    private readonly HashSet<FailedItem> _checked = [];

    private void OnItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_batchChecking || e.PropertyName != nameof(FailedItem.IsChecked)) return;
        if (sender is FailedItem item)
        {
            if (item.IsChecked) _checked.Add(item);
            else _checked.Remove(item);
        }
        UpdateSelectAllText();
    }

    private void UpdateSelectAllText()
        => SelectAllText = Items.Count > 0 && _checked.Count == Items.Count ? "取消全选" : "全选";

    partial void OnSelectedChanged(FailedItem? value)
    {
        ReplacePreview(null);
        PreviewInfo = value is null ? "选择文件查看预览" : value.Path;
        
        _previewCts?.Cancel();
        _previewCts = null;
        if (value is null || _imageLoader is null) return;
        _previewCts = new CancellationTokenSource();
        _ = LoadPreviewAsync(value, _previewCts);
    }

    private CancellationTokenSource? _previewCts;

    
    private void ReplacePreview(Bitmap? next)
    {
        var old = Preview;
        Preview = next;
        old?.Dispose();
    }

    private async Task LoadPreviewAsync(FailedItem item, CancellationTokenSource owner)
    {
        var ct = owner.Token;
        Bitmap? bmp = null;
        try
        {
            bmp = await Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();
                return _imageLoader!.LoadThumbnail(item.Path, _config.General.PreviewSize);
            }, ct);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            
            _logger.Warn($"预览加载失败 {item.Name}：{ex.Message}");
        }
        finally
        {
            if (ReferenceEquals(_previewCts, owner)) _previewCts = null;
            owner.Dispose();
        }
        if (!ct.IsCancellationRequested && ReferenceEquals(Selected, item) && bmp is not null)
        {
            ReplacePreview(bmp);
            PreviewInfo = $"{item.Name}\n{item.Size:N0} 字节";
        }
        else
        {
            bmp?.Dispose(); 
        }
    }

    [RelayCommand]
    private async Task OpenWithSystem(FailedItem? item = null)
    {
        var target = item ?? Selected;
        if (target is null) return;
        await _opener.OpenAsync(target.Path);
    }

    
    [RelayCommand]
    private void ToggleSelectAll()
    {
        var check = _checked.Count < Items.Count;
        _batchChecking = true;
        try
        {
            foreach (var i in Items)
            {
                i.IsChecked = check;
                if (check) _checked.Add(i); else _checked.Remove(i);
            }
        }
        finally
        {
            _batchChecking = false;
        }
        UpdateSelectAllText();
    }

    [RelayCommand]
    private void OpenMagicTools()
    {
        
        var names = (Selected is not null
                ? new[] { Selected.Name }
                : Items.Select(i => i.Name))
            .Distinct()
            .Take(50)
            .ToArray();
        if (names.Length > 0)
            NavigateToMagic?.Invoke(names);
    }

    [RelayCommand]
    private async Task MoveToPending()
    {
        if (Items.Count == 0 || IsMoving) return;
        
        IsMoving = true;
        MoveHint = "";
        try
        {
            
            var revision = _revision;
            var items = Items.Where(i => i.IsChecked).ToArray();
            if (items.Length == 0) items = Items.ToArray();

            
            var targetDir = _config.Paths.PendingDir;
            if (string.IsNullOrWhiteSpace(targetDir))
            {
                MoveHint = "请先指定「待处理目录」";
                return;
            }

            
            var confirmed = await _confirm.ConfirmAsync(
                "移入待处理目录",
                $"将把 {items.Length} 个文件移动到：\n{targetDir}\n\n（移动 = 复制 + 删除源）确定继续吗？");
            if (!confirmed) return;
            if (targetDir != _config.Paths.PendingDir || revision != _revision)
            {
                MoveHint = "待处理目录或文件列表已变更，请重新确认";
                return;
            }

            MoveProgress = 0;

            using var target = StorageFactory.CreateLocalStorage(targetDir);
            var progress = new Progress<double>(p => MoveProgress = p * 100);
            var files = items.Select(i => i.File.File).ToArray();
            
            var result = await Task.Run(() => new PendingFileMover().MoveAsync(files, target, progress));

            
            var movedSet = result.MovedIdentifiers.ToHashSet(StringComparer.Ordinal);
            foreach (var item in items.Where(i => movedSet.Contains(i.File.File.Path)))
            {
                item.PropertyChanged -= OnItemPropertyChanged; 
                if (ReferenceEquals(Selected, item)) Selected = null;
                _checked.Remove(item);
                Items.Remove(item);
            }
            UpdateSelectAllText();

            MoveHint = $"移动完成：成功 {result.Moved}，失败 {result.Failed}";
            _logger.Info(MoveHint);
            foreach (var err in result.Errors.Take(10))
                _logger.Warn(err);
        }
        catch (Exception ex)
        {
            MoveHint = $"移动失败：{ex.Message}";
            _logger.Error(MoveHint);
        }
        finally
        {
            IsMoving = false;
        }
    }
}
