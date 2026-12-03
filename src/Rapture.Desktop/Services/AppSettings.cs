using System.Text.Json.Serialization;

namespace Rapture.Desktop.Services;

// Desktop preferences stored in ApplicationData/Rapture/settings.json. Device settings are never stored.
public sealed record AppSettings
{
    public static AppSettings Default { get; } = new();

    [JsonConverter(typeof(JsonStringEnumConverter<AppTheme>))]
    public AppTheme Theme { get; init; } = AppTheme.Dark;

    // "en", "cs" or "sk". Null follows the operating system language.
    public string? Language { get; init; }
}
