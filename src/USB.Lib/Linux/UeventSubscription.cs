using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace SharpAstro.Usb.Linux;

/// <summary>
/// The kernel's device events over a netlink socket. It waits in the runtime's own socket engine, so it holds no thread.
/// </summary>
internal sealed partial class UeventSubscription : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new CancellationTokenSource();
    private readonly Socket _socket;
    private readonly Task _pump;

    private UeventSubscription(Socket socket, Action changed, Action<Exception> failed)
    {
        _socket = socket;
        _pump = PumpAsync(changed, failed);
    }

    public static UeventSubscription Start(Action changed, Action<Exception> failed)
        => new UeventSubscription(Open(), changed, failed);

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _pump.ConfigureAwait(false);
        _socket.Dispose();
        _stop.Dispose();
    }

    private async Task PumpAsync(Action changed, Action<Exception> failed)
    {
        // The kernel's own bound on one event, with room for udev's additions.
        var buffer = new byte[64 * 1024];
        try
        {
            while (true)
            {
                try
                {
                    var length = await _socket.ReceiveAsync(buffer, SocketFlags.None, _stop.Token).ConfigureAwait(false);
                    if (Uevent.IsUsbDevice(buffer.AsSpan(0, length)))
                    {
                        changed();
                    }
                }
                catch (SocketException ex) when (ex.SocketErrorCode is SocketError.NoBufferSpaceAvailable)
                {
                    // More came than the socket holds, and some were dropped. Reported once per overflow. The tree is read
                    // whole anyway, so this is one more reason to read it and nothing is lost.
                    changed();
                }
            }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            failed(new UsbException("The kernel stopped reporting USB arrivals and removals.", ex));
        }
    }

    private static unsafe Socket Open()
    {
        var descriptor = OpenNetlink(AF_NETLINK, SOCK_RAW | SOCK_CLOEXEC, NETLINK_KOBJECT_UEVENT);
        if (descriptor < 0)
        {
            throw Refused("open the kernel's device events");
        }
        var handle = new SafeSocketHandle(descriptor, ownsHandle: true);
        try
        {
            // After udev has set a new device's rights where udev runs, so that a caller may open what just arrived. Straight
            // from the kernel where it does not (a container).
            var address = new sockaddr_nl { nl_family = AF_NETLINK, nl_groups = File.Exists("/run/udev/control") ? GroupUdev : GroupKernel };
            if (Bind(descriptor, &address, (uint)sizeof(sockaddr_nl)) != 0)
            {
                throw Refused("listen to the kernel's device events");
            }
            return new Socket(handle);
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    private static UsbException Refused(string what)
        => new UsbException($"Linux would not {what}: {Marshal.GetLastPInvokeErrorMessage()} (errno {Marshal.GetLastPInvokeError()}).");

    private const int AF_NETLINK = 16;
    private const int SOCK_RAW = 3;
    private const int SOCK_CLOEXEC = 0x80000;
    private const int NETLINK_KOBJECT_UEVENT = 15;
    private const uint GroupKernel = 1;
    private const uint GroupUdev = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct sockaddr_nl
    {
        public ushort nl_family;
        public ushort nl_pad;
        public uint nl_pid;
        public uint nl_groups;
    }

    [LibraryImport("libc", EntryPoint = "socket", SetLastError = true)]
    private static partial int OpenNetlink(int domain, int type, int protocol);

    [LibraryImport("libc", EntryPoint = "bind", SetLastError = true)]
    private static unsafe partial int Bind(int descriptor, sockaddr_nl* address, uint addressLength);
}
