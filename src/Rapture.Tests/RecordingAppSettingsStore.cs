using Rapture.Desktop.Services;

namespace Rapture.Tests;

internal sealed class RecordingAppSettingsStore : IAppSettingsStore
{
    private readonly AppSettings initial;

    public RecordingAppSettingsStore(AppSettings initial)
    {
        this.initial = initial;
    }

    public List<AppSettings> Saved { get; } = [];

    public int LoadCount { get; private set; }

    public AppSettings Load()
    {
        LoadCount++;
        return initial;
    }

    public void Save(AppSettings settings) => Saved.Add(settings);
}
