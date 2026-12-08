using System.ComponentModel;
using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.ViewModels;

namespace Rapture.Tests;

public class BatteryViewModelTests
{
    private static readonly CobraDeviceInfo firstDevice = new("first-fa60", 0xfa60, 0x1101, 134);
    private static readonly CobraDeviceInfo secondDevice = new("second-fa60", 0xfa60, 0x1101, 134);

    [Test]
    public async Task SelectionListensAndBatteryEventsDoNotDisableLighting()
    {
        BatteryEventSource source = new();
        StubCobraDeviceService service = new() { WatchBattery = (_, token) => source.WatchAsync(token) };
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(service);
        viewModel.Session.SelectedDevice = firstDevice;
        Assert.That(viewModel.Session.BatteryPercentage, Is.Null);
        Assert.That(viewModel.BatteryDescription, Does.Contain("Waiting"));

        Task changed = WaitForAsync(viewModel, () => viewModel.Session.IsMouseAwake == true);
        source.Publish(new CobraBatteryStatus(80, true));
        await changed;
        Assert.That(viewModel.BatteryDescription, Is.EqualTo("Battery: 80%"));
        Assert.That(viewModel.Session.IsBusy, Is.False);
        Assert.That(viewModel.LightingPage.ApplyCommand.CanExecute(null), Is.True);

        changed = WaitForAsync(viewModel, () => viewModel.Session.IsMouseAwake == false);
        source.Publish(new CobraBatteryStatus(null, false));
        await changed;
        Assert.That(viewModel.BatteryDescription, Is.EqualTo("Battery: 80% · Asleep"));

        changed = WaitForAsync(viewModel, () => viewModel.Session.BatteryPercentage == 70);
        source.Publish(new CobraBatteryStatus(70, null));
        await changed;
        Assert.That(viewModel.Session.IsMouseAwake, Is.False);
    }

    [Test]
    public async Task SelectionChangeCancelsOldListenerAndDiscardsItsLateEvents()
    {
        BatteryEventSource first = new(ignoreCancellation: true);
        BatteryEventSource second = new();
        StubCobraDeviceService service = new()
        {
            WatchBattery = (device, token) =>
                (device == firstDevice ? first : second).WatchAsync(token)
        };
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(service);
        viewModel.Session.SelectedDevice = firstDevice;
        Task changed = WaitForAsync(viewModel, () => viewModel.Session.BatteryPercentage == 100);
        first.Publish(new CobraBatteryStatus(100, true));
        await changed;
        viewModel.Session.SelectedDevice = secondDevice;
        Assert.That(first.CancellationToken.IsCancellationRequested, Is.True);
        Assert.That(viewModel.Session.BatteryPercentage, Is.Null);

        first.Publish(new CobraBatteryStatus(20, false));
        first.Complete();
        changed = WaitForAsync(viewModel, () => viewModel.Session.BatteryPercentage == 60);
        second.Publish(new CobraBatteryStatus(60, true));
        await changed;
        Assert.That(viewModel.Session.BatteryPercentage, Is.EqualTo(60));
        Assert.That(viewModel.Session.IsMouseAwake, Is.True);
    }

    [Test]
    public async Task DisconnectClearsStaleLevelWithoutBreakingApply()
    {
        BatteryEventSource source = new();
        StubCobraDeviceService service = new() { WatchBattery = (_, token) => source.WatchAsync(token) };
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(service);
        viewModel.Session.SelectedDevice = firstDevice;
        Task changed = WaitForAsync(viewModel, () => viewModel.Session.BatteryPercentage == 100);
        source.Publish(new CobraBatteryStatus(100, true));
        await changed;
        changed = WaitForAsync(viewModel, () => viewModel.Session.BatteryStatus.Contains("disconnected", StringComparison.Ordinal));
        source.Complete(new IOException("Mouse disconnected"));
        await changed;
        Assert.That(viewModel.Session.BatteryPercentage, Is.Null);
        Assert.That(viewModel.Session.IsMouseAwake, Is.Null);
        Assert.That(viewModel.BatteryDescription, Does.Contain("unavailable"));
        Assert.That(viewModel.LightingPage.ApplyCommand.CanExecute(null), Is.True);
    }

    [Test]
    public async Task RefreshRestartsListenerForTheSameDeviceAndDisposeCancelsIt()
    {
        List<BatteryEventSource> sources = [];
        StubCobraDeviceService service = new()
        {
            Discover = _ => Task.FromResult(new CobraDiscovery([firstDevice], [])),
            WatchBattery = (_, token) =>
            {
                BatteryEventSource source = new();
                sources.Add(source);
                return source.WatchAsync(token);
            }
        };
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(service);
        await viewModel.RefreshAsync();
        await viewModel.RefreshAsync();
        Assert.That(sources.Count, Is.EqualTo(2));
        Assert.That(sources[0].CancellationToken.IsCancellationRequested, Is.True);
        Assert.That(sources[1].CancellationToken.IsCancellationRequested, Is.False);
        viewModel.Dispose();
        Assert.That(sources[1].CancellationToken.IsCancellationRequested, Is.True);
    }

    private static async Task WaitForAsync(MainWindowViewModel viewModel, Func<bool> predicate)
    {
        TaskCompletionSource completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        PropertyChangedEventHandler handler = (_, _) =>
        {
            if (predicate())
            {
                completion.TrySetResult();
            }
        };
        viewModel.PropertyChanged += handler;
        try
        {
            if (predicate())
            {
                completion.TrySetResult();
            }
            await completion.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            viewModel.PropertyChanged -= handler;
        }
    }
}
