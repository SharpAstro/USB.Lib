# SharpAstro.Usb

The computer's USB devices as a tree of hubs and ports, and every arrival and removal as it happens. For .NET 10 on
Windows and Linux, AOT and trim compatible, with no native library to deploy. The repository is `USB.Lib`, the namespace
`SharpAstro.Usb`. Written for the rigs [TianWen](https://github.com/SharpAstro/tianwen) runs, where a camera, a focuser and
a power box share a hub, and "the camera stopped" is often the hub.

## Use

```csharp
using SharpAstro.Usb;

var tree = UsbDevices.Read();
foreach (var device in tree.Devices)
{
    var hub = tree.ParentOf(device);
    Console.WriteLine($"{device.DisplayName} is in port {device.Port} of {hub?.DisplayName}");
}

await foreach (var change in UsbDevices.WatchAsync(logger, cancellationToken: ct))
{
    // Present for what is attached already, then Arrived and Left.
    Console.WriteLine($"{change.At:HH:mm:ss} {change.Kind} {change.Device.DisplayName}");
}
```

## The contract

- **Reading opens no device.** It needs no rights and disturbs nothing a driver holds.
- **A watch begins with what is attached** (`UsbChangeKind.Present`), so there is no gap between a first look and the
  watch, and no need for a scan beside it.
- **A device that drops and comes back is reported however fast it was.** What changed is worked out by comparing the tree
  with the last one, and each device carries a mark that changes when it is attached again. A notification that is lost or
  doubled costs nothing.
- **When a hub leaves, everything on it is reported**, the hub last. It comes back hub first.
- **`Left` still says where the device hung**: `change.Tree` is the tree as it last was with the device in it.
- **`At` is the system's own record where it keeps one** (`IsSystemTime`), else when the watch saw the change. A
  device that left and came back between two reads of the tree has a `Left` that is not later than its `Arrived`.
- **A removal can come seconds after the device stopped answering.** Windows recorded a hub pulled with a camera on it 2.5 s
  after noticing it, and the watch shows nothing before that. A program whose device has just failed should wait some 3 s
  before it takes "the hub is still there" for an answer.
- **An arrival can come before the device can be used.** Its driver may still be loading, or be installed for the first time
  in that socket, so a program that opens a device on its arrival has to try again for a moment.
- **A watch that can hear nothing more throws** (`UsbException`, an `IOException`). It never goes quiet.

## What each system knows

| | Windows | Linux |
|---|---|---|
| Read from | the device tree (cfgmgr32) | sysfs |
| Told by | `CM_Register_Notification` | netlink device events, after udev where it runs |
| Time of arrival | recorded by the system | worked out from how long it has been connected |
| Time of removal | recorded by the system | when the watch saw it, or when it or a hub above it came back if that was before |
| `InstanceId` | the device instance id | the sysfs name, which is only the socket |

On Linux it needs glibc 2.28 or musl 1.2.5 (for `statx`), which every distribution that .NET 10 supports has.

macOS is not supported yet: every call throws `PlatformNotSupportedException`, and `UsbDevices.IsSupported` is false.

## On a bench

`dotnet run --project src/USB.Lib.Tool` prints the tree and then each arrival and removal as it happens, with the log lines
that say whether the system reported anything. `--once` prints the tree and ends.
