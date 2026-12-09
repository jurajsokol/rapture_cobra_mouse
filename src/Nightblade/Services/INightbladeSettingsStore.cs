namespace Nightblade.Services;

public interface INightbladeSettingsStore
{
    NightbladeSettings Load();

    void Save(NightbladeSettings settings);
}
