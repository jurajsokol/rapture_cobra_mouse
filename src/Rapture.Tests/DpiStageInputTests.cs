using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.Localization;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public class DpiStageInputTests
{
    private static DpiStageViewModel CreateStage(int dpi = 800) => new(1, dpi, new LocalizationService());

    [TestCase(100, 100, 200)]
    [TestCase(5000, 4900, 5200)]
    [TestCase(5200, 5000, 5400)]
    [TestCase(10000, 9800, 10000)]
    public void DialButtonsFollowSupportedSteps(int start, int previous, int next)
    {
        DpiStageViewModel stage = CreateStage(start);
        stage.DecreaseCommand.Execute(null);
        Assert.That(stage.Dpi, Is.EqualTo(previous));
        stage.Reset();
        stage.IncreaseCommand.Execute(null);
        Assert.That(stage.Dpi, Is.EqualTo(next));
    }

    [Test]
    public void DisablingSelectedStageReturnsToAnEnabledStage()
    {
        using MainWindowViewModel window = MainWindowViewModelFactory.Create(new StubCobraDeviceService());
        window.Session.SelectedDevice = new CobraDeviceInfo("test-fa60", 0xfa60, 0x1101, 134);
        PerformancePageViewModel page = window.PerformancePage;
        DpiStageViewModel optional = page.DpiStages[^1];
        optional.IsStageEnabled = true;
        page.SelectedDpiStage = optional;
        page.DpiStages[^2].IsStageEnabled = true;
        Assert.That(page.SelectedDpiStage, Is.SameAs(optional));
        optional.IsStageEnabled = false;
        Assert.That(page.SelectedDpiStage, Is.SameAs(page.EnabledDpiStages[0]));
    }

    [TestCase(100, 100)]
    [TestCase(10000, 10000)]
    [TestCase(1549, 1500)]
    [TestCase(1550, 1600)]
    [TestCase(5000, 5000)]
    [TestCase(5100, 5200)]
    [TestCase(5299, 5200)]
    [TestCase(5300, 5400)]
    [TestCase(9999, 10000)]
    [TestCase(0, 100)]
    [TestCase(-400, 100)]
    [TestCase(26000, 10000)]
    public void SnapsToTheNearestSupportedValue(int value, int expected)
    {
        Assert.That(DpiStageViewModel.Snap(value), Is.EqualTo(expected));
    }

    [Test]
    public void EverySnappedValueIsASliderTickTheProtocolAccepts()
    {
        for (int value = 0; value <= 11000; value += 37)
        {
            int snapped = DpiStageViewModel.Snap(value);
            Assert.That(DpiStageViewModel.Ticks, Does.Contain((double)snapped));
            Assert.DoesNotThrow(() => CobraDpiProtocol.CreateReport(1, [snapped, 800, 800, 800, 800]), value.ToString());
        }
    }

    [Test]
    public void InputStartsWithTheStageValue()
    {
        DpiStageViewModel stage = CreateStage(1200);

        Assert.That(stage.DpiInput, Is.EqualTo("1200"));
    }

    [Test]
    public void CommittedNumberSetsTheSnappedValue()
    {
        DpiStageViewModel stage = CreateStage();

        stage.DpiInput = "5100";

        Assert.That(stage.Dpi, Is.EqualTo(5200));
        Assert.That(stage.DpiInput, Is.EqualTo("5200"));
        Assert.That(stage.HasEdits, Is.True);
    }

    [TestCase("99999", 10000)]
    [TestCase("20", 100)]
    [TestCase(" 1600 ", 1600)]
    public void CommittedNumberIsClampedToTheRange(string text, int expected)
    {
        DpiStageViewModel stage = CreateStage();

        stage.CommitDpiInputCommand.Execute(text);

        Assert.That(stage.Dpi, Is.EqualTo(expected));
        Assert.That(stage.DpiInput, Is.EqualTo(expected.ToString()));
    }

    [TestCase("")]
    [TestCase("abc")]
    [TestCase("1.5k")]
    [TestCase(null)]
    public void TextThatIsNotANumberRestoresTheCurrentValue(string? text)
    {
        DpiStageViewModel stage = CreateStage(1200);

        stage.CommitDpiInputCommand.Execute(text);

        Assert.That(stage.Dpi, Is.EqualTo(1200));
        Assert.That(stage.DpiInput, Is.EqualTo("1200"));
        Assert.That(stage.HasEdits, Is.False);
    }

    [Test]
    public void SliderChangesUpdateTheInput()
    {
        DpiStageViewModel stage = CreateStage();

        stage.Dpi = 6400;

        Assert.That(stage.DpiInput, Is.EqualTo("6400"));
    }

    [Test]
    public void ResetRestoresTheInput()
    {
        DpiStageViewModel stage = CreateStage();
        stage.DpiInput = "3000";

        stage.Reset();

        Assert.That(stage.Dpi, Is.EqualTo(800));
        Assert.That(stage.DpiInput, Is.EqualTo("800"));
    }
}
