using Shouldly;
using Xunit;

namespace SharpAstro.Usb.Tests;

public sealed class UsbTreeTests
{
    [Fact]
    public void ADeviceKnowsItsHubsAndAHubItsPortsInOrder()
    {
        var tree = new UsbTree([Rig.PowerBox, Rig.Camera, Rig.Hub, Rig.Root]);

        tree.Roots.ShouldBe([Rig.Root]);
        tree.Devices.ShouldBe([Rig.Root, Rig.Hub, Rig.Camera, Rig.PowerBox]);
        tree.ChildrenOf(Rig.Hub).ShouldBe([Rig.Camera, Rig.PowerBox]);
        tree.ChildrenOf(Rig.Camera).ShouldBeEmpty();
        tree.HubsAbove(Rig.Camera).ShouldBe([Rig.Hub, Rig.Root]);
        tree.ParentOf(Rig.Root).ShouldBeNull();
    }

    [Fact]
    public void AnInstanceIdIsComparedWithoutCase()
        => new UsbTree([new UsbDevice(@"USB\VID_04A9&PID_3215\ABC")]).Find(@"usb\vid_04a9&pid_3215\abc").ShouldNotBeNull();

    [Fact]
    public void ADeviceWhoseHubWasNotReadIsStillListed()
    {
        var tree = new UsbTree([Rig.Root, Rig.Camera]);

        tree.Devices.ShouldBe([Rig.Camera, Rig.Root], ignoreOrder: true);
        tree.HubsAbove(Rig.Camera).ShouldBeEmpty();
    }

    [Fact]
    public void ADeviceWithNoNameIsCalledByItsIds()
    {
        new UsbDevice("1-1") { VendorId = 0x04A9, ProductId = 0x3215 }.DisplayName.ShouldBe("USB device 04a9:3215");
        new UsbDevice("usb1").DisplayName.ShouldBe("usb1");
    }
}
