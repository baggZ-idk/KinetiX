namespace KinetiX.Core.Recording;

public sealed class RecordingMetadata
{
    public int FormatVersion { get; set; } = 1;

    public string Application { get; set; } = "KinetiX";

    public string ApplicationVersion { get; set; } = "0.1.0";

    public string RecordingName { get; set; } = "Untitled";

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    public double SampleRateHz { get; set; }

    public string PositionUnit { get; set; } = "meters";

    public string RotationFormat { get; set; } = "quaternion_xyzw";

    public string CoordinateSystem { get; set; } = "right_handed_y_up";
}
