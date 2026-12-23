using Godot;

namespace KinetiX.Core;

public partial class XrInit : Node3D
{
    private XRInterface? _xrInterface;

    private XRCamera3D? _camera;
    private XRController3D? _leftController;
    private XRController3D? _rightController;

    private double _diagnosticTimer;
    private const double DiagnosticInterval = 2.0;

    public override void _Ready()
    {
        GD.Print("======================================");
        GD.Print("           KinetiX XR Init");
        GD.Print("======================================");

        FindXRNodes();
        InitializeOpenXR();
    }

    private void FindXRNodes()
    {
        _camera = GetNodeOrNull<XRCamera3D>(
            "XROrigin3D/Camera");

        _leftController = GetNodeOrNull<XRController3D>(
            "XROrigin3D/Left_Controller");

        _rightController = GetNodeOrNull<XRController3D>(
            "XROrigin3D/Right_Controller");

        GD.Print(
            $"HMD camera: {(_camera != null ? "Found" : "Missing")}");

        GD.Print(
            $"Left controller: {(_leftController != null ? "Found" : "Missing")}");

        GD.Print(
            $"Right controller: {(_rightController != null ? "Found" : "Missing")}");
    }

    private void InitializeOpenXR()
    {
        _xrInterface = XRServer.FindInterface("OpenXR");

        if (_xrInterface == null)
        {
            GD.PushError(
                "OpenXR interface is unavailable.");

            return;
        }

        if (!_xrInterface.IsInitialized())
        {
            GD.PushError(
                "OpenXR is not initialized. Check Project Settings > XR > OpenXR.");

            return;
        }

        GD.Print("OpenXR initialized successfully.");

        GetViewport().UseXR = true;

        GD.Print(
            $"Tracking status: {_xrInterface.GetTrackingStatus()}");

        PrintRuntimeInformation();

        GD.Print("XR rendering enabled.");
        GD.Print("======================================");
    }

    private void PrintRuntimeInformation()
    {
        if (_xrInterface == null)
            return;

        var systemInfo = _xrInterface.GetSystemInfo();

        GD.Print("===== OPENXR RUNTIME =====");

        foreach (var entry in systemInfo)
        {
            GD.Print($"{entry.Key}: {entry.Value}");
        }

        GD.Print("==========================");
    }

    public override void _Process(double delta)
    {
        if (_xrInterface == null || !_xrInterface.IsInitialized())
            return;

        _diagnosticTimer += delta;

        if (_diagnosticTimer < DiagnosticInterval)
            return;

        _diagnosticTimer = 0.0;

        PrintTrackingStatus();
    }

    private void PrintTrackingStatus()
    {
        GD.Print("===== TRACKING STATUS =====");

        if (_xrInterface != null)
        {
            GD.Print(
                $"OpenXR tracking status: {_xrInterface.GetTrackingStatus()}");
        }

        if (_camera != null)
        {
            GD.Print($"HMD position: {_camera.GlobalPosition}");
            GD.Print($"HMD rotation: {_camera.GlobalRotation}");
        }

        PrintControllerStatus("Left", _leftController);
        PrintControllerStatus("Right", _rightController);

        GD.Print("===========================");
    }

    private static void PrintControllerStatus(
        string name,
        XRController3D? controller)
    {
        if (controller == null)
            return;

        bool active = controller.GetIsActive();
        bool tracking = controller.GetHasTrackingData();

        GD.Print(
            $"{name} controller: Active={active}, Tracking={tracking}");

        if (tracking)
        {
            GD.Print(
                $"{name} position: {controller.GlobalPosition}");

            GD.Print(
                $"{name} rotation: {controller.GlobalRotation}");
        }
    }
}
