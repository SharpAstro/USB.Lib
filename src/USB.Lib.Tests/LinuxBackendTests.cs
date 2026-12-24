using SharpAstro.Usb.Linux;
using Shouldly;
using Xunit;

namespace SharpAstro.Usb.Tests;

public sealed class LinuxBackendTests
{
    private static readonly DateTimeOffset Now = Rig.Start.AddHours(1);

    private readonly FakeSys _sys = new FakeSys
    {
        ["usb1/idVendor"] = "1d6b", ["usb1/idProduct"] = "0002", ["usb1/devnum"] = "1", ["usb1/bDeviceClass"] = "09", ["usb1/product"] = "xHCI Host Controller",
        ["1-2/idVendor"] = "2109", ["1-2/idProduct"] = "2817", ["1-2/devnum"] = "2", ["1-2/bDeviceClass"] = "09",
        ["1-2.4/idVendor"] = "04a9", ["1-2.4/idProduct"] = "3215", ["1-2.4/devnum"] = "7", ["1-2.4/bDeviceClass"] = "00",
        ["1-2.4/product"] = "Canon Digital Camera", ["1-2.4/serial"] = "0123456789AB", ["1-2.4/power/connected_duration"] = "90000",
        ["1-2.4:1.0/bInterfaceClass"] = "06",
        Inodes = { ["usb1"] = 4100, ["1-2"] = 4200, ["1-2.4"] = 4300 },
    };

    private UsbTree Read() => new UsbTree(new LinuxUsbBackend(_sys, new StoppedClock(Now)).ReadDevices());

    [Fact]
    public void SysfsNamesAreTheTree()
    {
        var tree = Read();

        tree.Devices.Select(d => d.InstanceId).ShouldBe(["usb1", "1-2", "1-2.4"]);
        tree.Devices.Select(d => d.IsHub).ShouldBe([true, true, false]);
        tree.Devices.Select(d => d.Port).ShouldBe([null, 2, 4]);
    }

    [Fact]
    public void ADeviceIsDescribedByItsFiles()
    {
        var camera = Read().Find("1-2.4").ShouldNotBeNull();

        camera.VendorId.ShouldBe((ushort)0x04A9);
        camera.ProductId.ShouldBe((ushort)0x3215);
        camera.Product.ShouldBe("Canon Digital Camera");
        camera.SerialNumber.ShouldBe("0123456789AB");
        camera.ArrivedAt.ShouldBe(Now.AddSeconds(-90));
        camera.Attachment.ShouldBe("4300");
        camera.LocationPath.ShouldBe("/sys/devices/1-2.4");
    }

    [Fact]
    public void ADeviceThatIsLeavingIsLeftOut()
    {
        // The directory still stands for a moment after the files in it are gone.
        _sys.Remove("1-2.4/idVendor");

        Read().Find("1-2.4").ShouldBeNull();
    }

    [Theory]
    [InlineData("usb1")]
    [InlineData("1-2")]
    public void ADeviceThatCameBackWithTheSameNumberWasAttachedAgain(string name)
    {
        // A controller that is taken from its driver and given back has the same bus number, its root hub is device 1 again,
        // and the first device on it device 2. Only the directory is another one.
        var before = Read();
        _sys.Inodes[name] = 5000;

        UsbDiff.Compare(before, Read()).Select(c => (c.Kind, c.Device.InstanceId))
            .ShouldBe([(UsbChangeKind.Left, name), (UsbChangeKind.Arrived, name)]);
    }

    [Fact]
    public void ASocketThatChangesHandsDuringTheReadIsLeftToTheNextOne()
    {
        _sys.OnReadText = file =>
        {
            if (file == "1-2.4/serial")
            {
                _sys.Inodes["1-2.4"] = 5000;
            }
        };

        Read().Find("1-2.4").ShouldBeNull();
        Read().Find("1-2.4").ShouldNotBeNull().Attachment.ShouldBe("5000");
    }

    [Theory]
    [InlineData("usb3", null, null)]
    [InlineData("3-1", "usb3", 1)]
    [InlineData("10-12.3", "10-12", 3)]
    [InlineData("1-2.3.14", "1-2.3", 14)]
    public void ANameSaysTheHubAndThePort(string name, string? parent, int? port)
        => LinuxUsbBackend.Socket(name).ShouldBe((parent, port));

    [Theory]
    [InlineData("add@/devices/pci0000:00/usb1/1-2\0ACTION=add\0SUBSYSTEM=usb\0DEVTYPE=usb_device\0SEQNUM=1\0", true)]
    [InlineData("add@/devices/pci0000:00/usb1/1-2/1-2:1.0\0ACTION=add\0SUBSYSTEM=usb\0DEVTYPE=usb_interface\0", false)]
    [InlineData("add@/devices/x\0ACTION=add\0SUBSYSTEM=usbmisc\0DEVTYPE=usb_device\0", false)]
    [InlineData("add@/devices/x\0ACTION=add\0SUBSYSTEM=block\0DEVTYPE=disk\0", false)]
    [InlineData("libudev\0\u0001\u0002SUBSYSTEM=usb\0DEVTYPE=usb_device", true)]
    [InlineData("", false)]
    public void OnlyAWholeUsbDeviceCounts(string message, bool expected)
        => Uevent.IsUsbDevice(System.Text.Encoding.ASCII.GetBytes(message)).ShouldBe(expected);

    /// <summary><c>/sys/bus/usb/devices</c>, as "device/file" and the file's text.</summary>
    private sealed class FakeSys : Dictionary<string, string>, ILinuxFileSystem
    {
        private const string Root = "/sys/bus/usb/devices";

        /// <summary>The inode number of each device's directory, by the device's name.</summary>
        public Dictionary<string, ulong> Inodes { get; } = new Dictionary<string, ulong>();

        /// <summary>Runs before a file is read, with "device/file".</summary>
        public Action<string>? OnReadText { get; set; }

        public IEnumerable<string> List(string directory)
            => directory == Root ? Keys.Select(key => key[..key.IndexOf('/')]).Append("1-2.4").Distinct() : [];

        public string? ResolveLink(string path) => path.Replace(Root, "/sys/devices");

        public string? ReadText(string path)
        {
            var file = path[(Root.Length + 1)..];
            OnReadText?.Invoke(file);
            return this.GetValueOrDefault(file);
        }

        public ulong? InodeOf(string path) => Inodes.TryGetValue(path[(Root.Length + 1)..], out var inode) ? inode : null;
    }

    private sealed class StoppedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
