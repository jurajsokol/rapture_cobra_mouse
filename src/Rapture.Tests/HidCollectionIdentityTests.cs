using NUnit.Framework;
using Rapture.Hid;

namespace Rapture.Tests;

public class HidCollectionIdentityTests
{
    private const string configuration = @"\\?\hid#vid_1d57&pid_fa60&mi_02&col04#8&parent1&0&0003#{guid}";

    [Test]
    public void MatchesWindowsCollectionsFromTheSameInterface()
    {
        Assert.That(HidCollectionIdentity.Matches(configuration,
            @"\\?\HID#VID_1D57&PID_FA60&MI_02&COL03#8&PARENT1&0&0002#{GUID}"), Is.True);
    }

    [TestCase(@"\\?\hid#vid_1d57&pid_fa60&mi_02&col03#8&parent2&0&0002#{guid}")]
    [TestCase(@"\\?\hid#vid_1d57&pid_fa61&mi_02&col03#8&parent1&0&0002#{guid}")]
    [TestCase(@"\\?\hid#vid_1d57&pid_fa60&mi_03&col03#8&parent1&0&0002#{guid}")]
    public void RejectsDifferentPhysicalDevicesOrInterfaces(string monitor)
    {
        Assert.That(HidCollectionIdentity.Matches(configuration, monitor), Is.False);
    }

    [Test]
    public void LinuxRequiresTheSameHidrawNode()
    {
        Assert.That(HidCollectionIdentity.Matches("/dev/hidraw3", "/dev/hidraw3"), Is.True);
        Assert.That(HidCollectionIdentity.Matches("/dev/hidraw3", "/dev/hidraw4"), Is.False);
    }
}
