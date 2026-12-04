using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.Localization;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public class ResourceParityTests
{
    private static readonly ResourceManager resourceManager =
        new("Rapture.Desktop.Localization.Strings", typeof(LocalizationService).Assembly);

    private static Dictionary<string, string> Load(string language)
    {
        ResourceSet? set = resourceManager.GetResourceSet(CultureInfo.GetCultureInfo(language), true, false);
        Assert.That(set, Is.Not.Null, $"No resources for '{language}'.");
        Dictionary<string, string> result = [];
        foreach (DictionaryEntry entry in set!)
        {
            result[(string)entry.Key] = (string)entry.Value!;
        }
        return result;
    }

    private static string GetPlaceholders(string text) =>
        string.Join(",", Regex.Matches(text, @"\{(\d+)\}").Select(match => match.Groups[1].Value).Distinct().Order());

    [TestCase("cs")]
    [TestCase("sk")]
    public void EveryEnglishTextIsTranslated(string language)
    {
        Dictionary<string, string> english = Load("en");
        Dictionary<string, string> translated = Load(language);

        Assert.That(english.Keys.Except(translated.Keys), Is.Empty);
    }

    [TestCase("cs")]
    [TestCase("sk")]
    public void TranslationsOnlyAddThePluralFormEnglishLacks(string language)
    {
        Dictionary<string, string> english = Load("en");
        Dictionary<string, string> translated = Load(language);

        string[] fewForms = english.Keys
            .Where(key => key.EndsWith("_Other", StringComparison.Ordinal))
            .Select(key => key[..^"_Other".Length] + "_Few")
            .ToArray();

        Assert.That(translated.Keys.Except(english.Keys), Is.EquivalentTo(fewForms));
    }

    [TestCase("cs")]
    [TestCase("sk")]
    public void TranslationsUseTheSamePlaceholdersAsEnglish(string language)
    {
        Dictionary<string, string> english = Load("en");
        Dictionary<string, string> translated = Load(language);

        foreach ((string key, string text) in english)
        {
            Assert.That(GetPlaceholders(translated[key]), Is.EqualTo(GetPlaceholders(text)), key);
        }
        foreach (string key in english.Keys.Where(key => key.EndsWith("_Other", StringComparison.Ordinal)))
        {
            string fewKey = key[..^"_Other".Length] + "_Few";
            Assert.That(GetPlaceholders(translated[fewKey]), Is.EqualTo(GetPlaceholders(english[key])), fewKey);
        }
    }

    [Test]
    public void EveryPollingRateHasADescription()
    {
        Dictionary<string, string> english = Load("en");

        foreach (int rate in CobraPollingRateProtocol.Rates)
        {
            Assert.That(english.ContainsKey($"Polling_Description_{rate}"), Is.True, $"Polling_Description_{rate}");
        }
    }

    [Test]
    public void EveryLightingModeAndButtonRegionHasAText()
    {
        Dictionary<string, string> english = Load("en");

        foreach (CobraLightingMode mode in Enum.GetValues<CobraLightingMode>())
        {
            Assert.That(english.ContainsKey($"Mode_{mode}"), Is.True, $"Mode_{mode}");
        }
        foreach (ButtonRegion region in Enum.GetValues<ButtonRegion>())
        {
            Assert.That(english.ContainsKey($"Region_{region}"), Is.True, $"Region_{region}");
        }
    }
}
