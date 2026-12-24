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
            yield return new UsbChange(UsbChangeKind.Present, device, device.ArrivedAt ?? time.GetUtcNow(), known)
            {
                IsSystemTime = device.ArrivedAt is not null,
            };
        }

        while (await outOfDate.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false))
        {
            // Taken before the read: a notification that comes during it asks for another one.
            outOfDate.Reader.TryRead(out _);

            var seenAt = time.GetUtcNow();
            var now = new UsbTree(backend.ReadDevices());
            var changes = UsbDiff.Compare(known, now).ToList();

            // Said even when nothing changed: a watch that is never told and a bus that never changes look the same from
            // outside, and only this tells them apart.
            logger.LogDebug("USB notification: {Count} device(s) attached, {Changes} change(s), {Installing} being installed",
                now.Devices.Count, changes.Count, now.Devices.Count(static d => d.IsBeingInstalled));

            var before = known;
            known = now;
            foreach (var (kind, device) in changes)
            {
                // A record older than the attachment that ended is of an earlier removal.
                var recorded = kind is UsbChangeKind.Arrived ? device.ArrivedAt : backend.LastRemovalOf(device.InstanceId);
                if (kind is UsbChangeKind.Left && recorded < device.ArrivedAt)
                {
                    recorded = null;
                }
                // With no record, the latest a removal can have been: now, or when the device or a hub above it was back.
                var noLaterThan = kind is UsbChangeKind.Left && UsbDiff.GoneBy(device, before, now) is { } back && back < seenAt ? back : seenAt;

                logger.LogInformation("USB {Change}: {Device} ({InstanceId}){State}", kind, device.DisplayName, device.InstanceId,
                    device.IsBeingInstalled ? ", its driver is being installed" : "");
                yield return new UsbChange(kind, device, recorded ?? noLaterThan, kind is UsbChangeKind.Arrived ? now : before)
                {
                    IsSystemTime = recorded is not null,
                };
            }
        }
    }
}
