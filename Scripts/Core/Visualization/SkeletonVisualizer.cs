using Godot;
using System.Collections.Generic;
using KinetiX.Core.Tracking;

namespace KinetiX.Core.Visualization;

public partial class SkeletonVisualizer : Node3D
{
    private ImmediateMesh _mesh = null!;
    private MeshInstance3D _meshInstance = null!;
    private StandardMaterial3D _material = null!;

    private static readonly (string Parent, string Child)[] Connections =
    {
        ("body/hips", "body/spine"),
        ("body/spine", "body/chest"),
        ("body/chest", "body/upper_chest"),
        ("body/upper_chest", "body/neck"),
        ("body/neck", "hmd"),

        ("body/upper_chest", "body/left_shoulder"),
        ("body/left_shoulder", "body/left_upper_arm"),
        ("body/left_upper_arm", "body/left_forearm"),
        ("body/left_forearm", "body/left_hand"),

        ("body/upper_chest", "body/right_shoulder"),
        ("body/right_shoulder", "body/right_upper_arm"),
        ("body/right_upper_arm", "body/right_forearm"),
        ("body/right_forearm", "body/right_hand"),

        ("body/hips", "body/left_upper_leg"),
        ("body/left_upper_leg", "body/left_lower_leg"),
        ("body/left_lower_leg", "body/left_foot"),
        ("body/left_foot", "body/left_toes"),

        ("body/hips", "body/right_upper_leg"),
        ("body/right_upper_leg", "body/right_lower_leg"),
        ("body/right_lower_leg", "body/right_foot"),
        ("body/right_foot", "body/right_toes")
    };

    public override void _Ready()
    {
        _mesh = new ImmediateMesh();

        _material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(0.15f, 0.85f, 1.0f)
        };

        _meshInstance = new MeshInstance3D
        {
            Mesh = _mesh,
            MaterialOverride = _material
        };

        AddChild(_meshInstance);
    }

    public void UpdateSkeleton(
        IReadOnlyDictionary<string, TrackerPose> poses)
    {
        _mesh.ClearSurfaces();

        var vertices = new List<Vector3>(Connections.Length * 2);

        foreach (var connection in Connections)
        {
            if (!TryGetValidPosition(poses, connection.Parent, out Vector3 parent))
                continue;

            if (!TryGetValidPosition(poses, connection.Child, out Vector3 child))
                continue;

            vertices.Add(ToLocal(parent));
            vertices.Add(ToLocal(child));
        }

        if (vertices.Count == 0)
            return;

        _mesh.SurfaceBegin(Mesh.PrimitiveType.Lines, _material);

        foreach (Vector3 vertex in vertices)
            _mesh.SurfaceAddVertex(vertex);

        _mesh.SurfaceEnd();
    }

    private static bool TryGetValidPosition(
        IReadOnlyDictionary<string, TrackerPose> poses,
        string trackerId,
        out Vector3 position)
    {
        position = Vector3.Zero;

        if (!poses.TryGetValue(trackerId, out TrackerPose? pose))
            return false;

        if (!pose.IsValid)
            return false;

        position = new Vector3(
            pose.Position.X,
            pose.Position.Y,
            pose.Position.Z);

        return true;
    }
}
