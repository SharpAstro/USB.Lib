# CLAUDE.md

The computer's USB tree and its arrivals and removals (`SharpAstro.Usb`, package `SharpAstro.Usb`). The design and its
phasing live in tianwen's `docs/plans/usb-lib.md`; the README states the contract. Follows the SharpAstro library pattern
(`../.github/docs/dotnet-ci-pattern.md`): the version is the one `<VersionMajorMinor>` in `Directory.Build.props`.

## Build and test

```bash
dotnet build
dotnet test --project src/USB.Lib.Tests            # Microsoft.Testing.Platform (global.json)
dotnet run --project src/USB.Lib.Tool -- --once    # this computer's own tree
```

The tests are all in memory. The platforms' real calls are made by the tool only, which CI runs once on each system. What a
notification does on real hardware is known from a bench run of the tool, and is written under "Measured" below.

On Linux CI also runs `bench/linux.sh`, which plugs a device made of software (`bench/virtual-device.py`) into the kernel's own
virtual USB controller, so there the netlink socket and sysfs are the real ones. It loads and unloads a kernel module: run it
in a virtual machine, not on a system someone is using.

## Layout

- `UsbDevices` (`Read`, `WatchAsync`), `UsbTree`, `UsbDevice`, `UsbChange`, `UsbException`: the public API.
- `UsbWatch` and `UsbDiff`: the watch, once for every platform. `IUsbBackend` is the seam.
- `Windows/`: cfgmgr32 through `LibraryImport`. `Linux/`: sysfs behind `ILinuxFileSystem`, and a netlink socket.

## Rules that bite

- **A notification is only a reason to read the tree again.** A backend never reports an arrival or a removal itself.
  Adding a platform means a read and a "something may have changed", nothing more.
- **`UsbDevice.Attachment` is what finds a device that left and came back between two reads.** It has to change on every
  attachment: Windows' arrival time, and on Linux the inode number of the device's directory in sysfs. Not `devnum`: a
  root hub is always 1, and a controller that comes back counts what is on it from 2 again. A platform without such a mark
  misses hub resets. It changes once more than it should where Windows installs a driver, which is what
  `IsBeingInstalled` is for (see "Measured").
- **Windows keeps one removal per device, the latest.** So the records are read together with the tree, not when a caller asks
  for the next change, and one from before the device's arrival or after its return is of another removal.
- **Subscribe before the first read**, or a device that arrives between the two is missed.
- **Windows needs both kinds of notification.** By its documentation the interface goes as soon as a device is pulled, and its
  instance is removed only when every program has closed it. The instance starts after its driver is loaded, which is after its
  interface came. (No bench run has shown the first two apart yet: see "Measured".)
- **Never unregister a Windows notification from its own callback**: the call waits for that callback.
- **Parsing is pure and platform-neutral**, so it is tested on every system.
- **Nothing here knows an astronomy device**, or any vendor's.

## Measured

- **A Genesys Logic hub on Windows 11, on an ARM laptop (2026-12-24), read and compared with Windows' own list.** One hub
  in one socket is two devices: its USB 2 half (`05e3:0610`) in port 1 of the root hub, its USB 3 half (`05e3:0626`) in
  port 2. Their compatible ids are `USB\USB20_HUB` and `USB\USB30_HUB`, with no device class, so a check for class 09
  alone called neither a hub. The root hub above them arrived with them: before, that controller was not listed at all.
  The location paths are ACPI ones (`ACPI(_SB_)#ACPI(URS0)#ACPI(USB0)#ACPI(RHUB)#ACPI(PRT0)`), with none through PCI.

- **The same hub pulled, then put in the laptop's other socket (2026-12-24), with the tool watching.** Every change was
  reported, in order, at the time Windows recorded for it to the millisecond. One pull was three removals over 105 ms and
  more than one notification: the USB 2 half, then the USB 3 half and the root hub. One plug was three arrivals over
  307 ms: the root hub, the USB 3 half, the USB 2 half. So whatever is to call that one event has to wait past the first
  notification. The hub has no serial number, so in the other socket its instance ids were new as well as its location
  paths (`URS0` became `URS1`), and nothing said that it was the same hub.

- **Windows records a hub pulled with a Canon EOS 6D on it 2.5 s late (2026-12-24, 3 of 3).** Its own log (event 1010 in
  `Microsoft-Windows-Kernel-PnP/Device Management`) had the hub missing at 10:37:17.457, 10:54:03.260 and 11:00:18.254. The
  removals are of 10:37:19.961, 10:54:05.763 and 11:00:20.759, and the watch showed nothing before. It is not the watch that is
  late: it heard of each change within 51 ms of its record. The empty hub, and the camera pulled by itself, were recorded
  within 8 ms. A program using the camera made no difference: live view ran the second time, and failed within 0.1 s
  of the pull. So a program whose device fails must wait some 3 s before it asks the tree whether the hub went too, and an
  outage was up to 2.5 s longer than the recorded times say.
- **One such pull is four removals, and one return four arrivals.** The removals are recorded within 80 ms, the camera first,
  in two notifications. The return took 2.0 s every time: the root hub, the hub's USB 3 half, its USB 2 half, and the camera
  1.7 s after that. The camera worked again without being switched off and on.
- **A device's first time in a socket is one arrival, though Windows stamps it twice.** The 6D reports no serial number, so
  to Windows it is a new device in every socket. Windows installs its driver each time, and starting it afterwards gives it a
  new arrival time (10:31:52.027, then .351; 10:51:03.037, then .307). The first build took that for a drop and reported
  arrived, left, arrived. `IsBeingInstalled` is what tells the two apart. In a socket it had been in, the camera was not
  started either when it was first read, and there the arrival time stayed.
- **A pulled device can be read once more, stopped.** In the first of those pulls the hub's USB 3 half and the root hub were
  still listed by the read after the first notification, and not started. So "not started" alone does not say that a device is
  new.
- **The hub's port numbers are its sockets, counted from the cable end.** Three of them checked, 1 to 3.
- **An arrival comes before the device can be used.** With the driver to install, Windows was done with the 6D 0.3 to 0.5 s
  after it had listed it. A program that opens a device on its arrival has to try again for a moment.

- **A hub that is back before the tree is read again cannot be made by hand here.** Pushed straight back in, it was listed
  3.6 s after its removal was recorded: this socket's controller comes and goes with what is plugged into it. So nothing was
  missed, and only `AHubThatDroppedAndCameBackBetweenTwoReadsIsStillReported` covers that case.

- **Linux, with the virtual device on GitHub's Ubuntu runner (2026-12-24, kernel 7.0).** Sixteen changes, each reported once: a
  controller that came, a device plugged in and pulled, and a controller that went with a device on it. Two more were made
  while the watch was stopped (SIGSTOP), the case above that no hand is quick enough for. One was a device pulled and put
  back. The other was a controller taken from its driver and given back with a device on it: both root hubs and the device
  had the names and the `devnum` they had before (1, 1 and 2), and only their inode numbers were new. An arrival was reported
  0.24 s after the kernel had seen the plug, which is how long it took to ask the device who it is. Reading the tree as a
  device was leaving took 0.1 s, and a removal's time is from before that read.

Still to check on a bench: Linux with real hardware, above all a hub with devices on it, and how late a pull is reported there.
