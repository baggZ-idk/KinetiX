using Godot;
using System;
using System.Collections.Generic;
using KinetiX.Core.Tracking;

namespace KinetiX.Core.Tracking;

public sealed class TrackerManager
{
    private const int AllXrTrackerTypes = 255;

    private static readonly string[] PoseNames =
    {
        "default",
        "root",
        "grip",
        "aim",
        "skeleton"
    };

    private readonly Dictionary<string, TrackerDevice> _trackers = new();
    private readonly Dictionary<string, ITrackerProvider> _providers = new();
    private readonly HashSet<string> _xrTrackerIds = new();

    public IReadOnlyCollection<TrackerDevice> Trackers =>
        _trackers.Values;

    public void RegisterProvider(ITrackerProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);

        _providers[provider.ProviderId] = provider;

        RefreshProviders();
    }

    public void UnregisterProvider(string providerId)
    {
        if (!_providers.Remove(providerId, out ITrackerProvider? provider))
            return;

        foreach (TrackerDevice tracker in provider.GetTrackers())
            _trackers.Remove(tracker.Id);
    }

    public void RegisterTracker(TrackerDevice tracker)
    {
        ArgumentNullException.ThrowIfNull(tracker);

        if (string.IsNullOrWhiteSpace(tracker.Id))
            throw new ArgumentException("Tracker ID cannot be empty.");

        _trackers[tracker.Id] = tracker;
    }

    public bool RemoveTracker(string trackerId)
    {
        return _trackers.Remove(trackerId);
    }

    public bool TryGetTracker(
        string trackerId,
        out TrackerDevice? tracker)
    {
        return _trackers.TryGetValue(trackerId, out tracker);
    }

    public void RefreshProviders()
    {
        foreach (ITrackerProvider provider in _providers.Values)
        {
            foreach (TrackerDevice tracker in provider.GetTrackers())
                RegisterTracker(tracker);
        }
    }

    public void DiscoverXrTrackers()
    {
        var discoveredIds = new HashSet<string>();

        Godot.Collections.Dictionary xrTrackers =
            XRServer.GetTrackers(AllXrTrackerTypes);

        foreach (Variant key in xrTrackers.Keys)
        {
            StringName trackerName = key.AsStringName();

            XRTracker? xrTracker =
                XRServer.GetTracker(trackerName);

            if (xrTracker == null)
                continue;

            string name = trackerName.ToString();

            string baseId = $"xr/{name}";

            discoveredIds.Add(baseId);

            RegisterTracker(new TrackerDevice(
                baseId,
                string.IsNullOrWhiteSpace(xrTracker.Description)
                    ? name
                    : xrTracker.Description,
                TrackerType.Unknown));

            if (xrTracker is not XRPositionalTracker positional)
                continue;

            foreach (string poseName in PoseNames)
            {
                StringName poseId = new(poseName);

                if (!positional.HasPose(poseId))
                    continue;

                string id = $"{baseId}/{poseName}";

                discoveredIds.Add(id);

                RegisterTracker(new TrackerDevice(
                    id,
                    $"{name} ({poseName})",
                    TrackerType.Unknown));
            }
        }

        foreach (string oldId in _xrTrackerIds)
        {
            if (!discoveredIds.Contains(oldId))
                _trackers.Remove(oldId);
        }

        _xrTrackerIds.Clear();

        foreach (string id in discoveredIds)
            _xrTrackerIds.Add(id);
    }

    public Dictionary<string, TrackerPose> CollectPoses(
        XROrigin3D? origin)
    {
        RefreshProviders();
        DiscoverXrTrackers();

        var poses = new Dictionary<string, TrackerPose>();


        foreach (ITrackerProvider provider in _providers.Values)
        {
            foreach (TrackerDevice tracker in provider.GetTrackers())
            {
                if (provider.TryGetPose(tracker.Id, out TrackerPose pose))
                    poses[tracker.Id] = pose;
            }
        }

        if (origin == null)
            return poses;


        Godot.Collections.Dictionary xrTrackers =
            XRServer.GetTrackers(AllXrTrackerTypes);

        foreach (Variant key in xrTrackers.Keys)
        {
            StringName trackerName = key.AsStringName();

            if (XRServer.GetTracker(trackerName)
                is not XRPositionalTracker positional)
            {
                continue;
            }

            string baseId = $"xr/{trackerName}";

            foreach (string poseName in PoseNames)
            {
                StringName poseId = new(poseName);

                if (!positional.HasPose(poseId))
                    continue;

                XRPose xrPose = positional.GetPose(poseId);

                bool valid = xrPose.HasTrackingData;

                Transform3D worldTransform =
                    origin.GlobalTransform *
                    xrPose.GetAdjustedTransform();

                Quaternion rotation =
                    worldTransform.Basis.GetRotationQuaternion();

                poses[$"{baseId}/{poseName}"] = new TrackerPose(
                    new Vector3Data(
                        worldTransform.Origin.X,
                        worldTransform.Origin.Y,
                        worldTransform.Origin.Z),
                    new QuaternionData(
                        rotation.X,
                        rotation.Y,
                        rotation.Z,
                        rotation.W),
                    valid);
            }
        }

        return poses;
    }

    public void Clear()
    {
        _trackers.Clear();
        _providers.Clear();
        _xrTrackerIds.Clear();
    }
}
