
using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using KinetiX.Core.Export;
using KinetiX.Core.Tracking;
using KinetiX.Core.Tracking.Meta;
using KinetiX.Core.Visualization;

namespace KinetiX.Core.Recording;

public partial class RecordingManager : Node
{
    private XRCamera3D? _camera;
    private XRController3D? _leftController;
    private XRController3D? _rightController;
    private XROrigin3D? _xrOrigin;
    private MetaBodyTrackingProvider? _bodyTrackingProvider;
    private readonly TrackerManager _trackerManager = new();
    private SkeletonVisualizer? _skeletonVisualizer;

    private RecordingSession? _session;

    private TrackerSelectionPreset _trackerPreset =
        TrackerSelectionPreset.FullBody;

    private readonly HashSet<string> _enabledTrackerIds =
        new(StringComparer.Ordinal);

    private bool _waitingForStoragePermission;
    private double _permissionCheckTimer;
    private double _bodyDiagnosticTimer;
    private const double BodyDiagnosticInterval = 2.0;
    private readonly Dictionary<string, bool> _lastBodyJointValidity = new();

    private const double PermissionCheckInterval = 0.5;

    private const string StorageSettingsAction =
        "android.settings.MANAGE_APP_ALL_FILES_ACCESS_PERMISSION";







    private static string GetRecordingDirectory()
    {
        string homeDirectory =
            OS.GetName() == "Android"
                ? "/sdcard/KinetiX"
                : System.Environment.GetFolderPath(
                    System.Environment.SpecialFolder.UserProfile);

        return Path.Combine(homeDirectory, "Recordings");
    }





    private static GodotObject GetJavaClass(string className)
    {
        GodotObject wrapper = Engine.GetSingleton("JavaClassWrapper");

        return wrapper
            .Call("wrap", className)
            .AsGodotObject();
    }

    private bool HasStoragePermission()
    {
        if (OS.GetName() != "Android")
            return true;

        try
        {
            GodotObject environment =
                GetJavaClass("android.os.Environment");

            return environment
                .Call("isExternalStorageManager")
                .AsBool();
        }
        catch (Exception e)
        {
            GD.PushError(
                $"Storage permission check failed: {e.Message}");

            return false;
        }
    }

    private void RequestStoragePermission()
    {
        if (OS.GetName() != "Android")
            return;

        try
        {
            if (!Engine.HasSingleton("AndroidRuntime") ||
                !Engine.HasSingleton("JavaClassWrapper"))
            {
                GD.PushError(
                    "AndroidRuntime or JavaClassWrapper is unavailable.");

                return;
            }

            GodotObject runtime =
                Engine.GetSingleton("AndroidRuntime");

            GodotObject activity = runtime
                .Call("getActivity")
                .AsGodotObject();

            GodotObject intentClass =
                GetJavaClass("android.content.Intent");

            GodotObject uriClass =
                GetJavaClass("android.net.Uri");

            string packageName = activity
                .Call("getPackageName")
                .AsString();

            GodotObject intent = intentClass
                .Call("Intent")
                .AsGodotObject();

            GodotObject uri = uriClass
                .Call("parse", $"package:{packageName}")
                .AsGodotObject();

            intent.Call(
                "setAction",
                StorageSettingsAction);

            intent.Call("setData", uri);

            activity.Call("startActivity", intent);

            _waitingForStoragePermission = true;

            GD.Print(
                "Opened Android all-files access settings.");
        }
        catch (Exception e)
        {
            GD.PushError(
                $"Could not open Android storage settings: {e.Message}");
        }
    }

    private bool EnsureStoragePermission()
    {
        if (HasStoragePermission())
            return true;

        GD.PushWarning(
            "KinetiX requires storage access to save recordings.");

        RequestStoragePermission();

        return false;
    }





    public bool IsRecording =>
        _session?.IsRecording == true;

    public bool HasRequiredStoragePermission =>
        HasStoragePermission();

    public int FrameCount =>
        _session?.Recording.Frames.Count ?? 0;

    public double ElapsedSeconds =>
        _session == null
            ? 0
            : _session.Recording.DurationUs / 1_000_000.0;

    public IEnumerable<TrackerDevice> AvailableTrackers =>
        _trackerManager.Trackers;

    public TrackerSelectionPreset TrackerPreset => _trackerPreset;

    public bool IsTrackerEnabled(string trackerId) =>
        _enabledTrackerIds.Contains(trackerId);

