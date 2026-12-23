namespace KinetiX.Core.Tracking;

public sealed class TrackerDevice
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public TrackerType Type { get; set; } = TrackerType.Unknown;
    public bool IsConnected { get; set; }

    public TrackerDevice() { }

    public TrackerDevice(
        string id,
        string name,
        TrackerType type)
    {
        Id = id;
        Name = name;
        Type = type;
        IsConnected = true;
    }
}
