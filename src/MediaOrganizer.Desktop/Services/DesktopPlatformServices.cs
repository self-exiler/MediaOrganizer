using Avalonia.Platform.Storage;
using MediaOrganizer.Desktop.Views;
using MediaOrganizer.Shared.Services;

namespace MediaOrganizer.Desktop.Services;


public sealed class DesktopFolderPicker : IFolderPicker
{
    public async Task<string?> PickFolderAsync()
    {
        var top = App.MainWindow;
        if (top is null) return null;
        var folders = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "选择目录",
            AllowMultiple = false
        });
        return folders.Count > 0 ? folders[0].Path.LocalPath : null;
    }
}


public sealed class DesktopFileSaver : IFileSaver
{
    public async Task SaveTextAsync(string suggestedName, string content)
    {
        var top = App.MainWindow;
        if (top is null) return;
        var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "另存分析报告",
            SuggestedFileName = suggestedName,
            DefaultExtension = "txt",
            FileTypeChoices = [new FilePickerFileType("文本文件") { Patterns = ["*.txt"] }]
        });
        if (file is null) return;
        await using var stream = await file.OpenWriteAsync();
        await using var writer = new StreamWriter(stream);
        await writer.WriteAsync(content);
    }

    public Task ShareTextAsync(string title, string content)
        => SaveTextAsync("analysis-report.txt", content);
}



public sealed class DesktopConfirmDialog : IConfirmDialog
{
    public Task<bool> ConfirmAsync(string title, string message)
    {
        var owner = App.MainWindow;
        return owner is null
            ? Task.FromResult(false)
            : ConfirmDialog.AskAsync(owner, title, message);
    }
}


public sealed class DesktopSystemFileOpener : ISystemFileOpener
{
    public async Task OpenAsync(string identifier)
    {
        var top = App.MainWindow;
        if (top is null) return;
        try
        {
            await top.Launcher.LaunchFileInfoAsync(new FileInfo(identifier));
        }
        catch
        {
            
        }
    }
}


public sealed class DesktopImageLoader : IImageLoader
{
    public Avalonia.Media.Imaging.Bitmap? LoadThumbnail(string identifier, int maxSize)
        => ThumbnailService.Load(identifier, maxSize);
}
