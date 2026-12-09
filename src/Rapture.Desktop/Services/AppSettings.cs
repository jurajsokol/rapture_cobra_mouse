using System.Text.Json.Serialization;
using Rapture.Desktop.ViewModels;
using Rapture.Ui.Services;

namespace Rapture.Desktop.Services;

// Desktop preferences stored in ApplicationData/Rapture/settings.json. Device settings are never stored.
public sealed record AppSettings
{
    public static AppSettings Default { get; } = new();

    [JsonConverter(typeof(JsonStringEnumConverter<AppTheme>))]
    public AppTheme Theme { get; init; } = AppTheme.Dark;

    // "en", "cs" or "sk". Null follows the operating system language.
    public string? Language { get; init; }

    // The sidebar page shown when the app opens.
    [JsonConverter(typeof(JsonStringEnumConverter<AppPage>))]
    public AppPage Page { get; init; } = AppPage.Lighting;
}
