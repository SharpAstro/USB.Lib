namespace SharpAstro.Usb.Linux;

/// <summary>
/// A device event as the kernel or udev sends it: NUL-separated <c>KEY=value</c> fields after a header of either's own.
/// Pure, so it is tested on every system.
/// </summary>
internal static class Uevent
{
    /// <summary>
    /// Whether the event is of a whole USB device. A device's interfaces and drivers have events of their own, and every
    /// other subsystem shares the socket.
    /// </summary>
    public static bool IsUsbDevice(ReadOnlySpan<byte> message)
        => HasField(message, "SUBSYSTEM=usb"u8) && HasField(message, "DEVTYPE=usb_device"u8);

    private static bool HasField(ReadOnlySpan<byte> message, ReadOnlySpan<byte> field)
    {
        // udev's binary header is no field, but nothing says it ends in a NUL, so the first field may be glued to it:
        // look for the field anywhere and require its end.
        for (var at = message.IndexOf(field); at >= 0; at = message.IndexOf(field))
        {
            message = message[(at + field.Length)..];
            if (message.IsEmpty || message[0] == 0)
            {
                return true;
            }
        }
        return false;
    }
}
