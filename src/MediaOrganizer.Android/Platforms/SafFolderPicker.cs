using Android.Content;
using MediaOrganizer.Shared.Services;

namespace MediaOrganizer.Android.Platforms;






public sealed class SafFolderPicker : IFolderPicker
{
    public async Task<string?> PickFolderAsync()
    {
        var current = MainActivity.Instance;
        if (current is null || !await AndroidStorageAccess.EnsureAsync(current)) return null;
        if (MainActivity.Instance is not { } activity) return null;

        
        var intent = new Intent(Intent.ActionOpenDocumentTree);
        var data = await activity.StartForResultAsync(intent, RequestCodes.FolderPick);
        var uri = data?.Data;
        if (uri is null) return null;

        
        if (!AndroidStorageAccess.HasAllFilesAccess) return null;

        return SafPaths.TryTreeUriToPath(uri.ToString()!);
    }
}
