namespace SharpAstro.Usb;

/// <summary>What happened to a device.</summary>
public enum UsbChangeKind
{
    /// <summary>It was already attached when the watch began.</summary>
    Present,

    /// <summary>
    /// It was plugged in, or came back after its hub or its port was reset. Its driver may still be loading, or be installed
    /// for the first time, so opening the device can fail for a moment yet.
    /// </summary>
    Arrived,

    /// <summary>It was unplugged, or dropped off the bus.</summary>
    Left,
}

/// <summary>One device's arrival or removal.</summary>
/// <param name="Kind">What happened.</param>
/// <param name="Device">The device. For <see cref="UsbChangeKind.Left"/>, as it was last read while it was attached.</param>
/// <param name="At">
/// When it happened: the time the system recorded where it records one, else when the watch saw it. A removal without a
/// record, seen only after the device or a hub above it was back, has the time of that return. See <see cref="IsSystemTime"/>.
/// </param>
/// <param name="Tree">
/// The tree with the device in it: as it is now for an arrival, as it last was for a removal. So
/// <see cref="UsbTree.HubsAbove"/> answers where a device that is gone used to hang.
/// </param>
public sealed record UsbChange(UsbChangeKind Kind, UsbDevice Device, DateTimeOffset At, UsbTree Tree)
{
    /// <summary>True when <see cref="At"/> is the system's own record, false when the watch worked it out from what it saw.</summary>
    public bool IsSystemTime { get; init; }
}
