
using Godot;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using KinetiX.Core.Recording;
using KinetiX.Core.Tracking;

namespace KinetiX.Core.Export;

public sealed class FbxExportData
{
    public string[] BoneNames { get; init; } = Array.Empty<string>();
    public int[] ParentIndices { get; init; } = Array.Empty<int>();
    public double[] RestTransforms { get; init; } = Array.Empty<double>();
    public long[] TimestampsUs { get; init; } = Array.Empty<long>();
    public double[] FrameTransforms { get; init; } = Array.Empty<double>();
    public byte[] Validity { get; init; } = Array.Empty<byte>();
}

public static class TrackerRigBuilder
{
    private const float BoneLength = 0.1f;
    private const float MinimumBoneLength = 0.001f;
    private const double QuaternionEpsilon = 1e-20;

    private static readonly Dictionary<string, string> TrackerParents = new()
    {
        ["body/spine"] = "body/hips",
        ["body/chest"] = "body/spine",
        ["body/upper_chest"] = "body/chest",
        ["body/neck"] = "body/upper_chest",
        ["hmd"] = "body/neck",

        ["body/left_shoulder"] = "body/upper_chest",
        ["body/left_upper_arm"] = "body/left_shoulder",
        ["body/left_forearm"] = "body/left_upper_arm",
        ["body/left_hand"] = "body/left_forearm",

        ["body/right_shoulder"] = "body/upper_chest",
        ["body/right_upper_arm"] = "body/right_shoulder",
        ["body/right_forearm"] = "body/right_upper_arm",
        ["body/right_hand"] = "body/right_forearm",

        ["body/left_upper_leg"] = "body/hips",
        ["body/left_lower_leg"] = "body/left_upper_leg",
        ["body/left_foot"] = "body/left_lower_leg",
        ["body/left_toes"] = "body/left_foot",

        ["body/right_upper_leg"] = "body/hips",
        ["body/right_lower_leg"] = "body/right_upper_leg",
        ["body/right_foot"] = "body/right_lower_leg",
        ["body/right_toes"] = "body/right_foot"
    };

    private readonly struct PoseTransform
    {
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;

        public PoseTransform(Vector3 position, Quaternion rotation)
        {
            Position = position;
            Rotation = Normalize(rotation);
        }

        public static PoseTransform Identity =>
            new(Vector3.Zero, Quaternion.Identity);

        public PoseTransform Inverse()
        {
            Quaternion inverseRotation = Rotation.Inverse();

            return new PoseTransform(
                inverseRotation * -Position,
                inverseRotation
            );
        }

        public static PoseTransform operator *(
            PoseTransform parent,
            PoseTransform local)
        {
            return new PoseTransform(
                parent.Position + parent.Rotation * local.Position,
                parent.Rotation * local.Rotation
            );
        }
    }

    private sealed class Bone
    {
        public string TrackerId = "";
        public string Name = "";
        public int ParentIndex = -1;

        public PoseTransform InitialTrackerPose;
        public PoseTransform RestArmaturePose;
        public PoseTransform RestLocalPose;
    }

