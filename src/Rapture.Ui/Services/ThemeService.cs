using Avalonia;
using Avalonia.Styling;

namespace Rapture.Ui.Services;

// Applies the theme through Application.RequestedThemeVariant; the shared brushes follow it through
// the Dark and Light theme dictionaries in Themes/ThemeResources.axaml.
public sealed class ThemeService : IThemeService
{
    public AppTheme CurrentTheme { get; private set; } = AppTheme.Dark;

    public void ApplyTheme(AppTheme theme)
    {
        CurrentTheme = theme;
        if (Application.Current is { } application)
        {
            application.RequestedThemeVariant = theme == AppTheme.Light ? ThemeVariant.Light : ThemeVariant.Dark;
        }
    }
}
