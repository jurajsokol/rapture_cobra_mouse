using Avalonia.Media;
using NUnit.Framework;
using Rapture.Core;
using Rapture.Desktop.ViewModels;
using System.Runtime.CompilerServices;

namespace Rapture.Tests;

public class MouseProfileTests
{
    [Test]
    public async Task ProfileSwitchSendsOnlyTheProfileReport()
    {
        List<string> actions = [];
        CobraLightingController controller = new(_ => new RecordingConnection(actions), (duration, _) =>
        {
            actions.Add($"delay:{duration.TotalMilliseconds}");
            return Task.CompletedTask;
        });

        await controller.SwitchProfileAsync(new CobraDeviceInfo("test-fa60", 0xfa60, 0x1101, 134), 4);

        Assert.That(actions, Is.EqualTo(new[] { "0C040405", "delay:400", "dispose" }));
    }

    [TestCase("0300800100", 1)]
    [TestCase("0300800500", 5)]
    [TestCase("0300800600", 0)]
    [TestCase("0300800101", 0)]
    [TestCase("0300400105", 0)]
    public void ProfileNotificationUsesTheProfileEventAndValidatesItsValue(string hex, int expected)
    {
        bool parsed = CobraProfileProtocol.TryParseActiveProfile(Convert.FromHexString(hex), out int profile);
        Assert.That(parsed, Is.EqualTo(expected != 0));
        Assert.That(profile, Is.EqualTo(expected));
    }

    [Test]
    public async Task ProfilePageSeparatesTheActiveProfileFromASelectionUntilApplySucceeds()
    {
        List<int> sent = [];
        StubCobraDeviceService service = new()
        {
            WatchDevice = (_, token) => ReportProfileAsync(token),
            SwitchProfile = (_, profile, _) =>
            {
                sent.Add(profile);
                return sent.Count == 1 ? Task.FromException(new IOException("Write failed.")) : Task.CompletedTask;
            }
        };
        using MainWindowViewModel model = MainWindowViewModelFactory.Create(service);
        model.Session.SelectedDevice = new CobraDeviceInfo("test-fa60", 0xfa60, 0x1101, 134);
        model.SelectedPage = AppPage.Profiles;

        Assert.That(model.Session.Profiles.Where(profile => profile.IsActive).Select(profile => profile.Number),
            Is.EqualTo(new[] { 2 }));
        Assert.That(model.ProfilesPage.HasPendingProfileSwitch, Is.False);
        Assert.That(model.ProfilesPage.ApplyProfileSwitchCommand.CanExecute(null), Is.False);

        model.ProfilesPage.PendingActiveProfile = model.Session.Profiles[3];
        Assert.That(model.ProfilesPage.HasPendingProfileSwitch, Is.True);
        Assert.That(model.ProfilesPage.ApplyProfileSwitchCommand.CanExecute(null), Is.True);
        Assert.That(model.Session.ActiveProfile?.Number, Is.EqualTo(2));
        Assert.That(sent, Is.Empty);

        await model.ProfilesPage.ApplyProfileSwitchCommand.ExecuteAsync(null);
        Assert.That(model.Session.HasError, Is.True);
        Assert.That(model.ProfilesPage.HasPendingProfileSwitch, Is.True);
        Assert.That(model.Session.ActiveProfile?.Number, Is.EqualTo(2));

        await model.ProfilesPage.ApplyProfileSwitchCommand.ExecuteAsync(null);
        Assert.That(sent, Is.EqualTo(new[] { 4, 4 }));
        Assert.That(model.ProfilesPage.HasPendingProfileSwitch, Is.False);
        Assert.That(model.Session.Profiles.Where(profile => profile.IsActive).Select(profile => profile.Number),
            Is.EqualTo(new[] { 4 }));
        Assert.That(model.Session.SelectedProfile?.Number, Is.EqualTo(1));

        static async IAsyncEnumerable<CobraDeviceStatus> ReportProfileAsync(
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            yield return new CobraDeviceStatus(ActiveProfile: 2);
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    [TestCase(5)]
    public async Task BothReportsTargetTheSelectedProfile(int profile)
    {
        List<string> actions = [];
        CobraLightingController controller = new(_ => new RecordingConnection(actions), (duration, _) =>
        {
            actions.Add($"delay:{duration.TotalMilliseconds}");
            return Task.CompletedTask;
        });

        await controller.ApplyLightingAsync(new CobraDeviceInfo("test-fa60", 0xfa60, 0x1101, 134),
            new CobraLightingSettings(CobraLightingMode.Breathing, new RgbColor(255, 180, 0), profile: profile));

        Assert.That(actions, Is.EqualTo(new[]
        {
            $"0C04{profile:X2}05", "delay:400", $"050D{profile:X2}020708FFB40001010000", "delay:400", "dispose"
        }));
    }

    [TestCase(-1)]
    [TestCase(0)]
    [TestCase(6)]
    [TestCase(256)]
    public void InvalidProfileCannotReachEitherReport(int profile)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CobraLightingSettings(CobraLightingMode.Breathing, default, profile: profile));
        Assert.Throws<ArgumentOutOfRangeException>(() => CobraLightingProtocol.CreatePreparationReport(profile));
    }