    public static FbxExportData Build(
        MocapRecording recording,
        bool convertCoordinates = true)
    {
        ArgumentNullException.ThrowIfNull(recording);

        if (recording.Frames.Count == 0)
            throw new InvalidOperationException(
                "Recording contains no frames.");

        Dictionary<string, PoseTransform> initialPoses = new();


        foreach (RecordingFrame frame in recording.Frames)
        {
            foreach (KeyValuePair<string, TrackerPose> entry
                in frame.Trackers)
            {
                if (initialPoses.ContainsKey(entry.Key))
                    continue;

                if (!entry.Value.IsValid)
                    continue;

                initialPoses.Add(
                    entry.Key,
                    ConvertPose(entry.Value, convertCoordinates)
                );
            }
        }

        if (initialPoses.Count == 0)
            throw new InvalidOperationException(
                "No valid tracker poses available for FBX export.");

        List<string> trackerIds = new(initialPoses.Keys);
        List<Bone> bones = new();
        Dictionary<string, int> boneIndices = new();


        Dictionary<string, List<string>> children = new();

        foreach (string id in trackerIds)
            children[id] = new List<string>();

        foreach (KeyValuePair<string, string> relation
            in TrackerParents)
        {
            if (initialPoses.ContainsKey(relation.Key) &&
                initialPoses.ContainsKey(relation.Value))
            {
                children[relation.Value].Add(relation.Key);
            }
        }


        HashSet<string> usedNames = new();

        foreach (string trackerId in trackerIds)
        {
            PoseTransform initial = initialPoses[trackerId];

            Vector3 head = initial.Position;
            Vector3 tail;

            List<string> childIds = children[trackerId];

            if (childIds.Count > 0)
            {
                Vector3 average = Vector3.Zero;

                foreach (string childId in childIds)
                    average += initialPoses[childId].Position;

                tail = average / childIds.Count;
            }
            else
            {
                string? parentId =
                    TrackerParents.TryGetValue(
                        trackerId,
                        out string? value)
                        ? value
                        : null;

                Vector3 direction;

                if (parentId != null &&
                    initialPoses.TryGetValue(
                        parentId,
                        out PoseTransform parentPose))
                {
                    direction = head - parentPose.Position;
                }
                else
                {
                    direction =
                        initial.Rotation * new Vector3(0, BoneLength, 0);
                }

                if (direction.Length() > MinimumBoneLength)
                {
                    direction = direction.Normalized();
                    tail = head + direction * BoneLength;
                }
                else
                {
                    direction =
                        initial.Rotation * new Vector3(0, BoneLength, 0);

                    tail = head + direction;
                }
            }

            if ((tail - head).Length() < MinimumBoneLength)
            {
                Vector3 direction =
                    initial.Rotation * new Vector3(0, BoneLength, 0);

                tail = head + direction;
            }

            Quaternion boneRotation =
                CalculateBoneRotation(tail - head);

            PoseTransform restArmature = new(head, boneRotation);

            string boneName = MakeUniqueName(
                trackerId,
                usedNames
            );

            Bone bone = new()
            {
                TrackerId = trackerId,
                Name = boneName,
                InitialTrackerPose = initial,
                RestArmaturePose = restArmature
            };

            boneIndices.Add(trackerId, bones.Count);
            bones.Add(bone);
        }



        foreach (Bone bone in bones)
        {
            if (!TrackerParents.TryGetValue(
                bone.TrackerId,
                out string? parentId))
            {
                continue;
            }

            HashSet<string> visitedParents = new();

            while (!string.IsNullOrEmpty(parentId) &&
                   visitedParents.Add(parentId))
            {
                if (boneIndices.TryGetValue(
                    parentId,
                    out int parentIndex))
                {
                    bone.ParentIndex = parentIndex;
                    break;
                }

                if (!TrackerParents.TryGetValue(
                    parentId,
                    out parentId))
                {
                    break;
                }
            }
        }


        foreach (Bone bone in bones)
        {
            if (bone.ParentIndex >= 0)
            {
                PoseTransform parentRest =
                    bones[bone.ParentIndex].RestArmaturePose;

                bone.RestLocalPose =
                    parentRest.Inverse() * bone.RestArmaturePose;
            }
            else
            {
                bone.RestLocalPose = bone.RestArmaturePose;
            }
        }


        List<int> orderedIndices = BuildHierarchyOrder(bones);

        int boneCount = bones.Count;
        int frameCount = recording.Frames.Count;

        string[] names = new string[boneCount];
        int[] parents = new int[boneCount];
        double[] restTransforms = new double[boneCount * 7];

        for (int i = 0; i < boneCount; i++)
        {
            Bone bone = bones[i];

            names[i] = bone.Name;
            parents[i] = bone.ParentIndex;

            WriteTransform(
                restTransforms,
                i * 7,
                bone.RestLocalPose
            );
        }

        long[] timestamps = new long[frameCount];
        double[] frameTransforms =
            new double[frameCount * boneCount * 7];

        byte[] validity = new byte[frameCount * boneCount];

        long firstTimestamp =
            recording.Frames[0].TimestampUs;

        Dictionary<int, PoseTransform> previousTargets = new();


        foreach (int index in orderedIndices)
        {
            previousTargets[index] =
                bones[index].RestArmaturePose;
        }

        Dictionary<int, Quaternion> previousLocalRotations = new();

        for (int frameIndex = 0;
            frameIndex < frameCount;
            frameIndex++)
        {
            RecordingFrame frame = recording.Frames[frameIndex];

            timestamps[frameIndex] = frame.TimestampUs;

            if (frameIndex > 0 &&
                timestamps[frameIndex] <= timestamps[frameIndex - 1])
            {
                throw new InvalidOperationException(
                    "Recording timestamps must be strictly increasing.");
            }

            Dictionary<int, PoseTransform> targets = new();


            foreach (int boneIndex in orderedIndices)
            {
                Bone bone = bones[boneIndex];

                if (!frame.Trackers.TryGetValue(
                    bone.TrackerId,
                    out TrackerPose? pose) ||
                    !pose.IsValid)
                {
                    continue;
                }

                PoseTransform current = ConvertPose(
                    pose,
                    convertCoordinates
                );

                Quaternion rotationDelta =
                    current.Rotation *
                    bone.InitialTrackerPose.Rotation.Inverse();

                Quaternion targetRotation =
                    rotationDelta *
                    bone.RestArmaturePose.Rotation;

                Vector3 targetPosition =
                    bone.RestArmaturePose.Position +
                    current.Position -
                    bone.InitialTrackerPose.Position;

                targets[boneIndex] = new PoseTransform(
                    targetPosition,
                    targetRotation
                );
            }


            foreach (int boneIndex in orderedIndices)
            {
                if (!targets.TryGetValue(
                    boneIndex,
                    out PoseTransform target))
                {
                    continue;
                }

                Bone bone = bones[boneIndex];

                PoseTransform local;

                if (bone.ParentIndex >= 0)
                {
                    int parentIndex = bone.ParentIndex;

                    PoseTransform parentPose =
                        targets.TryGetValue(
                            parentIndex,
                            out PoseTransform currentParent)
                            ? currentParent
                            : previousTargets[parentIndex];

                    local = parentPose.Inverse() * target;
                }
                else
                {
                    local = target;
                }


                if (previousLocalRotations.TryGetValue(
                    boneIndex,
                    out Quaternion previousRotation))
                {
                    double dot =
                        local.Rotation.X * previousRotation.X +
                        local.Rotation.Y * previousRotation.Y +
                        local.Rotation.Z * previousRotation.Z +
                        local.Rotation.W * previousRotation.W;

                    if (dot < 0.0)
                    {
                        local = new PoseTransform(
                            local.Position,
                            new Quaternion(
                                -local.Rotation.X,
                                -local.Rotation.Y,
                                -local.Rotation.Z,
                                -local.Rotation.W
                            )
                        );
                    }
                }

                previousLocalRotations[boneIndex] =
                    local.Rotation;

                int sampleIndex =
                    frameIndex * boneCount + boneIndex;

                validity[sampleIndex] = 1;

                WriteTransform(
                    frameTransforms,
                    sampleIndex * 7,
                    local
                );
            }


            foreach (KeyValuePair<int, PoseTransform> target
                in targets)
            {
                previousTargets[target.Key] = target.Value;
            }
        }

        return new FbxExportData
        {
            BoneNames = names,
            ParentIndices = parents,
            RestTransforms = restTransforms,
            TimestampsUs = timestamps,
            FrameTransforms = frameTransforms,
            Validity = validity
        };
    }

