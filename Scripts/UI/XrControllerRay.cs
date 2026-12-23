using Godot;

namespace KinetiX.UI;

public partial class XrControllerRay : Node3D
{
    private const float RayLength = 10.0f;
    private const float TriggerThreshold = 0.75f;

    private XRController3D? _rightController;
    private RecordingPanel? _panel;
    private Node3D? _wristDisplay;

    private RayCast3D _ray = null!;
    private MeshInstance3D _rayVisual = null!;

    private bool _triggerDown;

    public override void _Ready()
    {
        var scene = GetTree().CurrentScene;

        _rightController = scene.GetNodeOrNull<XRController3D>(
            "XrPlayer/XROrigin3D/Right_Controller");

        _panel = scene.GetNodeOrNull<RecordingPanel>(
            "XrPlayer/XROrigin3D/Left_Controller/WristDisplay/SubViewport/RecordingPanel");

        _wristDisplay = _panel?.GetParent().GetParent() as Node3D;

        if (_rightController == null || _panel == null || _wristDisplay == null)
        {
            GD.PushError("XrControllerRay: Missing right controller, wrist display, or RecordingPanel.");
            return;
        }

        _rightController.InputFloatChanged += OnRightFloatChanged;

        BuildRay();
    }

    private void BuildRay()
    {
        _ray = new RayCast3D
        {
            Name = "UIRay",
            TargetPosition = new Vector3(0, 0, -RayLength),
            Enabled = true,
            CollideWithAreas = true,
            CollideWithBodies = false,
            CollisionMask = 1
        };

        _rightController!.AddChild(_ray);

        var box = new BoxMesh
        {
            Size = new Vector3(0.004f, 0.004f, 1.0f)
        };

        var material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(0.2f, 0.8f, 1.0f)
        };

        _rayVisual = new MeshInstance3D
        {
            Name = "UIRayVisual",
            Mesh = box,
            MaterialOverride = material,
            Visible = false
        };

        _rightController.AddChild(_rayVisual);
    }

    private void OnRightFloatChanged(string actionName, double value)
    {
        if (!actionName.Contains("trigger", System.StringComparison.OrdinalIgnoreCase))
            return;

        bool pressed = value >= TriggerThreshold;

        if (pressed && !_triggerDown)
            SendClick(true);

        if (!pressed && _triggerDown)
            SendClick(false);

        _triggerDown = pressed;
    }

    public override void _Process(double delta)
    {
        if (_ray == null || _panel == null ||
            _rightController == null || _wristDisplay == null)
            return;

        if (!_wristDisplay.Visible)
        {
            _rayVisual.Visible = false;
            return;
        }

        _ray.ForceRaycastUpdate();

        Vector3 rayStart = _rightController.GlobalPosition;
        Vector3 rayEnd = rayStart +
            (-_rightController.GlobalBasis.Z * RayLength);

        if (_ray.IsColliding())
        {
            Vector3 hit = _ray.GetCollisionPoint();
            rayEnd = hit;

            if (_ray.GetCollider() == _panel.GetPanelArea())
            {
                Vector2 viewportPosition = _panel.GetViewportPosition(hit);
                SendMouseMotion(viewportPosition);
            }
        }

        UpdateRayVisual(rayStart, rayEnd);
    }

    private void UpdateRayVisual(Vector3 start, Vector3 end)
    {
        Vector3 direction = end - start;
        float length = direction.Length();

        if (length < 0.001f)
        {
            _rayVisual.Visible = false;
            return;
        }

        _rayVisual.Visible = _wristDisplay!.Visible;
        _rayVisual.GlobalPosition = start + direction * 0.5f;
        _rayVisual.GlobalBasis = Basis.LookingAt(
            direction.Normalized(),
            Vector3.Up
        );
        _rayVisual.Scale = new Vector3(1, 1, length);
    }

    private void SendMouseMotion(Vector2 position)
    {
        if (_panel == null)
            return;

        var motion = new InputEventMouseMotion
        {
            Position = position,
            GlobalPosition = position
        };

        _panel.GetUIViewport().PushInput(motion);
    }

    private void SendClick(bool pressed)
    {
        if (_panel == null || _wristDisplay == null ||
            !_wristDisplay.Visible)
            return;

        if (!_ray.IsColliding() ||
            _ray.GetCollider() != _panel.GetPanelArea())
            return;

        Vector2 position = _panel.GetViewportPosition(
            _ray.GetCollisionPoint()
        );

        var mouseButton = new InputEventMouseButton
        {
            ButtonIndex = MouseButton.Left,
            Pressed = pressed,
            Position = position,
            GlobalPosition = position,
            ButtonMask = pressed ? MouseButtonMask.Left : (MouseButtonMask)0
        };

        _panel.GetUIViewport().PushInput(mouseButton);
    }

    public override void _ExitTree()
    {
        if (_rightController != null && IsInstanceValid(_rightController))
            _rightController.InputFloatChanged -= OnRightFloatChanged;
    }
}
