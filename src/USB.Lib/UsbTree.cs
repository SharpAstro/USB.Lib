namespace SharpAstro.Usb;

/// <summary>Every USB device attached at one moment, and which hub each one hangs off. Immutable.</summary>
public sealed class UsbTree
{
    private readonly Dictionary<string, UsbDevice> _byId;
    private readonly Dictionary<string, List<UsbDevice>> _children;

    internal UsbTree(IEnumerable<UsbDevice> devices)
    {
        _byId = new Dictionary<string, UsbDevice>(StringComparer.OrdinalIgnoreCase);
        foreach (var device in devices)
        {
            _byId[device.InstanceId] = device;
        }

        // A device whose hub was not read (it left in the middle of the read) stands as a root rather than going missing.
        _children = new Dictionary<string, List<UsbDevice>>(StringComparer.OrdinalIgnoreCase);
        var roots = new List<UsbDevice>();
        foreach (var device in _byId.Values)
        {
            if (ParentOf(device) is not { } parent)
            {
                roots.Add(device);
            }
            else if (_children.TryGetValue(parent.InstanceId, out var siblings))
            {
                siblings.Add(device);
            }
            else
            {
                _children[parent.InstanceId] = [device];
            }
        }
        foreach (var siblings in _children.Values)
        {
            siblings.Sort(BySocket);
        }
        roots.Sort(BySocket);
        Roots = roots;

        var ordered = new List<UsbDevice>(_byId.Count);
        foreach (var root in roots)
        {
            AddWithChildren(root, ordered);
        }
        Devices = ordered;
    }

    /// <summary>Every device, each hub before what hangs off it, and the ports of a hub in order.</summary>
    public IReadOnlyList<UsbDevice> Devices { get; }

    /// <summary>The root hubs, one per bus.</summary>
    public IReadOnlyList<UsbDevice> Roots { get; }

    /// <summary>The device with this instance id, or null when it is not attached.</summary>
    public UsbDevice? Find(string instanceId) => _byId.GetValueOrDefault(instanceId);

    /// <summary>The hub <paramref name="device"/> is plugged into, or null for a root hub.</summary>
    public UsbDevice? ParentOf(UsbDevice device)
        => device.ParentInstanceId is { } parent ? _byId.GetValueOrDefault(parent) : null;

    /// <summary>What is plugged into <paramref name="hub"/>, in port order.</summary>
    public IReadOnlyList<UsbDevice> ChildrenOf(UsbDevice hub)
        => _children.TryGetValue(hub.InstanceId, out var children) ? children : [];

    /// <summary>The hubs between <paramref name="device"/> and the computer, the nearest first, the root hub last.</summary>
    public IReadOnlyList<UsbDevice> HubsAbove(UsbDevice device)
    {
        var hubs = new List<UsbDevice>();
        // Bounded by the number of devices: a description that named itself as its own ancestor would never end.
        for (var hub = ParentOf(device); hub is not null && hubs.Count < _byId.Count; hub = ParentOf(hub))
        {
            hubs.Add(hub);
        }
        return hubs;
    }

    private void AddWithChildren(UsbDevice device, List<UsbDevice> ordered)
    {
        ordered.Add(device);
        foreach (var child in ChildrenOf(device))
        {
            AddWithChildren(child, ordered);
        }
    }

    private static int BySocket(UsbDevice a, UsbDevice b)
    {
        var byPort = (a.Port ?? 0).CompareTo(b.Port ?? 0);
        return byPort != 0 ? byPort : StringComparer.OrdinalIgnoreCase.Compare(a.InstanceId, b.InstanceId);
    }
}
