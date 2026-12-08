using NUnit.Framework;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public class ColorInputTests
{
    [Test]
    public void ValidHexInputUpdatesTheColor()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());

        viewModel.LightingPage.HexInput = "#22D3EE";

        Assert.That(viewModel.LightingPage.IsHexInputInvalid, Is.False);
        Assert.That(viewModel.LightingPage.HexColor, Is.EqualTo("#22D3EE"));
        Assert.That(viewModel.LightingPage.SelectedColorPreset?.Name, Is.EqualTo("Cyan"));
    }

    [TestCase("")]
    [TestCase("#12")]
    [TestCase("#GGGGGG")]
    public void InvalidHexInputKeepsTheLastValidColor(string input)
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());

        viewModel.LightingPage.HexInput = input;

        Assert.That(viewModel.LightingPage.IsHexInputInvalid, Is.True);
        Assert.That(viewModel.LightingPage.HexColor, Is.EqualTo("#FFB400"));
        Assert.That(viewModel.LightingPage.HexInput, Is.EqualTo(input));
    }

    [Test]
    public void ChoosingAPresetUpdatesTheHexInput()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());

        viewModel.LightingPage.SelectedColorPreset = viewModel.LightingPage.ColorPresets.Single(preset => preset.Name == "Violet");

        Assert.That(viewModel.LightingPage.HexColor, Is.EqualTo("#8B5CF6"));
        Assert.That(viewModel.LightingPage.HexInput, Is.EqualTo("#8B5CF6"));
        Assert.That(viewModel.LightingPage.SelectedColorPreset?.Name, Is.EqualTo("Violet"));
    }

    [Test]
    public void CustomColorHasNoPreset()
    {
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(new StubCobraDeviceService());

        viewModel.LightingPage.ChoosePresetCommand.Execute("#123456");

        Assert.That(viewModel.LightingPage.SelectedColorPreset, Is.Null);
    }
}
