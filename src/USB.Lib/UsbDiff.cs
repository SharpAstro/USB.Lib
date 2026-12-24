namespace SharpAstro.Usb;

/// <summary>What came and went between two reads of the tree. Pure.</summary>
internal static class UsbDiff
{
    /// <summary>
    /// Removals first, each hub after what hung off it, then arrivals, each hub before what hangs off it. A device in both
    /// trees that was attached again in between is one of each.
    /// </summary>
    public static IEnumerable<(UsbChangeKind Kind, UsbDevice Device)> Compare(UsbTree before, UsbTree after)
    {
        foreach (var device in before.Devices.Reverse())
        {
            if (after.Find(device.InstanceId) is not { } now || WasAttachedAgain(device, now))
            {
                yield return (UsbChangeKind.Left, device);
            }
        }
        foreach (var device in after.Devices)
        {
            if (before.Find(device.InstanceId) is not { } was || WasAttachedAgain(was, device))
            {
                yield return (UsbChangeKind.Arrived, device);
            }
        }
    }

    /// <summary>
    /// The latest <paramref name="left"/> can have been gone by, as far as the new tree tells: it, or a hub it hung off, was
    /// attached again at that time, or by <paramref name="seenAt"/> where the system does not say when. Null when none of them
    /// is back.
    /// </summary>
    public static DateTimeOffset? GoneBy(UsbDevice left, UsbTree before, UsbTree after, DateTimeOffset seenAt)
        => before.HubsAbove(left).Prepend(left)
            .Min(was => after.Find(was.InstanceId) is { } now && WasAttachedAgain(was, now) ? now.ArrivedAt ?? seenAt : (DateTimeOffset?)null);

    /// <summary>
    /// Told by the <see cref="UsbDevice.Attachment"/>, except for a device whose driver was being installed: Windows gives it a
    /// new one when it starts it afterwards. One that really was pulled and put back in those tenths of a second is not told
    /// from that, and nothing can have been using it yet.
    /// </summary>
    private static bool WasAttachedAgain(UsbDevice was, UsbDevice now) => now.Attachment != was.Attachment && !was.IsBeingInstalled;
}
