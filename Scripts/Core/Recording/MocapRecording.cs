using KinetiX.Core.Tracking;

namespace KinetiX.Core.Recording;

public sealed class MocapRecording
{
    public RecordingMetadata Metadata { get; set; } = new();

    public List<TrackerDevice> Trackers { get; set; } = new();

    public List<RecordingFrame> Frames { get; set; } = new();

    public long DurationUs { get; set; }
}
