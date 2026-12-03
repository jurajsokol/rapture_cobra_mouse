using System;
using System.Globalization;
using System.Resources;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Rapture.Desktop.Localization;

// Reads translated text from Strings*.resx. The indexer raises "Item[]" when the language changes, so
// XAML bindings created by TrExtension refresh without a restart.
public sealed partial class LocalizationService : ObservableObject, ILocalizer
{
    private const string indexerChangedName = "Item[]";
    private static readonly ResourceManager resourceManager =
        new("Rapture.Desktop.Localization.Strings", typeof(LocalizationService).Assembly);

    // The instance the XAML markup extension binds to. It starts in English; the app sets the language at startup.
    public static LocalizationService Instance { get; } = new();

    public LocalizationService()
        : this(CultureInfo.GetCultureInfo(SupportedLanguages.English))
    {
    }

    public LocalizationService(CultureInfo culture)
    {
        this.culture = culture;
    }

    public event EventHandler? CultureChanged;

    [ObservableProperty]
    private CultureInfo culture;

    public string this[string key] => resourceManager.GetString(key, Culture) ?? key;

    partial void OnCultureChanged(CultureInfo value)
    {
        OnPropertyChanged(indexerChangedName);
        CultureChanged?.Invoke(this, EventArgs.Empty);
    }

    public string Format(string key, params object?[] arguments) =>
        string.Format(Culture, this[key], arguments);

    public string FormatCount(string keyBase, int count, params object?[] arguments)
    {
        PluralCategory category = PluralRules.GetCategory(Culture, count);
        string? text = resourceManager.GetString($"{keyBase}_{category}", Culture) ??
            resourceManager.GetString($"{keyBase}_{PluralCategory.Other}", Culture);
        return text is null ? keyBase : string.Format(Culture, text, arguments);
    }

    public void SetLanguage(string? code)
    {
        Culture = SupportedLanguages.Resolve(code, CultureInfo.CurrentUICulture);
    }
}
