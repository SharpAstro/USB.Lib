namespace SharpAstro.Usb;

/// <summary>One USB device, or one hub, as the system describes it while it is attached.</summary>
/// <param name="InstanceId">
/// The system's own name for it: the device instance id on Windows (<c>USB\VID_04A9&amp;PID_3215\...</c>), the sysfs name
/// on Linux (<c>1-2.3</c>). It names one device on one computer while it is attached there, and is compared without case.
/// It is no identity to save: on Linux it is only the socket.
/// </param>
public sealed record UsbDevice(string InstanceId)
{
    /// <summary>USB vendor id. Null for a Windows root hub, whose instance id carries none.</summary>
    public ushort? VendorId { get; init; }

    /// <summary>USB product id. Null where <see cref="VendorId"/> is.</summary>
    public ushort? ProductId { get; init; }

    /// <summary>The product name the device itself reports, or null when it reports none.</summary>
    public string? Product { get; init; }

    /// <summary>
    /// What the system calls it, from its driver (Windows only), e.g. <c>USB-SERIAL CH340 (COM6)</c>. It can be missing, or
    /// still change, in the first second after an arrival, while the driver is installed and loaded.
    /// </summary>
    public string? SystemName { get; init; }

    /// <summary>The device's own serial number, or null when it has none (a CH340 has none).</summary>
    public string? SerialNumber { get; init; }

    /// <summary>The hub it is plugged into, or null for a root hub.</summary>
    public string? ParentInstanceId { get; init; }

    /// <summary>Which port of that hub, counted from 1 as the hub counts them, or null for a root hub.</summary>
    public int? Port { get; init; }

    /// <summary>
    /// The way to its socket from the host controller down: the location path on Windows
    /// (<c>PCIROOT(0)#PCI(1400)#USBROOT(0)#USB(2)#USB(3)</c>, or an ACPI path where the controller is not on PCI), the
    /// resolved sysfs path on Linux. It stays the same for whatever is plugged into that socket.
    /// </summary>
    public string? LocationPath { get; init; }

    /// <summary>True for a hub, a root hub included.</summary>
    public bool IsHub { get; init; }

    /// <summary>When it was attached, as the system recorded it, or null when the system does not say.</summary>
    public DateTimeOffset? ArrivedAt { get; init; }

    /// <summary>
    /// Changes every time the device is attached again, so a device that left and came back between two reads is told from
    /// one that never moved. Windows' arrival time; on Linux the inode number of the device's directory in sysfs.
    /// </summary>
    internal string? Attachment { get; init; }

    /// <summary>
    /// Whether the system has yet to install the device's driver and start it for the first time, so that
    /// <see cref="Attachment"/> may change once more without the device being attached again. Windows only.
    /// </summary>
    internal bool IsBeingInstalled { get; init; }

    /// <summary>The best name there is for a person: what the device reports, else the system's name, else its ids.</summary>
    public string DisplayName
        => Product ?? SystemName ?? (VendorId is { } vid && ProductId is { } pid ? $"USB device {vid:x4}:{pid:x4}" : InstanceId);
}
