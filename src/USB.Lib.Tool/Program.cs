using Microsoft.Extensions.Logging;
using SharpAstro.Usb;

// usbtree           print the tree, then every arrival and removal until Ctrl+C
// usbtree --once    print the tree and end
if (args is not ([] or ["--once"]))
{
    Console.Error.WriteLine("usage: usbtree [--once]");
    return 2;
}

var tree = UsbDevices.Read();
foreach (var device in tree.Devices)
{
    Console.WriteLine($"{new string(' ', 2 * tree.HubsAbove(device).Count)}{Describe(device)}");
}
Console.WriteLine($"{tree.Devices.Count} device(s) on {tree.Roots.Count} bus(es)");
if (args is ["--once"])
{
    return 0;
}

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stop.Cancel();
};
Console.WriteLine("watching; Ctrl+C ends it");
try
{
    await foreach (var change in UsbDevices.WatchAsync(new ConsoleLogger(), cancellationToken: stop.Token))
    {
        if (change.Kind is UsbChangeKind.Present)
        {
            continue; // printed above
        }
        var hub = change.Tree.ParentOf(change.Device);
        Console.WriteLine($"{change.At.ToLocalTime():HH:mm:ss.fff} {(change.IsSystemTime ? "recorded" : "seen    ")} "
            + $"{change.Kind,-7} {Describe(change.Device)}{(hub is null ? "" : $" on {hub.DisplayName}")}");
    }
}
catch (OperationCanceledException) when (stop.IsCancellationRequested)
{
}
return 0;

static string Describe(UsbDevice device)
{
    var ids = device.VendorId is { } vid && device.ProductId is { } pid ? $"{vid:x4}:{pid:x4} " : "";
    var port = device.Port is { } number ? $"port {number}: " : "";
    var system = device.SystemName is { } name && name != device.DisplayName ? $" [{name}]" : "";
    var serial = device.SerialNumber is { } text ? $" serial {text}" : "";
    var since = device.ArrivedAt is { } at ? $" since {at.ToLocalTime():yyyy-MM-dd HH:mm:ss}" : "";
    // Two sockets of one computer can otherwise print the same: the same port of a root hub of the same name.
    var location = device.LocationPath is { } path ? $" at {path}" : "";
    return $"{port}{ids}{device.DisplayName}{system}{(device.IsHub ? " (hub)" : "")}{serial}{since}{location}";
}

/// <summary>
/// The watch's own lines beside the changes, so that a run on a bench says whether Windows or Linux told it anything, and when:
/// a change is printed with the time the system recorded, which is not when the watch heard of it.
/// </summary>
internal sealed class ConsoleLogger : ILogger
{
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        => Console.WriteLine($"{TimeProvider.System.GetLocalNow():HH:mm:ss.fff} log      {formatter(state, exception)}");
}
