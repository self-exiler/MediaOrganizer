using Avalonia;

namespace MediaOrganizer.Desktop;

sealed class Program
{
    
    
    
    [STAThread]
    public static void Main(string[] args) => BuildAvaloniaApp()
        .StartWithClassicDesktopLifetime(args);

    
    
    
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UseWin32()
            .UseSkia()
            
            
            .UseHarfBuzz()
#if DEBUG
            .WithDeveloperTools()
#endif
            .LogToTrace();
}
