using NUnit.Framework;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public class PollingRateOptionTests
{
    [Test]
    public void OffersEverySupportedRateWithItsReportInterval()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());

        Assert.That(viewModel.PerformancePage.PollingRates.Select(rate => rate.RateHz), Is.EqualTo(new[] { 125, 250, 500, 1000 }));
        Assert.That(viewModel.PerformancePage.PollingRates.Select(rate => rate.IntervalMilliseconds), Is.EqualTo(new[] { 8, 4, 2, 1 }));
        Assert.That(viewModel.PerformancePage.PollingRates.Select(rate => rate.Name),
            Is.EqualTo(new[] { "125 Hz", "250 Hz", "500 Hz", "1000 Hz" }));
    }

    [Test]
    public void DescriptionsStateTheReportInterval()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());

        Assert.That(viewModel.PerformancePage.PollingRates.Select(rate => rate.Description), Is.EqualTo(new[]
        {
            "Reports every 8 ms · fewest updates",
            "Reports every 4 ms",
            "Reports every 2 ms · balanced",
            "Reports every 1 ms · smoothest tracking"
        }));
    }

    [Test]
    public void OptionsAreEqualByRate()
    {
        PollingRateOption first = new(500, "a");
        PollingRateOption second = new(500, "b");

        Assert.That(first, Is.EqualTo(second));
        Assert.That(first.GetHashCode(), Is.EqualTo(second.GetHashCode()));
        Assert.That(first, Is.Not.EqualTo(new PollingRateOption(1000, "a")));
    }
}
