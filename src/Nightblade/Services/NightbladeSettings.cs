using System.Text.Json.Serialization;
using Rapture.Ui.Services;

namespace Nightblade.Services;

// Desktop preferences stored in ApplicationData/Nightblade/settings.json. Keyboard settings are never stored.
public sealed record NightbladeSettings
{
    public static NightbladeSettings Default { get; } = new();

    [JsonConverter(typeof(JsonStringEnumConverter<AppTheme>))]
    public AppTheme Theme { get; init; } = AppTheme.Dark;
}
