using KinetiX.Core.Tracking;

namespace KinetiX.Core.Recording;

public sealed class RecordingFrame
{

    public long TimestampUs { get; set; }

    public Dictionary<string, TrackerPose> Trackers { get; set; } = new();
}
