using System.Globalization;
using NUnit.Framework;
using Rapture.Desktop.Localization;

namespace Rapture.Tests;

public class LocalizationServiceTests
{
    [Test]
    public void StartsInEnglish()
    {
        LocalizationService localizer = new();

        Assert.That(localizer.Culture.TwoLetterISOLanguageName, Is.EqualTo("en"));
        Assert.That(localizer["Reset_Content"], Is.EqualTo("Reset"));
    }

    [TestCase("cs", "Vrátit zpět")]
    [TestCase("sk", "Vrátiť späť")]
    [TestCase("en", "Reset")]
    public void ReturnsTheTextOfTheSelectedLanguage(string language, string expected)
    {
        LocalizationService localizer = new();

        localizer.SetLanguage(language);

        Assert.That(localizer["Reset_Content"], Is.EqualTo(expected));
    }

    [Test]
    public void ReturnsTheKeyWhenTheTextIsMissing()
    {
        LocalizationService localizer = new();

        Assert.That(localizer["No_Such_Key"], Is.EqualTo("No_Such_Key"));
    }

    [Test]
    public void FormatUsesTheArguments()
    {
        LocalizationService localizer = new();
        localizer.SetLanguage("cs");

        Assert.That(localizer.Format("Profile_Name", 3), Is.EqualTo("Profil 3"));
    }

    [TestCase("en", 1, "Apply 1 change to Profile 2")]
    [TestCase("en", 3, "Apply 3 changes to Profile 2")]
    [TestCase("cs", 1, "Použít 1 změnu na profil 2")]
    [TestCase("cs", 3, "Použít 3 změny na profil 2")]
    [TestCase("cs", 5, "Použít 5 změn na profil 2")]
    [TestCase("sk", 1, "Použiť 1 zmenu na profil 2")]
    [TestCase("sk", 2, "Použiť 2 zmeny na profil 2")]
    [TestCase("sk", 7, "Použiť 7 zmien na profil 2")]
    public void FormatCountPicksThePluralForm(string language, int count, string expected)
    {
        LocalizationService localizer = new();
        localizer.SetLanguage(language);

        Assert.That(localizer.FormatCount("ApplyAll", count, count, 2), Is.EqualTo(expected));
    }

    [Test]
    public void ChangingTheLanguageRaisesTheEventAndTheIndexerNotification()
    {
        LocalizationService localizer = new();
        int cultureChanges = 0;
        List<string?> notifications = [];
        localizer.CultureChanged += (_, _) => cultureChanges++;
        localizer.PropertyChanged += (_, e) => notifications.Add(e.PropertyName);

        localizer.SetLanguage("sk");

        Assert.That(cultureChanges, Is.EqualTo(1));
        Assert.That(notifications, Does.Contain("Item[]"));

        localizer.SetLanguage("sk");

        Assert.That(cultureChanges, Is.EqualTo(1), "Selecting the same language again changes nothing.");
    }

    [Test]
    public void NullLanguageFollowsTheSystemLanguage()
    {
        CultureInfo original = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("cs-CZ");
            LocalizationService localizer = new();

            localizer.SetLanguage(null);

            Assert.That(localizer.Culture.TwoLetterISOLanguageName, Is.EqualTo("cs"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = original;
        }
    }
}
