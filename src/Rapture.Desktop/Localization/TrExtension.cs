using System;
using Avalonia.Data;
using Avalonia.Markup.Xaml;

namespace Rapture.Desktop.Localization;

// XAML markup extension: Text="{loc:Tr Reset_Content}" binds to the translated text for the key and
// updates when the language changes. It uses LocalizationService.Instance, so it works in any
// DataTemplate regardless of the data context.
public sealed class TrExtension : MarkupExtension
{
    public TrExtension()
    {
        Key = string.Empty;
    }

    public TrExtension(string key)
    {
        Key = key;
    }

    public string Key { get; set; }

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        return new ReflectionBinding($"[{Key}]")
        {
            Source = LocalizationService.Instance,
            Mode = BindingMode.OneWay
        };
    }
}