    public int SelectedTrackerCount
    {
        get
        {
            int count = 0;

            foreach (TrackerDevice tracker in _trackerManager.Trackers)
            {
                if (_enabledTrackerIds.Contains(tracker.Id))
                    count++;
            }

            return count;
        }
    }

    public void ApplyTrackerPreset(TrackerSelectionPreset preset)
    {
        if (IsRecording)
            return;

        if (preset == TrackerSelectionPreset.Custom)
            return;

        _trackerPreset = preset;
        _enabledTrackerIds.Clear();

        foreach (TrackerDevice tracker in _trackerManager.Trackers)
        {
            if (IsIncludedInPreset(tracker.Type, preset))
                _enabledTrackerIds.Add(tracker.Id);
        }
    }

    public void SetTrackerEnabled(string trackerId, bool enabled)
    {
        if (IsRecording || string.IsNullOrWhiteSpace(trackerId))
            return;

        if (enabled)
            _enabledTrackerIds.Add(trackerId);
        else
            _enabledTrackerIds.Remove(trackerId);

        _trackerPreset = TrackerSelectionPreset.Custom;
    }

    private static bool IsIncludedInPreset(
        TrackerType type,
        TrackerSelectionPreset preset)
    {
        if (preset == TrackerSelectionPreset.FullBody)
            return true;

        if (preset == TrackerSelectionPreset.HandsAndHead)
        {
            return type == TrackerType.Head ||
                   type == TrackerType.LeftHand ||
                   type == TrackerType.RightHand;
        }

        if (preset == TrackerSelectionPreset.UpperBody)
        {
            return type == TrackerType.Head ||
                   type == TrackerType.Hips ||
                   type == TrackerType.Spine ||
                   type == TrackerType.Chest ||
                   type == TrackerType.UpperChest ||
                   type == TrackerType.Neck ||
                   type == TrackerType.LeftShoulder ||
                   type == TrackerType.RightShoulder ||
                   type == TrackerType.LeftUpperArm ||
                   type == TrackerType.RightUpperArm ||
                   type == TrackerType.LeftElbow ||
                   type == TrackerType.RightElbow ||
                   type == TrackerType.LeftHand ||
                   type == TrackerType.RightHand;
        }

        return false;
    }





    public override void _Ready()
    {
        Node player = GetParent();

        _camera = player.GetNodeOrNull<XRCamera3D>(
            "XROrigin3D/Camera");

        _leftController = player.GetNodeOrNull<XRController3D>(
            "XROrigin3D/Left_Controller");

        _rightController = player.GetNodeOrNull<XRController3D>(
            "XROrigin3D/Right_Controller");

        _xrOrigin = player.GetNodeOrNull<XROrigin3D>(
            "XROrigin3D");


        _trackerManager.RegisterTracker(
            new TrackerDevice("hmd", "Head Mounted Display", TrackerType.Head));

        _trackerManager.RegisterTracker(
            new TrackerDevice("left_controller", "Left Controller", TrackerType.LeftHand));

        _trackerManager.RegisterTracker(
            new TrackerDevice("right_controller", "Right Controller", TrackerType.RightHand));


        if (_xrOrigin != null)
        {
            _bodyTrackingProvider =
                new MetaBodyTrackingProvider(_xrOrigin);

            _trackerManager.RegisterProvider(_bodyTrackingProvider);
        }


        _trackerManager.DiscoverXrTrackers();


        ApplyTrackerPreset(TrackerSelectionPreset.FullBody);

        _skeletonVisualizer = new SkeletonVisualizer();
        AddChild(_skeletonVisualizer);

        GD.Print($"Registered trackers: {_trackerManager.Trackers.Count}");

        foreach (TrackerDevice tracker in _trackerManager.Trackers)
            GD.Print($"  TRACKER: {tracker.Id} ({tracker.Name})");

        GD.Print("===== Recording Manager =====");
        GD.Print($"HMD: {_camera != null}");
        GD.Print($"Left controller: {_leftController != null}");
        GD.Print($"Right controller: {_rightController != null}");
        GD.Print($"XR origin: {_xrOrigin != null}");
        GD.Print($"Meta body tracker available: "
            + $"{_bodyTrackingProvider?.IsAvailable == true}");
        GD.Print($"Recording directory: {GetRecordingDirectory()}");

        if (OS.GetName() == "Android")
        {
            if (!HasStoragePermission())
            {
                GD.Print("Storage permission is required.");
                RequestStoragePermission();
            }
            else
            {
                GD.Print("Storage permission already granted.");
            }
        }
    }





