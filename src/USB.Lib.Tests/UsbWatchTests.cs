using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace SharpAstro.Usb.Tests;

public sealed class UsbWatchTests
{
    private static readonly DateTimeOffset Seen = Rig.Start.AddMinutes(30);

    private readonly FakeBackend _bus = new FakeBackend();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public UsbWatchTests() => _bus.Plug(Rig.Root, Rig.Hub, Rig.Camera, Rig.PowerBox);

    private IAsyncEnumerator<UsbChange> Watch(CancellationToken cancellationToken)
        => UsbWatch.RunAsync(_bus, NullLogger.Instance, new StoppedClock(Seen), cancellationToken).GetAsyncEnumerator(cancellationToken);

    private static async Task<List<UsbChange>> Take(IAsyncEnumerator<UsbChange> watch, int count)
    {
        var changes = new List<UsbChange>();
        while (changes.Count < count)
        {
            (await watch.MoveNextAsync()).ShouldBeTrue();
            changes.Add(watch.Current);
        }
        return changes;
    }

    [Fact]
    public async Task ItBeginsWithWhatIsAttachedEachHubFirst()
    {
        await using var watch = Watch(Token);

        var present = await Take(watch, 4);

        present.ShouldAllBe(c => c.Kind == UsbChangeKind.Present);
        present.Select(c => c.Device).ShouldBe([Rig.Root, Rig.Hub, Rig.Camera, Rig.PowerBox]);
        present[1].At.ShouldBe(Rig.Start);
        present[1].IsSystemTime.ShouldBeTrue();
        present[0].IsSystemTime.ShouldBeFalse();
    }

    [Fact]
    public async Task ADeviceThatIsPulledIsReportedWithWhereItHung()
    {
        await using var watch = Watch(Token);
        await Take(watch, 4);

        _bus.Attached.Remove(Rig.Camera.InstanceId);
        _bus.Notify();
        var change = (await Take(watch, 1))[0];

        change.Kind.ShouldBe(UsbChangeKind.Left);
        change.Device.ShouldBe(Rig.Camera);
        change.At.ShouldBe(Seen);
        change.IsSystemTime.ShouldBeFalse();
        change.Tree.HubsAbove(change.Device).ShouldBe([Rig.Hub, Rig.Root]);
    }

    [Fact]
    public async Task AHubThatDroppedAndCameBackBetweenTwoReadsIsStillReported()
    {
        await using var watch = Watch(Token);
        await Take(watch, 4);

        // What happened at 07:00:36: everything on the box's hub left and was back within two seconds.
        var left = Rig.Start.AddSeconds(36);
        var back = left.AddSeconds(2);
        _bus.Plug(Rig.Again(Rig.Hub, "5", back), Rig.Again(Rig.Camera, "6", back), Rig.Again(Rig.PowerBox, "7", back));
        _bus.Removals[Rig.Camera.InstanceId] = left;
        _bus.Notify();
        var changes = await Take(watch, 6);

        changes.Select(c => (c.Kind, c.Device.InstanceId)).ShouldBe([
            (UsbChangeKind.Left, "1-2.4"), (UsbChangeKind.Left, "1-2.1"), (UsbChangeKind.Left, "1-2"),
            (UsbChangeKind.Arrived, "1-2"), (UsbChangeKind.Arrived, "1-2.1"), (UsbChangeKind.Arrived, "1-2.4"),
        ]);
        changes[1].At.ShouldBe(left);
        changes[1].IsSystemTime.ShouldBeTrue();
        changes[4].At.ShouldBe(back);
    }

    [Fact]
    public async Task ARemovalRecordedBeforeTheDeviceArrivedIsNotThisOne()
    {
        await using var watch = Watch(Token);
        await Take(watch, 4);

        _bus.Removals[Rig.Camera.InstanceId] = Rig.Start.AddDays(-1);
        _bus.Attached.Remove(Rig.Camera.InstanceId);
        _bus.Notify();
        var change = (await Take(watch, 1))[0];

        change.At.ShouldBe(Seen);
        change.IsSystemTime.ShouldBeFalse();
    }

    [Fact]
    public async Task ARemovalRecordedAfterTheReturnIsNotThisOne()
    {
        await using var watch = Watch(Token);
        await Take(watch, 4);

        // The hub is back at 07:00:38, and it drops again before the record of the first drop is read.
        var back = Rig.Start.AddSeconds(38);
        _bus.Plug(Rig.Again(Rig.Hub, "5", back), Rig.Again(Rig.Camera, "6", back), Rig.Again(Rig.PowerBox, "7", back));
        foreach (var device in new[] { Rig.Hub, Rig.Camera, Rig.PowerBox })
        {
            _bus.Removals[device.InstanceId] = back.AddSeconds(2);
        }
        _bus.Notify();
        var changes = await Take(watch, 6);

        changes.ShouldAllBe(c => c.At == back);
        changes.ShouldAllBe(c => c.IsSystemTime == (c.Kind == UsbChangeKind.Arrived));
    }

