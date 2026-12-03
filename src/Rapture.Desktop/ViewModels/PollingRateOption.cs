namespace Rapture.Desktop.ViewModels;

public sealed record PollingRateOption(int RateHz)
{
    public string Name => $"{RateHz} Hz";
}
