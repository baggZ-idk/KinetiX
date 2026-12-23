using Godot;

namespace KinetiX.UI;

public partial class WristDisplay : Node3D
{
    private SubViewport? _viewport;
    private MeshInstance3D? _displayMesh;
    private StandardMaterial3D? _material;

    public override void _Ready()
    {
        _viewport = GetNode<SubViewport>("SubViewport");
        _displayMesh = GetNode<MeshInstance3D>("MeshInstance3D");

        _viewport.Size = new Vector2I(1024, 704);
        _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;

        _material = new StandardMaterial3D
        {
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
        };

        _displayMesh.MaterialOverride = _material;

        CallDeferred(MethodName.AssignViewportTexture);
    }

    private void AssignViewportTexture()
    {
        if (_viewport == null || _material == null)
            return;

        _material.AlbedoTexture = _viewport.GetTexture();
    }
}
