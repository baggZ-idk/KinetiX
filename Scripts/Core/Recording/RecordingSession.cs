using System.Diagnostics;
using KinetiX.Core.Tracking;

namespace KinetiX.Core.Recording;

public sealed class RecordingSession
{
    private readonly long _startTimestamp;
    private long _lastTimestampUs = -1;
    private bool _stopped;

    public MocapRecording Recording { get; }

    public bool IsRecording => !_stopped;

    public RecordingSession(
        string recordingName,
        IEnumerable<TrackerDevice> trackers)
    {
        ArgumentNullException.ThrowIfNull(trackers);

        Recording = new MocapRecording
        {
            Metadata = new RecordingMetadata
            {
                RecordingName = recordingName,
                CreatedUtc = DateTime.UtcNow
            },
            Trackers = trackers
                .Select(t => new TrackerDevice(t.Id, t.Name, t.Type))
                .ToList()
        };

        _startTimestamp = Stopwatch.GetTimestamp();
    }

    public void AddFrame(
        IReadOnlyDictionary<string, TrackerPose> poses)
    {
        ArgumentNullException.ThrowIfNull(poses);

        if (_stopped)
            throw new InvalidOperationException(
                "Cannot add frames to a stopped recording.");

        long elapsedTicks =
            Stopwatch.GetTimestamp() - _startTimestamp;

        long timestampUs =
            elapsedTicks * 1_000_000L / Stopwatch.Frequency;


        timestampUs = Math.Max(timestampUs, _lastTimestampUs + 1);

        _lastTimestampUs = timestampUs;

        var frame = new RecordingFrame
        {
            TimestampUs = timestampUs,
            Trackers = poses.ToDictionary(
                pair => pair.Key,
                pair => new TrackerPose(
                    new Vector3Data(
                        pair.Value.Position.X,
                        pair.Value.Position.Y,
                        pair.Value.Position.Z),
                    new QuaternionData(
                        pair.Value.Rotation.X,
                        pair.Value.Rotation.Y,
                        pair.Value.Rotation.Z,
                        pair.Value.Rotation.W),
                    pair.Value.IsValid))
        };

        Recording.Frames.Add(frame);
    }

    public MocapRecording Stop()
    {
        if (!_stopped)
        {
            _stopped = true;

            Recording.DurationUs =
                Math.Max(0, _lastTimestampUs);
        }

        return Recording;
    }
}
