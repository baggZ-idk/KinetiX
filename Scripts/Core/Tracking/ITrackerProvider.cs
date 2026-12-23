namespace KinetiX.Core.Tracking;

public interface ITrackerProvider
{
    string ProviderId { get; }

    IReadOnlyCollection<TrackerDevice> GetTrackers();

    bool TryGetPose(
        string trackerId,
        out TrackerPose pose);
}
