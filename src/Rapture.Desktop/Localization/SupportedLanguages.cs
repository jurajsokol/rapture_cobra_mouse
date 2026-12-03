using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Rapture.Desktop.Localization;

// The languages the app is translated into and how a saved or system language maps onto them.
public static class SupportedLanguages
{
    public const string English = "en";
    public const string Czech = "cs";
    public const string Slovak = "sk";

    public static IReadOnlyList<string> Codes { get; } = Array.AsReadOnly<string>([English, Czech, Slovak]);

    public static bool IsSupported(string? code) =>
        code is not null && Codes.Contains(code);

    // A supported saved code wins. Otherwise the operating system language is used when it is Czech
    // or Slovak, and everything else falls back to English.
    public static CultureInfo Resolve(string? savedCode, CultureInfo systemCulture)
    {
        if (IsSupported(savedCode))
        {
            return CultureInfo.GetCultureInfo(savedCode!);
        }

        string systemCode = systemCulture.TwoLetterISOLanguageName;
        return CultureInfo.GetCultureInfo(IsSupported(systemCode) ? systemCode : English);
    }
}
