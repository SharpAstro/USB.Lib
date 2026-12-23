using System.Runtime.Versioning;
using static SharpAstro.Usb.Windows.CfgMgr32;

namespace SharpAstro.Usb.Windows;

/// <summary>
/// The USB part of the Windows device tree, through the configuration manager. It opens no device, so nothing here can
/// disturb one that a vendor's driver holds.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed unsafe class WindowsUsbBackend : IUsbBackend
{
    public IReadOnlyList<UsbDevice> ReadDevices()
    {
        var devices = new List<UsbDevice>();
        foreach (var instanceId in AttachedInstanceIds())
        {
            // One function of a composite device is listed too. The device itself is its parent, listed on its own.
            if (!UsbInstanceId.TryParse(instanceId, out var id) || id.IsInterface)
            {
                continue;
            }
            // It may have left since the list was made.
            if (Locate(instanceId, CM_LOCATE_DEVNODE_NORMAL) is { } node)
            {
                devices.Add(Describe(instanceId, id, node));
            }
        }
        return devices;
    }

    public DateTimeOffset? LastRemovalOf(string instanceId)
        // A phantom is a device that Windows remembers and that is not attached, which is what one that left is.
        => Locate(instanceId, CM_LOCATE_DEVNODE_PHANTOM) is { } node ? Date(node, DEVPKEY_Device_LastRemovalDate) : null;

    public IAsyncDisposable Subscribe(Action changed, Action<Exception> failed) => WindowsUsbSubscription.Start(changed);

    private static UsbDevice Describe(string instanceId, UsbInstanceId id, uint node)
    {
        var parent = Text(node, DEVPKEY_Device_Parent);
        var arrivedAt = Date(node, DEVPKEY_Device_LastArrivalDate);
        return new UsbDevice(instanceId)
        {
            VendorId = id.VendorId,
            ProductId = id.ProductId,
            SerialNumber = id.SerialNumber,
            Product = Text(node, DEVPKEY_Device_BusReportedDeviceDesc),
            SystemName = Text(node, DEVPKEY_Device_FriendlyName) ?? Text(node, DEVPKEY_Device_DeviceDesc),
            // A root hub's parent is its host controller, on another bus.
            ParentInstanceId = UsbInstanceId.TryParse(parent, out _) ? parent : null,
            Port = id.IsRootHub ? null : DeviceProperties.UInt32(Property(node, DEVPKEY_Device_Address, DEVPROP_TYPE_UINT32)),
            // The path through PCI comes first where there is one. An ARM laptop's controllers have only one through ACPI.
            LocationPath = DeviceProperties.Strings(Property(node, DEVPKEY_Device_LocationPaths, DEVPROP_TYPE_STRING_LIST)).FirstOrDefault(),
            IsHub = id.IsRootHub
                || DeviceProperties.IsHub(DeviceProperties.Strings(Property(node, DEVPKEY_Device_CompatibleIds, DEVPROP_TYPE_STRING_LIST))),
            ArrivedAt = arrivedAt,
            Attachment = arrivedAt?.UtcTicks.ToString(System.Globalization.CultureInfo.InvariantCulture),
            IsBeingInstalled = DeviceProperties.IsBeingInstalled(
                Date(node, DEVPKEY_Device_InstallDate) is not null,
                DeviceProperties.UInt32(Property(node, DEVPKEY_Device_DevNodeStatus, DEVPROP_TYPE_UINT32)),
                DeviceProperties.UInt32(Property(node, DEVPKEY_Device_ProblemCode, DEVPROP_TYPE_UINT32))),
        };
    }

    private static List<string> AttachedInstanceIds()
    {
        const uint Flags = CM_GETIDLIST_FILTER_ENUMERATOR | CM_GETIDLIST_FILTER_PRESENT;
        fixed (char* enumerator = "USB")
        {
            // The list may grow between asking for its size and asking for it, which a bus that is just changing does.
            for (var attempt = 0; attempt < 10; attempt++)
            {
                uint length;
                Check(CM_Get_Device_ID_List_SizeW(&length, enumerator, Flags), "size the list of USB devices");
                var buffer = new char[Math.Max(length, 1)];
                uint result;
                fixed (char* p = buffer)
                {
                    result = CM_Get_Device_ID_ListW(enumerator, p, (uint)buffer.Length, Flags);
                }
                if (result == CR_BUFFER_SMALL)
                {
                    continue;
                }
                Check(result, "list the USB devices");
                return DeviceProperties.Strings(buffer);
            }
        }
        throw new UsbException("Windows' list of USB devices kept growing while it was read, 10 times in a row.");
    }

    private static uint? Locate(string instanceId, uint flags)
    {
        uint node;
        fixed (char* id = instanceId)
        {
            return CM_Locate_DevNodeW(&node, id, flags) == CR_SUCCESS ? node : null;
        }
    }

    private static string? Text(uint node, DEVPROPKEY key)
        => DeviceProperties.Strings(Property(node, key, DEVPROP_TYPE_STRING)).FirstOrDefault();

    private static DateTimeOffset? Date(uint node, DEVPROPKEY key)
        => DeviceProperties.FileTime(Property(node, key, DEVPROP_TYPE_FILETIME));

    /// <summary>A property's bytes; empty when the device has no such property, or left while it was read.</summary>
    private static byte[] Property(uint node, DEVPROPKEY key, uint expectedType)
    {
        uint type, size = 0;
        if (CM_Get_DevNode_PropertyW(node, &key, &type, null, &size, 0) != CR_BUFFER_SMALL || type != expectedType)
        {
            return [];
        }
        var buffer = new byte[size];
        fixed (byte* p = buffer)
        {
            return CM_Get_DevNode_PropertyW(node, &key, &type, p, &size, 0) == CR_SUCCESS ? buffer : [];
        }
    }

    internal static void Check(uint result, string what)
    {
        if (result != CR_SUCCESS)
        {
            throw new UsbException($"Windows would not {what} (configuration manager error 0x{result:X2}).");
        }
    }
}
