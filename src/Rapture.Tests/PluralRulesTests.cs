using System.Globalization;
using NUnit.Framework;
using Rapture.Desktop.Localization;

namespace Rapture.Tests;

public class PluralRulesTests
{
    [TestCase("en", 0, PluralCategory.Other)]
    [TestCase("en", 1, PluralCategory.One)]
    [TestCase("en", 2, PluralCategory.Other)]
    [TestCase("en", 3, PluralCategory.Other)]
    [TestCase("cs", 0, PluralCategory.Other)]
    [TestCase("cs", 1, PluralCategory.One)]
    [TestCase("cs", 2, PluralCategory.Few)]
    [TestCase("cs", 4, PluralCategory.Few)]
    [TestCase("cs", 5, PluralCategory.Other)]
    [TestCase("sk", 1, PluralCategory.One)]
    [TestCase("sk", 3, PluralCategory.Few)]
    [TestCase("sk", 10, PluralCategory.Other)]
    public void PicksThePluralFormForTheLanguage(string language, int count, PluralCategory expected)
    {
        Assert.That(PluralRules.GetCategory(CultureInfo.GetCultureInfo(language), count), Is.EqualTo(expected));
    }
}
