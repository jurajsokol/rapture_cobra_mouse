using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace Nightblade.Services;

// Stores desktop preferences as JSON. Reading or writing them never touches the keyboard.
public sealed class JsonNightbladeSettingsStore : INightbladeSettingsStore
{
    private static readonly JsonSerializerOptions serializerOptions = new() { WriteIndented = true };
    private readonly string filePath;

    public JsonNightbladeSettingsStore()
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Nightblade", "settings.json"))
    {
    }

    public JsonNightbladeSettingsStore(string filePath)
    {
        this.filePath = filePath;
    }

    public NightbladeSettings Load()
    {
        try
        {
            if (!File.Exists(filePath))
            {
                return NightbladeSettings.Default;
            }

            string json = File.ReadAllText(filePath);
            return JsonSerializer.Deserialize<NightbladeSettings>(json, serializerOptions) ?? NightbladeSettings.Default;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            Trace.TraceWarning($"Could not read Nightblade settings from {filePath}: {exception.Message}");
            return NightbladeSettings.Default;
        }
    }

    public void Save(NightbladeSettings settings)
    {
        try
        {
            string? directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(filePath, JsonSerializer.Serialize(settings, serializerOptions));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"Could not save Nightblade settings to {filePath}: {exception.Message}");
        }
    }
}
