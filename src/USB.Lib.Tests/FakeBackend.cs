namespace SharpAstro.Usb.Tests;

/// <summary>A bus a test plugs things into. <see cref="Notify"/> is the system saying that something may have changed.</summary>
internal sealed class FakeBackend : IUsbBackend, IAsyncDisposable
{
    private Action? _changed;
    private Action<Exception>? _failed;

    public Dictionary<string, UsbDevice> Attached { get; } = new Dictionary<string, UsbDevice>(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, DateTimeOffset> Removals { get; } = new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);

    public int Reads { get; private set; }

    /// <summary>Runs at the start of every read.</summary>
    public Action? OnRead { get; set; }

    public bool IsSubscribed => _changed is not null;

    public void Plug(params ReadOnlySpan<UsbDevice> devices)
    {
        foreach (var device in devices)
        {
            Attached[device.InstanceId] = device;
        }
    }

    public void Notify() => _changed?.Invoke();

    public void Fail(Exception exception) => _failed?.Invoke(exception);

    public IReadOnlyList<UsbDevice> ReadDevices()
    {
        Reads++;
        OnRead?.Invoke();
        return [.. Attached.Values];
    }

    public DateTimeOffset? LastRemovalOf(string instanceId) => Removals.TryGetValue(instanceId, out var at) ? at : null;

    public IAsyncDisposable Subscribe(Action changed, Action<Exception> failed)
    {
        _changed = changed;
        _failed = failed;
        return this;
    }

    public ValueTask DisposeAsync()
    {
        _changed = null;
        _failed = null;
        return ValueTask.CompletedTask;
    }
}

/// <summary>The bench this library was written for: a camera and a power box's controller on a hub in the box.</summary>
internal static class Rig
{
    public static readonly DateTimeOffset Start = new DateTimeOffset(2026, 10, 21, 7, 0, 0, TimeSpan.Zero);

    public static UsbDevice Root { get; } = new UsbDevice("usb1") { IsHub = true, Attachment = "1" };

    public static UsbDevice Hub { get; } = new UsbDevice("1-2")
    {
        VendorId = 0x2109, ProductId = 0x2817, Product = "USB2.0 Hub", IsHub = true, ParentInstanceId = "usb1", Port = 2, Attachment = "2", ArrivedAt = Start,
    };

    public static UsbDevice Camera { get; } = new UsbDevice("1-2.1")
    {
        VendorId = 0x04A9, ProductId = 0x3215, Product = "Canon Digital Camera", ParentInstanceId = "1-2", Port = 1, Attachment = "3", ArrivedAt = Start,
    };

    public static UsbDevice PowerBox { get; } = new UsbDevice("1-2.4")
    {
        VendorId = 0x1A86, ProductId = 0x7523, Product = "USB Serial", ParentInstanceId = "1-2", Port = 4, Attachment = "4", ArrivedAt = Start,
    };

    /// <summary>The same device in the same socket, attached again.</summary>
    public static UsbDevice Again(UsbDevice device, string attachment, DateTimeOffset? at) => device with { Attachment = attachment, ArrivedAt = at };
}