    public override void _Process(double delta)
    {
        if (_waitingForStoragePermission)
        {
            _permissionCheckTimer += delta;

            if (_permissionCheckTimer >= PermissionCheckInterval)
            {
                _permissionCheckTimer = 0;

                if (HasStoragePermission())
                {
                    _waitingForStoragePermission = false;

                    GD.Print("==============================");
                    GD.Print("Storage permission granted!");
                    GD.Print(
                        $"Recording directory: {GetRecordingDirectory()}");
                    GD.Print("==============================");
                }
            }
        }

        UpdateBodyTrackingDiagnostics(delta);


        Dictionary<string, TrackerPose> poses =
            _trackerManager.CollectPoses(_xrOrigin);


        if (_trackerPreset == TrackerSelectionPreset.FullBody)
        {
            foreach (TrackerDevice tracker in _trackerManager.Trackers)
                _enabledTrackerIds.Add(tracker.Id);
        }


        if (_camera != null)
        {
            poses["hmd"] = CreatePose(
                _camera.GlobalPosition,
                _camera.GlobalBasis.GetRotationQuaternion(),
                true);
        }

        if (_leftController != null)
        {
            bool valid =
                _leftController.GetIsActive() &&
                _leftController.GetHasTrackingData();

            poses["left_controller"] = CreatePose(
                _leftController.GlobalPosition,
                _leftController.GlobalBasis.GetRotationQuaternion(),
                valid);
        }

        if (_rightController != null)
        {
            bool valid =
                _rightController.GetIsActive() &&
                _rightController.GetHasTrackingData();

            poses["right_controller"] = CreatePose(
                _rightController.GlobalPosition,
                _rightController.GlobalBasis.GetRotationQuaternion(),
                valid);
        }

        _skeletonVisualizer?.UpdateSkeleton(poses);

        if (!IsRecording || _session == null)
            return;


        foreach (TrackerDevice tracker in _trackerManager.Trackers)
        {
            if (!_enabledTrackerIds.Contains(tracker.Id))
                continue;

            int existingIndex = _session.Recording.Trackers.FindIndex(
                existing => existing.Id == tracker.Id);

            if (existingIndex < 0)
            {
                _session.Recording.Trackers.Add(new TrackerDevice(
                    tracker.Id,
                    tracker.Name,
                    tracker.Type)
                {
                    IsConnected = tracker.IsConnected
                });
            }
            else
            {
                _session.Recording.Trackers[existingIndex].IsConnected =
                    tracker.IsConnected;
            }
        }


        Dictionary<string, TrackerPose> selectedPoses = new();

        foreach (KeyValuePair<string, TrackerPose> entry in poses)
        {
            if (_enabledTrackerIds.Contains(entry.Key))
                selectedPoses.Add(entry.Key, entry.Value);
        }

        _session.AddFrame(selectedPoses);
    }





    private void UpdateBodyTrackingDiagnostics(double delta)
    {
        if (_bodyTrackingProvider == null)
            return;

        _bodyDiagnosticTimer += delta;

        if (_bodyDiagnosticTimer < BodyDiagnosticInterval)
            return;

        _bodyDiagnosticTimer = 0;

        bool available = _bodyTrackingProvider.IsAvailable;
        bool tracking = _bodyTrackingProvider.HasTrackingData;

        int validCount = 0;
        int invalidCount = 0;

        foreach (TrackerDevice tracker in
            _bodyTrackingProvider.GetTrackers())
        {
            bool found = _bodyTrackingProvider.TryGetPose(
                tracker.Id,
                out TrackerPose pose);

            bool valid = found && pose.IsValid;

            if (valid)
                validCount++;
            else
                invalidCount++;

            if (!_lastBodyJointValidity.TryGetValue(
                tracker.Id, out bool previous) || previous != valid)
            {
                _lastBodyJointValidity[tracker.Id] = valid;

                GD.Print(
                    $"BODY JOINT: {tracker.Id} = "
                    + $"{(valid ? "VALID" : "INVALID")}");
            }
        }

        GD.Print(
            $"META BODY STATUS: Available={available}, "
            + $"Tracking={tracking}, "
            + $"Valid joints={validCount}, "
            + $"Invalid joints={invalidCount}");
    }