    [Test]
    public async Task SwitchingProfilesRetainsIndependentSelectionsWithoutSending()
    {
        List<CobraLightingSettings> sent = [];
        StubCobraDeviceService service = new()
        {
            ApplyLighting = (_, settings, _) =>
            {
                sent.Add(settings);
                return Task.CompletedTask;
            }
        };
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(service);
        viewModel.Session.SelectedDevice = new CobraDeviceInfo("test-fa60", 0xfa60, 0x1101, 134);

        Assert.That(viewModel.Session.Profiles.Select(profile => profile.Number), Is.EqualTo(new[] { 1, 2, 3, 4, 5 }));
        foreach (MouseProfileOption profile in viewModel.Session.Profiles)
        {
            viewModel.Session.SelectedProfile = profile;
            viewModel.LightingPage.SelectedLightingMode = viewModel.LightingPage.LightingModes.Single(mode => mode.Mode == CobraLightingMode.Static);
            viewModel.LightingPage.SelectedColor = Color.FromRgb((byte)profile.Number, 20, 30);
            viewModel.LightingPage.Brightness = profile.Number;
            viewModel.LightingPage.Speed = profile.Number + 1;
            viewModel.LightingPage.SelectedLightingDirection = viewModel.LightingPage.LightingDirections[profile.Number % 2];
        }
        Assert.That(sent, Is.Empty);

        foreach (MouseProfileOption profile in viewModel.Session.Profiles)
        {
            viewModel.Session.SelectedProfile = profile;
            Assert.That(viewModel.LightingPage.LightingDescription, Does.Contain($"profile {profile.Number}"));
            await viewModel.LightingPage.ApplyCommand.ExecuteAsync(null);
            Assert.That(sent[^1], Is.EqualTo(new CobraLightingSettings(CobraLightingMode.Static,
                new RgbColor((byte)profile.Number, 20, 30), profile.Number, profile.Number + 1, profile.Number,
                direction: profile.Number % 2)));
            Assert.That(viewModel.Session.Status, Does.Contain($"profile {profile.Number}"));
        }
    }

    [Test]
    public async Task InFlightUpdateRetainsProfileSnapshotAndMissingProfileDisablesApply()
    {
        TaskCompletionSource completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        CobraLightingSettings? sent = null;
        StubCobraDeviceService service = new()
        {
            ApplyLighting = (_, settings, _) =>
            {
                sent = settings;
                return completion.Task;
            }
        };
        using MainWindowViewModel viewModel = MainWindowViewModelFactory.Create(service);
        viewModel.Session.SelectedDevice = new CobraDeviceInfo("test-fa60", 0xfa60, 0x1101, 134);
        viewModel.Session.SelectedProfile = new MouseProfileOption(4, "Profile 4");

        Task apply = viewModel.LightingPage.ApplyCommand.ExecuteAsync(null);
        Assert.That(viewModel.Session.IsBusy, Is.True);
        viewModel.Session.SelectedProfile = viewModel.Session.Profiles[1];
        completion.SetResult();
        await apply.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(sent?.Profile, Is.EqualTo(4));
        Assert.That(viewModel.Session.Status, Does.Contain("profile 4"));

        int notifications = 0;
        viewModel.LightingPage.ApplyCommand.CanExecuteChanged += (_, _) => notifications++;
        viewModel.Session.SelectedProfile = null;
        Assert.That(viewModel.LightingPage.ApplyCommand.CanExecute(null), Is.False);
        Assert.That(viewModel.LightingPage.LightingDescription, Is.EqualTo("Choose a target profile."));
        viewModel.Session.SelectedProfile = viewModel.Session.Profiles[0];
        Assert.That(viewModel.LightingPage.ApplyCommand.CanExecute(null), Is.True);
        Assert.That(notifications, Is.GreaterThanOrEqualTo(2));
    }
}
