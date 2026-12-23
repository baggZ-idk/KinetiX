using Godot;
using System;

namespace KinetiX.UI;

public partial class ControllerUiToggle : XRController3D
{
    private Node3D? _wristDisplay;

    public override void _Ready()
    {
        _wristDisplay = GetNodeOrNull<Node3D>("WristDisplay");

        if (_wristDisplay == null)
        {
            GD.PushError("ControllerUiToggle: WristDisplay not found.");
            return;
        }

        _wristDisplay.Visible = false;
        ButtonPressed += OnButtonPressed;
    }

    private void OnButtonPressed(string actionName)
    {
        GD.Print($"LEFT BUTTON ACTION: [{actionName}]");


        if (!actionName.Contains("secondary", StringComparison.OrdinalIgnoreCase))
            return;

        if (_wristDisplay == null)
            return;

        _wristDisplay.Visible = !_wristDisplay.Visible;
        GD.Print($"Wrist UI: {(_wristDisplay.Visible ? "Enabled" : "Disabled")}");
    }

    public override void _ExitTree()
    {
        ButtonPressed -= OnButtonPressed;
    }
}