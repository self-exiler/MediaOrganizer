using Android.Content;
using Android.Webkit;
using AndroidX.Core.Content;
using MediaOrganizer.Shared.Services;

namespace MediaOrganizer.Android.Platforms;







public sealed class AndroidSystemFileOpener : ISystemFileOpener
{
    public Task OpenAsync(string identifier)
    {
        if (MainActivity.Instance is not { } activity) return Task.CompletedTask;
        try
        {
            var isSaf = SafPaths.IsSafIdentifier(identifier);
            var uri = isSaf
                ? global::Android.Net.Uri.Parse(identifier)
                : ToFileProviderUri(activity, identifier);
            if (uri is null) return Task.CompletedTask;

            var mime = isSaf
                ? activity.Resolver.GetType(uri) ?? "application/octet-stream"
                : GetMimeType(identifier);

            var intent = new Intent(Intent.ActionView);
            intent.SetDataAndType(uri, mime);
            intent.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.NewTask);
            
            activity.StartActivity(intent);
        }
        catch (ActivityNotFoundException)
        {
            ShowToast(activity, "没有应用能打开此文件类型");
        }
        catch
        {
            ShowToast(activity, "打开失败");
        }
        return Task.CompletedTask;
    }

    
    private static global::Android.Net.Uri? ToFileProviderUri(MainActivity activity, string path)
    {
        if (!File.Exists(path))
        {
            ShowToast(activity, "文件不存在或已被移动");
            return null;
        }
        return FileProvider.GetUriForFile(
            activity, $"{activity.PackageName}.fileprovider", new Java.IO.File(path));
    }

    private static string GetMimeType(string path)
        => MimeTypeMap.Singleton?.GetMimeTypeFromExtension(
               System.IO.Path.GetExtension(path).TrimStart('.').ToLowerInvariant())
           ?? "application/octet-stream";

    private static void ShowToast(MainActivity activity, string message)
        => activity.RunOnUiThread(() =>
            global::Android.Widget.Toast.MakeText(activity, message, global::Android.Widget.ToastLength.Short)?.Show());
}
