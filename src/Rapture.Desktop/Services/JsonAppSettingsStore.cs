using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace Rapture.Desktop.Services;

// Stores desktop preferences as JSON. Reading or writing them never touches the mouse.
public sealed class JsonAppSettingsStore : IAppSettingsStore
{
    private static readonly JsonSerializerOptions serializerOptions = new() { WriteIndented = true };
    private readonly string filePath;

    public JsonAppSettingsStore()
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Rapture", "settings.json"))
    {
    }

    public JsonAppSettingsStore(string filePath)
    {
        this.filePath = filePath;
    }

    public string FilePath => filePath;

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(filePath))
            {
                return AppSettings.Default;
            }

            string json = File.ReadAllText(filePath);
            return JsonSerializer.Deserialize<AppSettings>(json, serializerOptions) ?? AppSettings.Default;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            Trace.TraceWarning($"Could not read desktop settings from {filePath}: {exception.Message}");
            return AppSettings.Default;
        }
    }

    public void Save(AppSettings settings)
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
            Trace.TraceWarning($"Could not save desktop settings to {filePath}: {exception.Message}");
        }
    }
}
