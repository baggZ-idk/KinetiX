using Godot;
using KinetiX.Core.Tracking;

namespace KinetiX.Core.Tracking.Meta;




public sealed class MetaBodyTrackingProvider : ITrackerProvider
{
    private const string BodyTrackerPath = "/user/body_tracker";

    private const int JointFlagOrientationValid = 1;
    private const int JointFlagPositionValid = 4;
    private const int BodyFlagLowerBodySupported = 2;

    private readonly XROrigin3D _origin;
    private readonly TrackerDevice[] _devices;

    private readonly record struct JointBinding(
        string Id,
        string Name,
        TrackerType Type,
        int JointIndex);


    private static readonly JointBinding[] JointBindings =
    {
        new("body/hips", "Body Hips", TrackerType.Hips, 1),
        new("body/spine", "Body Spine", TrackerType.Spine, 2),
        new("body/chest", "Body Chest", TrackerType.Chest, 3),
        new("body/upper_chest", "Body Upper Chest", TrackerType.UpperChest, 4),
        new("body/neck", "Body Neck", TrackerType.Neck, 5),

        new("body/left_shoulder", "Left Shoulder", TrackerType.LeftShoulder, 8),
        new("body/left_upper_arm", "Left Upper Arm", TrackerType.LeftUpperArm, 9),
        new("body/left_forearm", "Left Forearm", TrackerType.LeftElbow, 10),

        new("body/right_shoulder", "Right Shoulder", TrackerType.RightShoulder, 11),
        new("body/right_upper_arm", "Right Upper Arm", TrackerType.RightUpperArm, 12),
        new("body/right_forearm", "Right Forearm", TrackerType.RightElbow, 13),


        new("body/left_upper_leg", "Left Upper Leg", TrackerType.LeftUpperLeg, 14),
        new("body/left_lower_leg", "Left Lower Leg", TrackerType.LeftLowerLeg, 15),
        new("body/left_foot", "Left Foot", TrackerType.LeftFoot, 16),
        new("body/left_toes", "Left Toes", TrackerType.LeftToes, 17),

        new("body/right_upper_leg", "Right Upper Leg", TrackerType.RightUpperLeg, 18),
        new("body/right_lower_leg", "Right Lower Leg", TrackerType.RightLowerLeg, 19),
        new("body/right_foot", "Right Foot", TrackerType.RightFoot, 20),
        new("body/right_toes", "Right Toes", TrackerType.RightToes, 21),

        new("body/left_hand", "Body Left Hand", TrackerType.LeftHand, 22),
        new("body/right_hand", "Body Right Hand", TrackerType.RightHand, 49)
    };

    public string ProviderId => "meta_body_tracking";

    public bool IsAvailable => GetBodyTracker() != null;

    public bool HasTrackingData =>
        GetBodyTracker()?.HasTrackingData == true;





    public bool HasLowerBodySupport
    {
        get
        {
            XRBodyTracker? tracker = GetBodyTracker();

            if (tracker == null)
                return false;

            int bodyFlags = tracker.Get("body_flags").AsInt32();

            return (bodyFlags & BodyFlagLowerBodySupported) != 0;
        }
    }

    public MetaBodyTrackingProvider(XROrigin3D origin)
    {
        _origin = origin ??
            throw new ArgumentNullException(nameof(origin));

        _devices = JointBindings
            .Select(binding => new TrackerDevice(
                binding.Id,
                binding.Name,
                binding.Type))
            .ToArray();
    }

    public IReadOnlyCollection<TrackerDevice> GetTrackers()
    {
        bool connected = IsAvailable;
        bool lowerBodySupported = HasLowerBodySupport;

        foreach (TrackerDevice device in _devices)
        {
            JointBinding binding = JointBindings.First(
                item => item.Id == device.Id);

            bool isLowerBodyJoint =
                binding.JointIndex >= 14 &&
                binding.JointIndex <= 21;

            device.IsConnected =
                connected && (!isLowerBodyJoint || lowerBodySupported);
        }

        return _devices;
    }

    public bool TryGetPose(
        string trackerId,
        out TrackerPose pose)
    {
        pose = new TrackerPose();

        int index = Array.FindIndex(
            JointBindings,
            binding => binding.Id == trackerId);

        if (index < 0)
            return false;

        JointBinding binding = JointBindings[index];

        XRBodyTracker? bodyTracker = GetBodyTracker();


        if (bodyTracker == null || !bodyTracker.HasTrackingData)
            return true;


        if (binding.JointIndex >= 14 &&
            binding.JointIndex <= 21 &&
            !HasLowerBodySupport)
        {
            return true;
        }

        var joint = (XRBodyTracker.Joint)binding.JointIndex;

        int flags = (int)bodyTracker.GetJointFlags(joint);

        bool positionValid =
            (flags & JointFlagPositionValid) != 0;

        bool orientationValid =
            (flags & JointFlagOrientationValid) != 0;

        if (!positionValid || !orientationValid)
            return true;

        Transform3D jointTransform =
            bodyTracker.GetJointTransform(joint);


        Transform3D worldTransform =
            _origin.GlobalTransform * jointTransform;

        Quaternion rotation =
            worldTransform.Basis.GetRotationQuaternion();

        pose = new TrackerPose(
            new Vector3Data(
                worldTransform.Origin.X,
                worldTransform.Origin.Y,
                worldTransform.Origin.Z),
            new QuaternionData(
                rotation.X,
                rotation.Y,
                rotation.Z,
                rotation.W),
            true);

        return true;
    }

    private static XRBodyTracker? GetBodyTracker()
    {
        return XRServer.GetTracker(
            new StringName(BodyTrackerPath)) as XRBodyTracker;
    }
}
