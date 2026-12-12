namespace MediaOrganizer.Android.Platforms;






public static class CrashLogger
{
    private static string? _dir;
    private static bool _installed;

    public static void Install(global::Android.Content.Context context)
    {
        if (_installed) return;
        _installed = true;
        try
        {
            _dir = context.FilesDir?.AbsolutePath;
            AppDomain.CurrentDomain.UnhandledException += (_, e)
                => Write("UnhandledException", e.ExceptionObject as Exception);
            TaskScheduler.UnobservedTaskException += (_, e)
                => Write("UnobservedTaskException", e.Exception);
        }
        catch
        {
            
        }
    }

    private const long MaxFileSize = 256 * 1024;

    private static void Write(string kind, Exception? ex, bool stackTrace = true)
    {
        try
        {
            if (_dir is null) return;
            var file = Path.Combine(_dir, "crash.txt");
            var text = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {kind}\n"
                       + (ex is null ? "(no exception object)" : Format(ex, stackTrace))
                       + "\n";
            
            if (File.Exists(file) && new FileInfo(file).Length > MaxFileSize)
                File.WriteAllText(file, text);
            else
                File.AppendAllText(file, text);
        }
        catch
        {
            
        }
    }

    private static string Format(Exception ex, bool stackTrace)
    {
        var sb = new System.Text.StringBuilder();
        for (var e = ex; e is not null; e = e.InnerException)
        {
            sb.Append(e.GetType().FullName).Append(": ").AppendLine(e.Message);
            if (stackTrace && e.StackTrace is { } st) sb.AppendLine(st);
        }
        return sb.ToString();
    }
}
