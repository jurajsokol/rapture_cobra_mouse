using System;
using System.Globalization;

namespace Rapture.Desktop.Localization;

// Looks up translated UI text for the current language and lets the UI react when the language changes.
public interface ILocalizer
{
    CultureInfo Culture { get; }

    event EventHandler? CultureChanged;

    // Returns the text for a resource key, or the key itself when no text exists.
    string this[string key] { get; }

    string Format(string key, params object?[] arguments);

    // Picks the "{keyBase}_One", "{keyBase}_Few" or "{keyBase}_Other" text for the count, then formats it.
    string FormatCount(string keyBase, int count, params object?[] arguments);

    // Switches language. A null or unsupported code follows the operating system language.
    void SetLanguage(string? code);
}
