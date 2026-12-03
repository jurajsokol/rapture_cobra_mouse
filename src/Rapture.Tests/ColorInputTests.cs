using NUnit.Framework;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public class ColorInputTests
{
    [Test]
    public void ValidHexInputUpdatesTheColor()
    {
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService());

        viewModel.HexInput = "#22D3EE";

        Assert.That(viewModel.IsHexInputInvalid, Is.False);
        Assert.That(viewModel.HexColor, Is.EqualTo("#22D3EE"));
        Assert.That(viewModel.SelectedColorPreset?.Name, Is.EqualTo("Cyan"));
    }

    [TestCase("")]
    [TestCase("#12")]
    [TestCase("#GGGGGG")]
    public void InvalidHexInputKeepsTheLastValidColor(string input)
    {
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService());

        viewModel.HexInput = input;

        Assert.That(viewModel.IsHexInputInvalid, Is.True);
        Assert.That(viewModel.HexColor, Is.EqualTo("#FFB400"));
        Assert.That(viewModel.HexInput, Is.EqualTo(input));
    }

    [Test]
    public void ChoosingAPresetUpdatesTheHexInput()
    {
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService());

        viewModel.SelectedColorPreset = viewModel.ColorPresets.Single(preset => preset.Name == "Violet");

        Assert.That(viewModel.HexColor, Is.EqualTo("#8B5CF6"));
        Assert.That(viewModel.HexInput, Is.EqualTo("#8B5CF6"));
        Assert.That(viewModel.SelectedColorPreset?.Name, Is.EqualTo("Violet"));
    }

    [Test]
    public void CustomColorHasNoPreset()
    {
        using MainWindowViewModel viewModel = new(new StubCobraDeviceService());

        viewModel.ChoosePresetCommand.Execute("#123456");

        Assert.That(viewModel.SelectedColorPreset, Is.Null);
    }
}
