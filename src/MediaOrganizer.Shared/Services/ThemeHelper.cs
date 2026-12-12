using Avalonia;
using Avalonia.Styling;

namespace MediaOrganizer.Shared.Services;


public static class ThemeHelper
{
    public static void Apply(string theme)
    {
        
        if (Avalonia.Application.Current is not { } app) return;
        app.RequestedThemeVariant = theme switch
        {
            "Light" => ThemeVariant.Light,
            "Dark" => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };
    }
}
