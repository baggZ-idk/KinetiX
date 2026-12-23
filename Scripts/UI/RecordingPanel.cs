using Godot;
using System;
using System.Collections.Generic;
using KinetiX.Core.Recording;
using KinetiX.Core.Tracking;

namespace KinetiX.UI;

public partial class RecordingPanel : CanvasLayer
{
    private RecordingManager? _manager;

    private Label _statusLabel = null!;
    private Label _timerLabel = null!;
    private Label _frameLabel = null!;
    private Label _saveLabel = null!;
    private Label _selectionLabel = null!;

    private Button _recordButton = null!;
    private Button _stopButton = null!;

    private Button _upperButton = null!;
    private Button _handsHeadButton = null!;
    private Button _fullButton = null!;

    private VBoxContainer _trackerListContainer = null!;

    private readonly List<Button> _presetButtons = new();
    private readonly Dictionary<string, CheckBox> _trackerChecks = new();

    private string _trackerListSignature = "";
    private double _updateTimer;

    public override void _Ready()
    {

        _statusLabel = GetNode<Label>("Root/Panel/MainLayout/Columns/RecordingColumn/RecordingLayout/StatusLabel");
        _timerLabel = GetNode<Label>("Root/Panel/MainLayout/Columns/RecordingColumn/RecordingLayout/TimerLabel");
        _frameLabel = GetNode<Label>("Root/Panel/MainLayout/Columns/RecordingColumn/RecordingLayout/FrameLabel");
        _saveLabel = GetNode<Label>("Root/Panel/MainLayout/Columns/RecordingColumn/RecordingLayout/SaveLabel");
        _recordButton = GetNode<Button>("Root/Panel/MainLayout/Columns/RecordingColumn/RecordingLayout/RecordButton");
        _stopButton = GetNode<Button>("Root/Panel/MainLayout/Columns/RecordingColumn/RecordingLayout/StopButton");

        _selectionLabel = GetNode<Label>("Root/Panel/MainLayout/Columns/TrackerColumn/TrackerLayout/SelectionLabel");
        _upperButton = GetNode<Button>("Root/Panel/MainLayout/Columns/TrackerColumn/TrackerLayout/PresetRow/UpperButton");
        _handsHeadButton = GetNode<Button>("Root/Panel/MainLayout/Columns/TrackerColumn/TrackerLayout/PresetRow/HandsHeadButton");
        _fullButton = GetNode<Button>("Root/Panel/MainLayout/Columns/TrackerColumn/TrackerLayout/PresetRow/FullButton");
        _trackerListContainer = GetNode<VBoxContainer>("Root/Panel/MainLayout/Columns/TrackerColumn/TrackerLayout/TrackerScroll/TrackerList");

        _manager = GetTree().CurrentScene
            .GetNodeOrNull<RecordingManager>("XrPlayer/RecordingManager");

        if (_manager == null)
        {
            GD.PushError("RecordingPanel could not find RecordingManager.");
            return;
        }

        _recordButton.Pressed += OnRecordPressed;
        _stopButton.Pressed += OnStopPressed;

        _upperButton.Pressed += () => ApplyPreset(TrackerSelectionPreset.UpperBody);
        _handsHeadButton.Pressed += () => ApplyPreset(TrackerSelectionPreset.HandsAndHead);
        _fullButton.Pressed += () => ApplyPreset(TrackerSelectionPreset.FullBody);

        _presetButtons.Add(_upperButton);
        _presetButtons.Add(_handsHeadButton);
        _presetButtons.Add(_fullButton);

        RefreshTrackerList(true);
        UpdateInterface();
    }

    private void ApplyPreset(TrackerSelectionPreset preset)
    {
        if (_manager == null || _manager.IsRecording)
            return;

        _manager.ApplyTrackerPreset(preset);
        RefreshTrackerList(true);
        UpdateInterface();
    }

