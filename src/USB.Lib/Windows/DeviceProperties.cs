using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace SharpAstro.Usb.Windows;

/// <summary>Decoding of the values the Windows device tree hands back. Pure, so it is tested on every system.</summary>
internal static class DeviceProperties
{
    /// <summary>Splits a list of strings (UTF-16, each NUL-terminated, an empty one last).</summary>
    public static List<string> Strings(ReadOnlySpan<byte> bytes) => Strings(MemoryMarshal.Cast<byte, char>(bytes[..(bytes.Length & ~1)]));

    /// <inheritdoc cref="Strings(ReadOnlySpan{byte})"/>
    public static List<string> Strings(ReadOnlySpan<char> chars)
    {
        var list = new List<string>();
        while (!chars.IsEmpty)
        {
            var end = chars.IndexOf('\0');
            var item = end < 0 ? chars : chars[..end];
            if (item.IsEmpty)
            {
                break;
            }
            list.Add(new string(item));
            chars = end < 0 ? default : chars[(end + 1)..];
        }
        return list;
    }

    /// <summary>A FILETIME, or null for one that was never set.</summary>
    public static DateTimeOffset? FileTime(ReadOnlySpan<byte> bytes)
        => bytes.Length == sizeof(long) && BinaryPrimitives.ReadInt64LittleEndian(bytes) is > 0 and var ticks
            ? DateTimeOffset.FromFileTime(ticks).ToUniversalTime()
            : null;

    public static int? UInt32(ReadOnlySpan<byte> bytes)
        => bytes.Length == sizeof(uint) ? unchecked((int)BinaryPrimitives.ReadUInt32LittleEndian(bytes)) : null;

    /// <summary>
    /// Whether a device's compatible ids say it is a hub. On a USB 3 host controller they are <c>USB\USB20_HUB</c> or
    /// <c>USB\USB30_HUB</c> and nothing else (usbhub3.inf), without the device class every other device has there. On an
    /// older controller it is the class, <c>USB\Class_09</c> (usb.inf).
    /// </summary>
    public static bool IsHub(IEnumerable<string> compatibleIds)
        => compatibleIds.Any(static id => id.Equals(@"USB\USB20_HUB", StringComparison.OrdinalIgnoreCase)
            || id.Equals(@"USB\USB30_HUB", StringComparison.OrdinalIgnoreCase)
            || id.StartsWith(@"USB\Class_09", StringComparison.OrdinalIgnoreCase));
}
