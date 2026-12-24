using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;

namespace SharpAstro.Usb;

/// <summary>
/// The watch, once for every platform. A notification only marks the tree as out of date; what changed is read off the
/// tree itself. So a notification that is lost, doubled or late costs nothing, and a hub that drops and comes back faster
/// than it can be read is still one removal and one arrival, by its new attachment.
/// </summary>
internal static class UsbWatch
{
    public static async IAsyncEnumerable<UsbChange> RunAsync(IUsbBackend backend, ILogger logger, TimeProvider time,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // One slot: however many notifications a hub with six devices makes, the tree is out of date once.
        var outOfDate = Channel.CreateBounded<bool>(new BoundedChannelOptions(1)
        {
            FullMode = BoundedChannelFullMode.DropWrite,
            SingleReader = true,
        });

        // Before the first read, so that a device arriving between the two is found by the next read, not by neither.
        await using var subscription = backend.Subscribe(
            () => outOfDate.Writer.TryWrite(true),
            ex => outOfDate.Writer.TryComplete(ex)).ConfigureAwait(false);

        var known = new UsbTree(backend.ReadDevices());
        logger.LogInformation("Watching USB: {Count} device(s) attached", known.Devices.Count);
        foreach (var device in known.Devices)
        {
            yield return Attached(UsbChangeKind.Present, device, known, time.GetUtcNow());
        }

        while (await outOfDate.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false))
        {
            // Taken before the read: a notification that comes during it asks for another one.
            outOfDate.Reader.TryRead(out _);

            var seenAt = time.GetUtcNow();
            var now = new UsbTree(backend.ReadDevices());
            // Dated here, not as each is handed on: a caller may take seconds over one change, and by then the system may have
            // another removal on record for the next.
            var changes = UsbDiff.Compare(known, now)
                .Select(change => change.Kind is UsbChangeKind.Left
                    ? Removed(change.Device, known, now, seenAt, backend.LastRemovalOf(change.Device.InstanceId))
                    : Attached(change.Kind, change.Device, now, seenAt))
                .ToList();
            known = now;

            // Said even when nothing changed: a watch that is never told and a bus that never changes look the same from
            // outside, and only this tells them apart.
            logger.LogDebug("USB notification: {Count} device(s) attached, {Changes} change(s), {Installing} being installed",
                now.Devices.Count, changes.Count, now.Devices.Count(static d => d.IsBeingInstalled));

            foreach (var change in changes)
            {
                logger.LogInformation("USB {Change}: {Device} ({InstanceId}){State}", change.Kind, change.Device.DisplayName,
                    change.Device.InstanceId, change.Device.IsBeingInstalled ? ", its driver is being installed" : "");
                yield return change;
            }
        }
    }

    private static UsbChange Attached(UsbChangeKind kind, UsbDevice device, UsbTree tree, DateTimeOffset seenAt)
        => new UsbChange(kind, device, device.ArrivedAt ?? seenAt, tree) { IsSystemTime = device.ArrivedAt is not null };

    /// <param name="recorded">The latest removal of the device that the system has on record, which may be another one.</param>
    private static UsbChange Removed(UsbDevice device, UsbTree before, UsbTree now, DateTimeOffset seenAt, DateTimeOffset? recorded)
    {
        var goneBy = UsbDiff.GoneBy(device, before, now, seenAt);
        // A record older than the attachment that ended is of an earlier removal, and one from after the return is of a later one.
        var isOfAnother = recorded < device.ArrivedAt || recorded > goneBy;
        if (recorded is { } at && !isOfAnother)
        {
            return new UsbChange(UsbChangeKind.Left, device, at, before) { IsSystemTime = true };
        }
        // With no record, the latest it can have been: now, or when the device or a hub above it was back.
        return new UsbChange(UsbChangeKind.Left, device, goneBy is { } back && back < seenAt ? back : seenAt, before);
    }
}
