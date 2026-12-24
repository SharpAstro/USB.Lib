using System.Runtime.InteropServices;

namespace SharpAstro.Usb.Linux;

internal static class LinuxError
{
    /// <summary>What the last native call failed with, as an exception.</summary>
    /// <param name="what">What Linux would not do, to follow "would not".</param>
    public static UsbException Refused(string what)
        => new UsbException($"Linux would not {what}: {Marshal.GetLastPInvokeErrorMessage()} (errno {Marshal.GetLastPInvokeError()}).");
}
