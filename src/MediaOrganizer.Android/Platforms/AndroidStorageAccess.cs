using Android.Content;
using Android.OS;
using Android.Provider;

namespace MediaOrganizer.Android.Platforms;






public static class AndroidStorageAccess
{
    
    public static bool HasAllFilesAccess
        => global::Android.OS.Environment.IsExternalStorageManager;

    
    
    
    
    public static async Task<bool> EnsureAsync(MainActivity activity)
    {
        if (HasAllFilesAccess) return true;

        var intent = new Intent(
            Settings.ActionManageAppAllFilesAccessPermission,
            global::Android.Net.Uri.Parse("package:" + activity.PackageName));
        
        
        await activity.StartForResultAsync(intent, RequestCodes.AllFilesAccess);

        return HasAllFilesAccess;
    }
}






public static class SafPaths
{
    public static bool IsSafIdentifier(string? path)
        => !string.IsNullOrEmpty(path) && path.StartsWith("content:", StringComparison.OrdinalIgnoreCase);

    
    public static string ResolveDirectory(string path)
    {
        if (!IsSafIdentifier(path)) return path;
        if (AndroidStorageAccess.HasAllFilesAccess && TryTreeUriToPath(path) is { } local) return local;
        throw new IOException("无法将所选目录映射为真实路径。请授予「所有文件访问」权限后重新选择目录。");
    }

    
    public static string? TryTreeUriToPath(string treeUriString)
    {
        var uri = global::Android.Net.Uri.Parse(treeUriString);
        if (uri is null || uri.Authority != "com.android.externalstorage.documents"
            || !DocumentsContract.IsTreeUri(uri)) return null;
        var docId = DocumentsContract.GetTreeDocumentId(uri);
        return TryDocumentIdToPath(docId);
    }

    
    private static string? TryDocumentIdToPath(string? documentId)
    {
        if (string.IsNullOrEmpty(documentId)) return null;
        var sep = documentId.IndexOf(':');
        if (sep <= 0 || sep == documentId.Length - 1) return null;
        var root = documentId[..sep];
        var relative = documentId[(sep + 1)..].Replace('/', Path.DirectorySeparatorChar);
        if (Path.IsPathRooted(relative) || relative.Split('/').Any(part => part is "." or "..")) return null;
        return root switch
        {
            "primary" => Path.Combine("/storage/emulated/0", relative),
            _ => IsVolumeId(root) ? Path.Combine("/storage", root, relative) : null,
        };
    }

    
    private static bool IsVolumeId(string root)
        => root.Length == 9 && root[4] == '-' && root[..4].All(char.IsAsciiHexDigit) && root[5..].All(char.IsAsciiHexDigit);
}
