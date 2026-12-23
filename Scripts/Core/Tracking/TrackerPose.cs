namespace KinetiX.Core.Tracking;

public sealed class TrackerPose
{
    public Vector3Data Position { get; set; } = new();
    public QuaternionData Rotation { get; set; } = new();
    public bool IsValid { get; set; }

    public TrackerPose() { }

    public TrackerPose(
        Vector3Data position,
        QuaternionData rotation,
        bool isValid = true)
    {
        Position = position;
        Rotation = rotation;
        IsValid = isValid;
    }
}
