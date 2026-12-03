using System.Globalization;
using NUnit.Framework;
using Rapture.Desktop.Localization;

namespace Rapture.Tests;

public class SupportedLanguagesTests
{
    [TestCase("cs", "en-US", "cs")]
    [TestCase("sk", "cs-CZ", "sk")]
    [TestCase("en", "cs-CZ", "en")]
    [TestCase(null, "cs-CZ", "cs")]
    [TestCase(null, "sk-SK", "sk")]
    [TestCase(null, "en-GB", "en")]
    [TestCase(null, "de-DE", "en")]
    [TestCase("de", "sk-SK", "sk")]
    [TestCase("", "de-DE", "en")]
    public void SavedLanguageWinsThenSystemLanguageThenEnglish(string? saved, string system, string expected)
    {
        CultureInfo result = SupportedLanguages.Resolve(saved, CultureInfo.GetCultureInfo(system));

        Assert.That(result.TwoLetterISOLanguageName, Is.EqualTo(expected));
    }

    [Test]
    public void OnlyEnglishCzechAndSlovakAreSupported()
    {
        Assert.That(SupportedLanguages.Codes, Is.EqualTo(new[] { "en", "cs", "sk" }));
        Assert.That(SupportedLanguages.IsSupported("cs"), Is.True);
        Assert.That(SupportedLanguages.IsSupported("de"), Is.False);
        Assert.That(SupportedLanguages.IsSupported(null), Is.False);
    }
}
