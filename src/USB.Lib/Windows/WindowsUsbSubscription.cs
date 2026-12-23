using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static SharpAstro.Usb.Windows.CfgMgr32;

namespace SharpAstro.Usb.Windows;

/// <summary>
/// Windows' device notifications, which need no window. Two kinds, because each comes at a time the other does not: an
/// interface goes as soon as the device is pulled, while its instance is only removed once every program has closed it; an
/// instance starts once its driver is loaded, which is after its interface came.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed unsafe class WindowsUsbSubscription : IAsyncDisposable
{
    private readonly List<nint> _notifications = [];
    private GCHandle _changed;

    private WindowsUsbSubscription(Action changed) => _changed = GCHandle.Alloc(changed);

    public static WindowsUsbSubscription Start(Action changed)
    {
        var subscription = new WindowsUsbSubscription(changed);
        try
        {
            subscription.Register(new CM_NOTIFY_FILTER { FilterType = CM_NOTIFY_FILTER_TYPE_DEVICEINTERFACE, ClassGuid = GUID_DEVINTERFACE_USB_DEVICE });
            subscription.Register(new CM_NOTIFY_FILTER { FilterType = CM_NOTIFY_FILTER_TYPE_DEVICEINTERFACE, ClassGuid = GUID_DEVINTERFACE_USB_HUB });
            subscription.Register(new CM_NOTIFY_FILTER { FilterType = CM_NOTIFY_FILTER_TYPE_DEVICEINSTANCE, Flags = CM_NOTIFY_FILTER_FLAG_ALL_DEVICE_INSTANCES });
            return subscription;
        }
        catch
        {
            subscription.Stop();
            throw;
        }
    }

    private void Register(CM_NOTIFY_FILTER filter)
    {
        filter.cbSize = (uint)sizeof(CM_NOTIFY_FILTER);
        nint notification;
        WindowsUsbBackend.Check(
            CM_Register_Notification(&filter, GCHandle.ToIntPtr(_changed), &OnNotification, &notification),
            "report USB arrivals and removals");
        _notifications.Add(notification);
    }

    public ValueTask DisposeAsync()
    {
        Stop();
        return ValueTask.CompletedTask;
    }

    private void Stop()
    {
        // Each waits for a callback still running, so after the last one nothing uses the handle.
        foreach (var notification in _notifications)
        {
            _ = CM_Unregister_Notification(notification);
        }
        _notifications.Clear();
        if (_changed.IsAllocated)
        {
            _changed.Free();
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint OnNotification(nint notification, nint context, uint action, CM_NOTIFY_EVENT_DATA* data, uint dataSize)
    {
        // Every device of every bus is reported by instance, so the others are dropped here. No exception may leave this
        // method, and none can: the call only marks a channel.
        if (IsUsb(data, dataSize) && GCHandle.FromIntPtr(context).Target is Action changed)
        {
            changed();
        }
        return 0; // ERROR_SUCCESS; anything else is ignored for these filters
    }

    private static bool IsUsb(CM_NOTIFY_EVENT_DATA* data, uint dataSize)
    {
        if (data->FilterType != CM_NOTIFY_FILTER_TYPE_DEVICEINSTANCE)
        {
            return true; // the interface filters name the two USB classes themselves
        }
        var length = ((int)dataSize - 2 * sizeof(uint)) / sizeof(char);
        return length > 0 && new ReadOnlySpan<char>(&data->InstanceId, length).StartsWith(UsbInstanceId.Prefix, StringComparison.OrdinalIgnoreCase);
    }
}