    private static PoseTransform ConvertPose(
        TrackerPose pose,
        bool convertCoordinates)
    {
        Vector3 position = new(
            pose.Position.X,
            pose.Position.Y,
            pose.Position.Z
        );

        Quaternion rotation = Normalize(
            new Quaternion(
                pose.Rotation.X,
                pose.Rotation.Y,
                pose.Rotation.Z,
                pose.Rotation.W
            )
        );

        if (convertCoordinates)
        {

            Basis conversion = new(
                Vector3.Right,
                Vector3.Back,
                Vector3.Down
            );

            position = conversion * position;

            Basis convertedRotation =
                conversion *
                new Basis(rotation) *
                conversion.Inverse();

            rotation =
                convertedRotation.GetRotationQuaternion();
        }

        return new PoseTransform(position, rotation);
    }

    private static Quaternion CalculateBoneRotation(
        Vector3 direction)
    {
        Vector3 y = direction.Normalized();



        Vector3 z = Vector3.Up - y * y.Dot(Vector3.Up);

        if (z.Length() < 0.0001)
            z = Vector3.Right - y * y.Dot(Vector3.Right);

        z = z.Normalized();

        Vector3 x = y.Cross(z).Normalized();
        z = x.Cross(y).Normalized();

        Basis basis = new(x, y, z);

        return Normalize(basis.GetRotationQuaternion());
    }

    private static List<int> BuildHierarchyOrder(
        List<Bone> bones)
    {
        List<int> ordered = new();
        HashSet<int> visited = new();

        for (int i = 0; i < bones.Count; i++)
        {
            int current = i;
            List<int> chain = new();
            HashSet<int> chainVisited = new();

            while (current >= 0 &&
                   !visited.Contains(current) &&
                   chainVisited.Add(current))
            {
                chain.Add(current);
                current = bones[current].ParentIndex;
            }

            for (int j = chain.Count - 1; j >= 0; j--)
            {
                int index = chain[j];

                if (visited.Add(index))
                    ordered.Add(index);
            }
        }

        return ordered;
    }

    private static string MakeUniqueName(
        string trackerId,
        HashSet<string> usedNames)
    {
        string name = Regex.Replace(
            trackerId,
            @"[^A-Za-z0-9_.-]+",
            "_"
        ).Trim('_', '.');

        if (string.IsNullOrEmpty(name))
            name = "Tracker";

        string baseName = name;
        int suffix = 1;

        while (!usedNames.Add(name))
        {
            name = $"{baseName}_{suffix}";
            suffix++;
        }

        return name;
    }

    private static Quaternion Normalize(Quaternion q)
    {
        double lengthSquared =
            q.X * q.X +
            q.Y * q.Y +
            q.Z * q.Z +
            q.W * q.W;

        if (lengthSquared <= QuaternionEpsilon)
            return Quaternion.Identity;

        float inverseLength =
            (float)(1.0 / Math.Sqrt(lengthSquared));

        return new Quaternion(
            q.X * inverseLength,
            q.Y * inverseLength,
            q.Z * inverseLength,
            q.W * inverseLength
        );
    }

    private static void WriteTransform(
        double[] destination,
        int offset,
        PoseTransform transform)
    {
        destination[offset] = transform.Position.X;
        destination[offset + 1] = transform.Position.Y;
        destination[offset + 2] = transform.Position.Z;

        destination[offset + 3] = transform.Rotation.X;
        destination[offset + 4] = transform.Rotation.Y;
        destination[offset + 5] = transform.Rotation.Z;
        destination[offset + 6] = transform.Rotation.W;
    }
}