    public bool StartRecording()
    {
        if (IsRecording)
            return false;

        if (!EnsureStoragePermission())
            return false;

        if (_camera == null ||
            _leftController == null ||
            _rightController == null)
        {
            GD.PushError(
                "Cannot record: XR tracking nodes are missing.");

            return false;
        }

        string name =
            $"Recording_{DateTime.UtcNow:yyyyMMdd_HHmmss_fff}";

        _trackerManager.RefreshProviders();
        _trackerManager.DiscoverXrTrackers();

        List<TrackerDevice> selectedTrackers = new();

        foreach (TrackerDevice tracker in _trackerManager.Trackers)
        {
            if (_enabledTrackerIds.Contains(tracker.Id))
                selectedTrackers.Add(tracker);
        }

        if (selectedTrackers.Count == 0)
        {
            GD.PushWarning(
                "Cannot record: no trackers are selected.");

            return false;
        }

        _session = new RecordingSession(
            name,
            selectedTrackers);

        GD.Print(
            $"Started recording: {name} " +
            $"({selectedTrackers.Count} selected trackers)");

        return true;
    }

    private static TrackerPose CreatePose(
        Vector3 position,
        Quaternion rotation,
        bool valid)
    {
        return new TrackerPose(
            new Vector3Data(
                position.X,
                position.Y,
                position.Z),
            new QuaternionData(
                rotation.X,
                rotation.Y,
                rotation.Z,
                rotation.W),
            valid);
    }





    public async Task<string?> StopRecordingAsync()
    {
        if (!IsRecording || _session == null)
            return null;

        if (!EnsureStoragePermission())
            return null;

        MocapRecording recording = _session.Stop();
        _session = null;

        double durationSeconds =
            recording.DurationUs / 1_000_000.0;

        if (durationSeconds > 0)
        {
            recording.Metadata.SampleRateHz =
                recording.Frames.Count / durationSeconds;
        }

        string directory = GetRecordingDirectory();
        string fileName =
            $"{recording.Metadata.RecordingName}.fbx";
        string path = Path.Combine(directory, fileName);

        try
        {
            Directory.CreateDirectory(directory);

            GD.Print("==============================");
            GD.Print("Building humanoid FBX rig...");

            FbxExportData exportData = TrackerRigBuilder.Build(
                recording,
                convertCoordinates: false
            );

            GD.Print(
                $"FBX rig: {exportData.BoneNames.Length} bones, " +
                $"{exportData.TimestampsUs.Length} frames.");

            int validSamples = 0;
            foreach (byte value in exportData.Validity)
            {
                if (value != 0)
                    validSamples++;
            }

            GD.Print(
                $"FBX animation samples: {validSamples}/" +
                $"{exportData.Validity.Length}");


            for (int i = 0; i < exportData.RestTransforms.Length; i += 7)
            {
                exportData.RestTransforms[i] *= 100.0;
                exportData.RestTransforms[i + 1] *= 100.0;
                exportData.RestTransforms[i + 2] *= 100.0;
            }

            for (int i = 0; i < exportData.FrameTransforms.Length; i += 7)
            {
                exportData.FrameTransforms[i] *= 100.0;
                exportData.FrameTransforms[i + 1] *= 100.0;
                exportData.FrameTransforms[i + 2] *= 100.0;
            }

            int result = NativeFbxExporter.Export(
                path,
                exportData.BoneNames,
                exportData.ParentIndices,
                exportData.RestTransforms,
                recording.Metadata.SampleRateHz,
                exportData.TimestampsUs,
                exportData.FrameTransforms,
                exportData.Validity
            );

            if (result != 0 || !File.Exists(path))
            {
                if (File.Exists(path))
                    File.Delete(path);

                throw new IOException(
                    $"Native FBX export failed with result code {result}.");
            }

            GD.Print("FBX export completed successfully.");
            GD.Print($"File: {path}");
            GD.Print($"FBX size: {new FileInfo(path).Length} bytes");
            GD.Print($"Frames: {recording.Frames.Count}");
            GD.Print($"Duration: {durationSeconds:F2}s");
            GD.Print(
                $"Sample rate: {recording.Metadata.SampleRateHz:F2}Hz");
            GD.Print("==============================");

            return path;
        }
        catch (Exception exception)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (Exception cleanupException)
            {
                GD.PushWarning(
                    $"Could not remove incomplete FBX: " +
                    $"{cleanupException.Message}");
            }

            GD.PushError($"FBX export failed: {exception}");
            return null;
        }
    }
}
