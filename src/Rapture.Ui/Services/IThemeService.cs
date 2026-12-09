namespace Rapture.Ui.Services;

// Switches the app between the dark and light theme variants. This only changes the UI.
public interface IThemeService
{
    AppTheme CurrentTheme { get; }

    void ApplyTheme(AppTheme theme);
}
