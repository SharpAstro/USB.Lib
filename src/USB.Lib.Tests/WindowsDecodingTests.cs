using System.Buffers.Binary;
using System.Runtime.InteropServices;
using SharpAstro.Usb.Windows;
using Shouldly;
using Xunit;

namespace SharpAstro.Usb.Tests;

public sealed class WindowsDecodingTests
{
    [Theory]
    [InlineData(@"USB\VID_174C&PID_55AA\MSFT30123456789012", 0x174C, 0x55AA, "MSFT30123456789012", false, false)]
    [InlineData(@"USB\VID_05E3&PID_0608\5&1739FE0B&0&9", 0x05E3, 0x0608, null, false, false)]
    [InlineData(@"USB\VID_1462&PID_7D18&MI_00\6&2A3B4C5D&0&0000", 0x1462, 0x7D18, null, true, false)]
    [InlineData(@"USB\ROOT_HUB30\4&2C2281C&0&0", null, null, null, false, true)]
    [InlineData(@"usb\vid_04a9&pid_3215\6&1&0&2", 0x04A9, 0x3215, null, false, false)]
    public void AnInstanceIdSaysWhatTheDeviceIs(string text, int? vendor, int? product, string? serial, bool isInterface, bool isRootHub)
    {
        UsbInstanceId.TryParse(text, out var id).ShouldBeTrue();

        ((int?)id.VendorId).ShouldBe(vendor);
        ((int?)id.ProductId).ShouldBe(product);
        id.SerialNumber.ShouldBe(serial);
        id.IsInterface.ShouldBe(isInterface);
        id.IsRootHub.ShouldBe(isRootHub);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(@"PCI\VEN_8086&DEV_06ED\3&11583659&0&A0")]
    [InlineData(@"USBSTOR\DISK&VEN_WD\575844324531313245313052&0")]
    [InlineData(@"USB\VID_04A9")]
    public void AnotherBusIsNotUsb(string? text) => UsbInstanceId.TryParse(text, out _).ShouldBeFalse();

    [Fact]
    public void AListOfStringsEndsAtTheEmptyOne()
    {
        DeviceProperties.Strings("USB\\A\0USB\\B\0\0left over\0").ShouldBe([@"USB\A", @"USB\B"]);
        DeviceProperties.Strings(MemoryMarshal.AsBytes("one\0".AsSpan())).ShouldBe(["one"]);
        DeviceProperties.Strings(ReadOnlySpan<byte>.Empty).ShouldBeEmpty();
    }

    [Fact]
    public void ADateThatWasNeverSetIsNoDate()
    {
        var bytes = new byte[8];
        DeviceProperties.FileTime(bytes).ShouldBeNull();
        DeviceProperties.FileTime([]).ShouldBeNull();

        BinaryPrimitives.WriteInt64LittleEndian(bytes, Rig.Start.ToFileTime());
        DeviceProperties.FileTime(bytes).ShouldBe(Rig.Start);
    }

    [Theory]
    [InlineData(true, false, 0x01806400, 1)] // a Canon EOS 6D in a socket it was never in
    [InlineData(true, false, 0, 0)] // listed, and nothing known yet
    [InlineData(false, false, 0x0180600A, 0)] // started, a moment before the install date is written
    [InlineData(false, true, 0x0180600A, 0)] // the same 6D, running
    [InlineData(false, true, 0, 0)] // pulled, and listed for a moment longer; or back in a socket it was in before
    [InlineData(false, false, 0x01806400, 28)] // no driver was found, and none is coming
    [InlineData(false, false, null, null)] // it left while it was read
    public void ADeviceIsBeingInstalledUntilWindowsHasStartedItOrGivenUp(bool expected, bool wasInstalled, int? status, int? problem)
        => DeviceProperties.IsBeingInstalled(wasInstalled, status, problem).ShouldBe(expected);

    [Theory]
    [InlineData(true, @"USB\USB20_HUB")] // the two halves of a Genesys Logic hub, 05e3:0610 and 05e3:0626, on Windows 11
    [InlineData(true, @"USB\USB30_HUB")]
    [InlineData(true, @"USB\Class_09&SubClass_00&Prot_01", @"USB\Class_09&SubClass_00", @"USB\Class_09")] // the older host stack
    [InlineData(false, @"USB\Class_08&SubClass_06&Prot_50", @"USB\Class_08&SubClass_06", @"USB\Class_08")]
    [InlineData(false)]
    public void AHubIsKnownByItsCompatibleIds(bool expected, params string[] compatibleIds)
        => DeviceProperties.IsHub(compatibleIds).ShouldBe(expected);
}
