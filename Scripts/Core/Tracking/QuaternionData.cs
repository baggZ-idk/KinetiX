namespace KinetiX.Core.Tracking;

public sealed class QuaternionData
{
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public float W { get; set; } = 1.0f;

    public QuaternionData() { }

    public QuaternionData(float x, float y, float z, float w)
    {
        X = x;
        Y = y;
        Z = z;
        W = w;
    }
}
