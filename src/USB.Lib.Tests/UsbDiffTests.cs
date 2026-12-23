using Shouldly;
using Xunit;

namespace SharpAstro.Usb.Tests;

public sealed class UsbDiffTests
{
    [Fact]
    public void ADeviceStartedAfterItsDriverWasInstalledWasNotAttachedAgain()
    {
        // A Canon EOS 6D in a socket it was never in: there at 10:31:52.027, started at .351, and the cable never moved.
        var installing = Rig.Again(Rig.Camera, "5", Rig.Start.AddMilliseconds(27)) with { IsBeingInstalled = true };
        var started = Rig.Again(Rig.Camera, "6", Rig.Start.AddMilliseconds(351));

        UsbDiff.Compare(new UsbTree([installing]), new UsbTree([started])).ShouldBeEmpty();
    }

    [Fact]
    public void ADeviceThatWasRunningAndIsBeingInstalledWasAttachedAgain()
    {
        var running = Rig.Again(Rig.Camera, "6", Rig.Start);
        var back = Rig.Again(Rig.Camera, "7", Rig.Start.AddSeconds(2)) with { IsBeingInstalled = true };

        UsbDiff.Compare(new UsbTree([running]), new UsbTree([back])).Select(c => c.Kind)
            .ShouldBe([UsbChangeKind.Left, UsbChangeKind.Arrived]);
    }
}
