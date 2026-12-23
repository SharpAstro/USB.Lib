namespace SharpAstro.Usb;

/// <summary>What came and went between two reads of the tree. Pure.</summary>
internal static class UsbDiff
{
    /// <summary>
    /// Removals first, each hub after what hung off it, then arrivals, each hub before what hangs off it. A device in both
    /// trees that was attached again in between (<see cref="UsbDevice.Attachment"/> differs) is one of each.
    /// </summary>
    public static IEnumerable<(UsbChangeKind Kind, UsbDevice Device)> Compare(UsbTree before, UsbTree after)
    {
        foreach (var device in before.Devices.Reverse())
        {
            if (after.Find(device.InstanceId) is not { } now || now.Attachment != device.Attachment)
            {
                yield return (UsbChangeKind.Left, device);
            }
        }
        foreach (var device in after.Devices)
        {
            if (before.Find(device.InstanceId) is not { } was || was.Attachment != device.Attachment)
            {
                yield return (UsbChangeKind.Arrived, device);
            }
        }
    }
}
