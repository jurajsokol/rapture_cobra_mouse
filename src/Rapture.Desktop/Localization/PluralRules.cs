using System.Globalization;

namespace Rapture.Desktop.Localization;

// Plural forms for the supported languages: English has two, Czech and Slovak have three.
public static class PluralRules
{
    public static PluralCategory GetCategory(CultureInfo culture, int count)
    {
        if (count == 1)
        {
            return PluralCategory.One;
        }

        bool hasFewForm = culture.TwoLetterISOLanguageName is SupportedLanguages.Czech or SupportedLanguages.Slovak;
        if (hasFewForm && count is >= 2 and <= 4)
        {
            return PluralCategory.Few;
        }

        return PluralCategory.Other;
    }
}
