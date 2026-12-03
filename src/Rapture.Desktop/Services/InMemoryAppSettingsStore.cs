namespace Rapture.Desktop.Services;

// Keeps settings for the current process only; used when no persistent store is supplied.
public sealed class InMemoryAppSettingsStore : IAppSettingsStore
{
    private AppSettings settings;

    public InMemoryAppSettingsStore(AppSettings? settings = null)
    {
        this.settings = settings ?? AppSettings.Default;
    }

    public AppSettings Load() => settings;

    public void Save(AppSettings settings)
    {
        this.settings = settings;
    }
}