    private void RefreshTrackerList(bool force = false)
    {
        if (_manager == null)
            return;

        List<TrackerDevice> trackers = new();

        foreach (TrackerDevice tracker in _manager.AvailableTrackers)
            trackers.Add(tracker);

        string signature = string.Join(
            "|",
            trackers.ConvertAll(tracker => tracker.Id));

        if (!force && signature == _trackerListSignature)
            return;

        _trackerListSignature = signature;

        foreach (Node child in _trackerListContainer.GetChildren())
            child.QueueFree();

        _trackerChecks.Clear();

        foreach (TrackerDevice tracker in trackers)
        {
            string trackerId = tracker.Id;

            var check = new CheckBox
            {
                Text = tracker.IsConnected
                    ? tracker.Name
                    : $"{tracker.Name} (OFFLINE)",

                ButtonPressed = _manager.IsTrackerEnabled(trackerId),
                CustomMinimumSize = new Vector2(0, 38),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            };

            check.Toggled += enabled =>
            {
                if (_manager == null)
                    return;

                _manager.SetTrackerEnabled(trackerId, enabled);
                UpdateSelectionSummary();
            };

            _trackerChecks.Add(trackerId, check);
            _trackerListContainer.AddChild(check);
        }

        UpdateSelectionSummary();
    }

    private void UpdateSelectionSummary()
    {
        if (_manager == null)
            return;

        _selectionLabel.Text =
            $"{_manager.TrackerPreset} — " +
            $"{_manager.SelectedTrackerCount}/" +
            $"{_trackerChecks.Count} selected";
    }

    private void OnRecordPressed()
    {
        if (_manager == null)
            return;

        if (_manager.StartRecording())
        {
            _saveLabel.Text = "";
            UpdateInterface();
        }
    }

    private async void OnStopPressed()
    {
        if (_manager == null)
            return;

        _recordButton.Disabled = true;
        _stopButton.Disabled = true;
        _statusLabel.Text = "SAVING...";

        try
        {
            string? path = await _manager.StopRecordingAsync();

            _saveLabel.Text = path != null
                ? $"Saved:\n{path}"
                : "No recording was active.";
        }
        catch (Exception exception)
        {
            GD.PushError($"Recording save failed: {exception}");
            _saveLabel.Text = "SAVE FAILED. Check the output log.";
        }

        UpdateInterface();
    }

    public override void _Process(double delta)
    {
        _updateTimer += delta;

        if (_updateTimer < 0.1)
            return;

        _updateTimer = 0;

        RefreshTrackerList();
        UpdateInterface();
    }

    private void UpdateInterface()
    {
        if (_manager == null)
            return;

        bool recording = _manager.IsRecording;

        _statusLabel.Text = recording ? "RECORDING" : "READY";

        _recordButton.Disabled = recording;
        _stopButton.Disabled = !recording;

        foreach (Button button in _presetButtons)
            button.Disabled = recording;

        foreach (CheckBox check in _trackerChecks.Values)
            check.Disabled = recording;

        _frameLabel.Text = $"Frames: {_manager.FrameCount}";

        TimeSpan time = TimeSpan.FromSeconds(_manager.ElapsedSeconds);

        _timerLabel.Text =
            $"{(int)time.TotalHours:00}:" +
            $"{time.Minutes:00}:" +
            $"{time.Seconds:00}." +
            $"{time.Milliseconds:000}";

        UpdateSelectionSummary();
    }

    public Area3D GetPanelArea()
    {
        return GetParent()
            .GetParent()
            .GetNode<Area3D>("PanelHitArea");
    }

    public SubViewport GetUIViewport()
    {
        return GetViewport() as SubViewport
            ?? throw new InvalidOperationException(
                "RecordingPanel is not inside a SubViewport.");
    }

    public Vector2 GetViewportPosition(Vector3 worldHitPosition)
    {
        Area3D panelArea = GetPanelArea();

        var collisionShape = panelArea
            .GetNode<CollisionShape3D>("CollisionShape3D");

        if (collisionShape.Shape is not BoxShape3D box)
            throw new InvalidOperationException(
                "PanelHitArea must use a BoxShape3D.");

        Vector3 local = panelArea.ToLocal(worldHitPosition);

        float u = local.X / box.Size.X + 0.5f;
        float v = 0.5f - local.Y / box.Size.Y;

        Vector2I viewportSize = GetUIViewport().Size;

        return new Vector2(
            Mathf.Clamp(u, 0f, 1f) * viewportSize.X,
            Mathf.Clamp(v, 0f, 1f) * viewportSize.Y
        );
    }
}
