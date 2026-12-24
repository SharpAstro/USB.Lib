using System.Runtime.InteropServices;

namespace SharpAstro.Usb.Linux;

/// <summary>The reads of <c>/sys</c> the Linux backend needs, behind a seam so a test can hand it a tree of its own.</summary>
internal interface ILinuxFileSystem
{
    /// <summary>The names in a directory; empty when it does not exist.</summary>
    IEnumerable<string> List(string directory);

    /// <summary>A link's final target as an absolute path, or null when it is not a link or does not resolve.</summary>
    string? ResolveLink(string path);

    /// <summary>A small text file's content, trimmed, or null when it cannot be read or is empty.</summary>
    string? ReadText(string path);

    /// <summary>The inode number of what a path leads to, links followed, or null when nothing is there.</summary>
    /// <exception cref="UsbException">The system would not say.</exception>
    ulong? InodeOf(string path);
}

internal sealed partial class LinuxFileSystem : ILinuxFileSystem
{
    public static LinuxFileSystem Instance { get; } = new LinuxFileSystem();

    public IEnumerable<string> List(string directory)
        => Directory.Exists(directory) ? Directory.EnumerateFileSystemEntries(directory).Select(static path => Path.GetFileName(path)) : [];

    public string? ResolveLink(string path)
    {
        try
        {
            return new FileInfo(path).ResolveLinkTarget(returnFinalTarget: true)?.FullName;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public string? ReadText(string path)
    {
        // A device that is just leaving takes its files with it, so one that existed a moment ago may not be read.
        try
        {
            return File.Exists(path) && File.ReadAllText(path).Trim() is { Length: > 0 } text ? text : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public unsafe ulong? InodeOf(string path)
    {
        StatxBuffer status;
        if (ReadStatus(AT_FDCWD, path, 0, STATX_INO, &status) == 0)
        {
            return status.stx_ino;
        }
        // Any other error is not a device that has left. Taken for one, it would empty the tree without a word.
        return Marshal.GetLastPInvokeError() is ENOENT or ENODEV ? null : throw LinuxError.Refused($"say what is at {path}");
    }

    private const int AT_FDCWD = -100;
    private const uint STATX_INO = 0x100;
    private const int ENOENT = 2;
    private const int ENODEV = 19;

    /// <summary>The one field that is read, of 256 bytes. Unlike stat's, their layout is the same on every processor.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 0x100)]
    private struct StatxBuffer
    {
        [FieldOffset(0x20)]
        public ulong stx_ino;
    }

    [LibraryImport("libc", EntryPoint = "statx", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static unsafe partial int ReadStatus(int directory, string path, int flags, uint mask, StatxBuffer* status);
}
