using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace SharpAstro.Usb.Windows;

/// <summary>The configuration manager's calls (cfgmgr32.h, cfgmgr32.dll) and the property keys read (devpkey.h).</summary>
[SupportedOSPlatform("windows")]
internal static unsafe partial class CfgMgr32
{
    public const uint CR_SUCCESS = 0x00;
    public const uint CR_NO_SUCH_DEVNODE = 0x0D;
    public const uint CR_BUFFER_SMALL = 0x1A;
    public const uint CR_NO_SUCH_VALUE = 0x25;

    public const uint CM_GETIDLIST_FILTER_ENUMERATOR = 0x001;
    public const uint CM_GETIDLIST_FILTER_PRESENT = 0x100;

    public const uint CM_LOCATE_DEVNODE_NORMAL = 0;
    public const uint CM_LOCATE_DEVNODE_PHANTOM = 1;

    public const uint CM_NOTIFY_FILTER_TYPE_DEVICEINTERFACE = 0;
    public const uint CM_NOTIFY_FILTER_TYPE_DEVICEINSTANCE = 2;
    public const uint CM_NOTIFY_FILTER_FLAG_ALL_DEVICE_INSTANCES = 2;

    public const uint DEVPROP_TYPE_UINT32 = 0x07;
    public const uint DEVPROP_TYPE_FILETIME = 0x10;
    public const uint DEVPROP_TYPE_STRING = 0x12;
    public const uint DEVPROP_TYPE_STRING_LIST = 0x2012;

    public static readonly Guid GUID_DEVINTERFACE_USB_DEVICE = new Guid("a5dcbf10-6530-11d2-901f-00c04fb951ed");
    public static readonly Guid GUID_DEVINTERFACE_USB_HUB = new Guid("f18a0e88-c30c-11d0-8815-00a0c906bed8");

    private static readonly Guid DeviceProperty = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0");
    private static readonly Guid RelationProperty = new Guid("4340a6c5-93fa-4706-972c-7b648008a5a7");
    private static readonly Guid DateProperty = new Guid("83da6326-97a6-4088-9453-a1923f573b29");
    private static readonly Guid BusProperty = new Guid("540b947e-8b40-45bc-a8a2-6a0b894cbda2");

    public static readonly DEVPROPKEY DEVPKEY_Device_DeviceDesc = new DEVPROPKEY(DeviceProperty, 2);
    public static readonly DEVPROPKEY DEVPKEY_Device_CompatibleIds = new DEVPROPKEY(DeviceProperty, 4);
    public static readonly DEVPROPKEY DEVPKEY_Device_FriendlyName = new DEVPROPKEY(DeviceProperty, 14);
    public static readonly DEVPROPKEY DEVPKEY_Device_Address = new DEVPROPKEY(DeviceProperty, 30);
    public static readonly DEVPROPKEY DEVPKEY_Device_LocationPaths = new DEVPROPKEY(DeviceProperty, 37);
    public static readonly DEVPROPKEY DEVPKEY_Device_DevNodeStatus = new DEVPROPKEY(RelationProperty, 2);
    public static readonly DEVPROPKEY DEVPKEY_Device_ProblemCode = new DEVPROPKEY(RelationProperty, 3);
    public static readonly DEVPROPKEY DEVPKEY_Device_Parent = new DEVPROPKEY(RelationProperty, 8);
    public static readonly DEVPROPKEY DEVPKEY_Device_InstallDate = new DEVPROPKEY(DateProperty, 100);
    public static readonly DEVPROPKEY DEVPKEY_Device_LastArrivalDate = new DEVPROPKEY(DateProperty, 102);
    public static readonly DEVPROPKEY DEVPKEY_Device_LastRemovalDate = new DEVPROPKEY(DateProperty, 103);
    public static readonly DEVPROPKEY DEVPKEY_Device_BusReportedDeviceDesc = new DEVPROPKEY(BusProperty, 4);

    [StructLayout(LayoutKind.Sequential)]
    public readonly struct DEVPROPKEY(Guid fmtid, uint pid)
    {
        public readonly Guid fmtid = fmtid;
        public readonly uint pid = pid;
    }

    /// <summary>CM_NOTIFY_FILTER: four words, then a union as large as an instance id of 200 characters.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 416)]
    public struct CM_NOTIFY_FILTER
    {
        [FieldOffset(0)] public uint cbSize;
        [FieldOffset(4)] public uint Flags;
        [FieldOffset(8)] public uint FilterType;
        [FieldOffset(12)] public uint Reserved;
        [FieldOffset(16)] public Guid ClassGuid;
    }

    /// <summary>CM_NOTIFY_EVENT_DATA for a device instance: its id begins at <see cref="InstanceId"/> and ends with a NUL.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct CM_NOTIFY_EVENT_DATA
    {
        public uint FilterType;
        public uint Reserved;
        public char InstanceId;
    }

    [LibraryImport("cfgmgr32.dll")]
    public static partial uint CM_Get_Device_ID_List_SizeW(uint* length, char* filter, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    public static partial uint CM_Get_Device_ID_ListW(char* filter, char* buffer, uint bufferLength, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    public static partial uint CM_Locate_DevNodeW(uint* devInst, char* deviceId, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    public static partial uint CM_Get_DevNode_PropertyW(uint devInst, DEVPROPKEY* propertyKey, uint* propertyType, byte* buffer, uint* bufferSize, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    public static partial uint CM_Register_Notification(CM_NOTIFY_FILTER* filter, nint context,
        delegate* unmanaged[Stdcall]<nint, nint, uint, CM_NOTIFY_EVENT_DATA*, uint, uint> callback, nint* notification);

    /// <summary>Waits for a callback that is running, so it must not be called from one.</summary>
    [LibraryImport("cfgmgr32.dll")]
    public static partial uint CM_Unregister_Notification(nint notification);
}
