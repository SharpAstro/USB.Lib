using System.Globalization;

namespace SharpAstro.Usb.Linux;

/// <summary>
/// The kernel's USB devices from sysfs. A name there is the socket: <c>usb1</c> is the root hub of bus 1, <c>1-2</c> what is
/// in its port 2, <c>1-2.3</c> what is in port 3 of the hub there. A name with a colon is one interface of a device.
/// </summary>
internal sealed class LinuxUsbBackend(ILinuxFileSystem fs, TimeProvider time) : IUsbBackend
{
    private const string DevicesDirectory = "/sys/bus/usb/devices";

    public IReadOnlyList<UsbDevice> ReadDevices()
    {
        var devices = new List<UsbDevice>();
        foreach (var name in fs.List(DevicesDirectory))
        {
            if (!name.Contains(':') && Describe(name) is { } device)
            {
                devices.Add(device);
            }
        }
        return devices;
    }

    /// <summary>The kernel keeps nothing about a device that is gone.</summary>
    public DateTimeOffset? LastRemovalOf(string instanceId) => null;

    public IAsyncDisposable Subscribe(Action changed, Action<Exception> failed) => UeventSubscription.Start(changed, failed);

    private UsbDevice? Describe(string name)
    {
        var directory = $"{DevicesDirectory}/{name}";
        // Every device has both. One without them has left since the list was made.
        if (fs.InodeOf(directory) is not { } inode || Hex(fs.ReadText($"{directory}/idVendor")) is not { } vendorId)
        {
            return null;
        }
        var (parent, port) = Socket(name);
        var device = new UsbDevice(name)
        {
            VendorId = vendorId,
            ProductId = Hex(fs.ReadText($"{directory}/idProduct")),
            Product = fs.ReadText($"{directory}/product"),
            SerialNumber = fs.ReadText($"{directory}/serial"),
            ParentInstanceId = parent,
            Port = port,
            LocationPath = fs.ResolveLink(directory),
            IsHub = fs.ReadText($"{directory}/bDeviceClass") == "09",
            ArrivedAt = ArrivedAt(directory),
            // sysfs numbers all it adds from one running count, so the same device in the same socket gets another one. Not
            // devnum: every root hub has 1, and a controller that comes back counts what is on it from 2 again.
            Attachment = inode.ToString(CultureInfo.InvariantCulture),
        };
        // Another inode by now: a second device is in the socket, and this describes half of each. Left out, the first is
        // reported as gone, and the second is found by the read that its own arrival asks for.
        return fs.InodeOf(directory) == inode ? device : null;
    }

    /// <summary>
    /// The hub a name's device is plugged into, and the port. <c>1-2.3</c> is in port 3 of <c>1-2</c>, which is in port 2 of
    /// <c>usb1</c>.
    /// </summary>
    internal static (string? Parent, int? Port) Socket(string name)
    {
        var dash = name.IndexOf('-');
        if (dash < 0)
        {
            return (null, null);
        }
        var dot = name.LastIndexOf('.');
        var parent = dot < 0 ? $"usb{name[..dash]}" : name[..dot];
        var port = name.AsSpan((dot < 0 ? dash : dot) + 1);
        return (parent, int.TryParse(port, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null);
    }

    /// <summary>The kernel says how long a device has been connected, in milliseconds, where it is built with power management.</summary>
    private DateTimeOffset? ArrivedAt(string directory)
        => long.TryParse(fs.ReadText($"{directory}/power/connected_duration"), NumberStyles.None, CultureInfo.InvariantCulture, out var milliseconds)
            ? time.GetUtcNow() - TimeSpan.FromMilliseconds(milliseconds)
            : null;

    private static ushort? Hex(string? text)
        => ushort.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value) ? value : null;
}
