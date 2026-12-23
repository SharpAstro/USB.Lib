using System.Globalization;

namespace SharpAstro.Usb.Windows;

/// <summary>
/// A Windows USB device instance id, e.g. <c>USB\VID_1A86&amp;PID_7523\5&amp;2A3B4C5D&amp;0&amp;3</c>: the hardware part
/// names vendor and product (and the interface, <c>MI_nn</c>, for one function of a composite device), and the
/// instance part is the device's own serial number when it has a usable one. When it has none Windows makes the
/// instance part up from the port path, and that always contains an ampersand.
/// </summary>
/// <param name="VendorId">USB vendor id, or null for a root hub (<c>USB\ROOT_HUB30\...</c>).</param>
/// <param name="ProductId">USB product id, or null for a root hub.</param>
/// <param name="SerialNumber">The device's serial number, or null when Windows generated the instance part.</param>
/// <param name="IsInterface">True for one function of a composite device, which is not a device of its own.</param>
/// <param name="IsRootHub">True for a host controller's root hub.</param>
internal readonly record struct UsbInstanceId(ushort? VendorId, ushort? ProductId, string? SerialNumber, bool IsInterface, bool IsRootHub)
{
    public const string Prefix = @"USB\";

    /// <summary>False for an id of another bus.</summary>
    public static bool TryParse(string? instanceId, out UsbInstanceId parsed)
    {
        parsed = default;
        if (instanceId is null || !instanceId.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        var parts = instanceId.Split('\\');
        if (parts.Length != 3)
        {
            return false;
        }

        ushort? vid = null, pid = null;
        var isInterface = false;
        foreach (var token in parts[1].Split('&'))
        {
            if (token.StartsWith("VID_", StringComparison.OrdinalIgnoreCase))
            {
                vid = Hex(token.AsSpan(4));
            }
            else if (token.StartsWith("PID_", StringComparison.OrdinalIgnoreCase))
            {
                pid = Hex(token.AsSpan(4));
            }
            else if (token.StartsWith("MI_", StringComparison.OrdinalIgnoreCase))
            {
                isInterface = true;
            }
        }

        var instance = parts[2];
        var isRootHub = parts[1].StartsWith("ROOT_HUB", StringComparison.OrdinalIgnoreCase);
        var serial = isInterface || isRootHub || instance.Length == 0 || instance.Contains('&') ? null : instance;
        parsed = new UsbInstanceId(vid, pid, serial, isInterface, isRootHub);
        return true;
    }

    private static ushort? Hex(ReadOnlySpan<char> text)
        => ushort.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value) ? value : null;
}
