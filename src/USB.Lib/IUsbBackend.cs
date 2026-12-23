namespace SharpAstro.Usb;

/// <summary>
/// What a platform has to provide: the devices attached now, and a call when that may have changed. It reports no arrival
/// or removal itself; <see cref="UsbWatch"/> works those out once, for every platform, by comparing two reads.
/// </summary>
internal interface IUsbBackend
{
    /// <summary>
    /// Every device attached now. A device that leaves while it is being read is left out.
    /// Throws <see cref="UsbException"/> when the system does not answer.
    /// </summary>
    IReadOnlyList<UsbDevice> ReadDevices();

    /// <summary>When a device that is gone, or that came back, last left; null when the system keeps no such record.</summary>
    DateTimeOffset? LastRemovalOf(string instanceId);

    /// <summary>
    /// Calls <paramref name="changed"/> whenever a device may have come or gone, on any thread, until disposed. Too often is
    /// fine, too seldom is not. <paramref name="failed"/> says that no more calls will come.
    /// </summary>
    IAsyncDisposable Subscribe(Action changed, Action<Exception> failed);
}