    [Fact]
    public async Task ACallerThatTakesItsTimeStillGetsTheTimesOfThisRemoval()
    {
        await using var watch = Watch(Token);
        await Take(watch, 4);

        var left = Rig.Start.AddSeconds(36);
        UsbDevice[] onTheHub = [Rig.PowerBox, Rig.Camera, Rig.Hub];
        foreach (var device in onTheHub)
        {
            _bus.Attached.Remove(device.InstanceId);
            _bus.Removals[device.InstanceId] = left;
        }
        _bus.Notify();
        var changes = await Take(watch, 1);

        // While the caller closes the first device, the hub comes back and drops once more.
        foreach (var device in onTheHub)
        {
            _bus.Removals[device.InstanceId] = left.AddSeconds(20);
        }
        changes.AddRange(await Take(watch, 2));

        changes.Select(c => (c.Device, c.At, c.IsSystemTime)).ShouldBe(onTheHub.Select(device => (device, left, true)));
    }

    [Fact]
    public async Task ARemovalNobodyRecordedIsNotLaterThanTheReturn()
    {
        await using var watch = Watch(Token);
        await Take(watch, 4);

        // Linux, read again 3 s after the hub came back: the camera is back on it, the power box is not yet.
        var hubBack = Seen.AddSeconds(-3);
        var cameraBack = Seen.AddSeconds(-2);
        _bus.Plug(Rig.Again(Rig.Hub, "5", hubBack), Rig.Again(Rig.Camera, "6", cameraBack));
        _bus.Attached.Remove(Rig.PowerBox.InstanceId);
        _bus.Notify();
        var changes = await Take(watch, 5);

        changes.Select(c => (c.Kind, c.Device.InstanceId, c.At, c.IsSystemTime)).ShouldBe([
            (UsbChangeKind.Left, "1-2.4", hubBack, false), (UsbChangeKind.Left, "1-2.1", hubBack, false), (UsbChangeKind.Left, "1-2", hubBack, false),
            (UsbChangeKind.Arrived, "1-2", hubBack, true), (UsbChangeKind.Arrived, "1-2.1", cameraBack, true),
        ]);
    }

    [Fact]
    public async Task ANotificationWithNothingChangedReportsNothing()
    {
        await using var watch = Watch(Token);
        await Take(watch, 4);

        var readAgain = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _bus.OnRead = () => readAgain.TrySetResult();
        _bus.Notify();
        var next = Take(watch, 1);
        await readAgain.Task.WaitAsync(Token);

        _bus.OnRead = null;
        _bus.Attached.Remove(Rig.PowerBox.InstanceId);
        _bus.Notify();

        (await next)[0].Device.ShouldBe(Rig.PowerBox);
    }

    [Fact]
    public async Task ADeviceThatArrivesDuringTheFirstReadIsNotMissed()
    {
        _bus.Attached.Remove(Rig.Camera.InstanceId);
        await using var watch = Watch(Token);
        var late = false;
        _bus.OnRead = () =>
        {
            // The list is made before the camera is in it: it attaches while the first read is under way.
            if (!late)
            {
                late = true;
                _bus.IsSubscribed.ShouldBeTrue();
                _bus.Notify();
            }
        };
        await Take(watch, 3);

        _bus.Plug(Rig.Camera);
        var change = (await Take(watch, 1))[0];

        change.Kind.ShouldBe(UsbChangeKind.Arrived);
        change.Device.ShouldBe(Rig.Camera);
    }

    [Fact]
    public async Task AWatchThatCanHearNothingMoreFailsInsteadOfGoingQuiet()
    {
        await using var watch = Watch(Token);
        await Take(watch, 4);

        _bus.Fail(new UsbException("gone deaf"));

        (await Should.ThrowAsync<UsbException>(async () => await watch.MoveNextAsync())).Message.ShouldBe("gone deaf");
        _bus.IsSubscribed.ShouldBeFalse();
    }

    [Fact]
    public async Task CancellingEndsTheWatchAndTheSubscription()
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Token);
        await using var watch = Watch(stop.Token);
        await Take(watch, 4);

        var next = watch.MoveNextAsync();
        await stop.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(async () => await next);
        _bus.IsSubscribed.ShouldBeFalse();
    }

    private sealed class StoppedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
