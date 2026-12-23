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
}

internal sealed class LinuxFileSystem : ILinuxFileSystem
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
}
