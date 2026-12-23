using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SharpAstro.Usb.Linux;
using SharpAstro.Usb.Windows;

namespace SharpAstro.Usb;

/// <summary>The computer's USB devices: what is attached now, and what comes and goes.</summary>
public static class UsbDevices
{
    /// <summary>True on Windows and Linux. Elsewhere every call throws <see cref="PlatformNotSupportedException"/>.</summary>
    public static bool IsSupported => OperatingSystem.IsWindows() || OperatingSystem.IsLinux();

    /// <summary>Reads what is attached now. Opens no device, so it disturbs none and needs no rights.</summary>
    /// <exception cref="UsbException">The system did not answer.</exception>
    /// <exception cref="PlatformNotSupportedException">Neither Windows nor Linux.</exception>
    public static UsbTree Read() => new UsbTree(Backend().ReadDevices());

    /// <summary>
    /// Watches the bus until <paramref name="cancellationToken"/> is cancelled. It begins with every device already attached
    /// (<see cref="UsbChangeKind.Present"/>), so there is no gap between a first look and the watch. When a hub leaves, so
    /// does everything on it, and each is reported.
    /// </summary>
    /// <param name="logger">Worth passing: it is what tells a watch that is never told from a bus that never changes.</param>
    /// <param name="timeProvider">The clock for a change the system records no time for. The system's when null.</param>
    /// <param name="cancellationToken">Ends the watch; the enumeration then throws <see cref="OperationCanceledException"/>.</param>
    /// <exception cref="UsbException">The system did not answer, or stopped reporting changes.</exception>
    /// <exception cref="PlatformNotSupportedException">Neither Windows nor Linux.</exception>
    public static IAsyncEnumerable<UsbChange> WatchAsync(ILogger? logger = null, TimeProvider? timeProvider = null,
        CancellationToken cancellationToken = default)
        => UsbWatch.RunAsync(Backend(), logger ?? NullLogger.Instance, timeProvider ?? TimeProvider.System, cancellationToken);

    private static IUsbBackend Backend()
    {
        if (OperatingSystem.IsWindows())
        {
            return new WindowsUsbBackend();
        }
        if (OperatingSystem.IsLinux())
        {
            return new LinuxUsbBackend(LinuxFileSystem.Instance, TimeProvider.System);
        }
        throw new PlatformNotSupportedException("USB devices can be listed on Windows and Linux only.");
    }
}
