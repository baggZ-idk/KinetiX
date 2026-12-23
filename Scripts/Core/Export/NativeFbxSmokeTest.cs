using Godot;
using System;
using System.IO;

namespace KinetiX.Core.Export;

public partial class NativeFbxSmokeTest : Node
{
    public override void _Ready()
    {
        if (OS.GetName() != "Android")
            return;

        string path = Path.Combine(
            OS.GetUserDataDir(),
            "kinetix_native_test.fbx"
        );

        string[] names =
        {
            "body_hips",
            "body_spine"
        };

        int[] parents =
        {
            -1,
            0
        };


        double[] restTransforms =
        {
            0, 0, 0, 0, 0, 0, 1,
            0, 1, 0, 0, 0, 0, 1
        };

        long[] timestampsUs =
        {
            0
        };


        double[] frameTransforms =
        {
            0, 0, 0, 0, 0, 0, 1,
            0, 1, 0, 0, 0, 0, 1
        };

        byte[] validity =
        {
            1, 1
        };

        GD.Print("[FBX Test] Starting native ABI test...");
        GD.Print($"[FBX Test] Output: {path}");

        try
        {
            int result = NativeFbxExporter.Export(
                path,
                names,
                parents,
                restTransforms,
                30.0,
                timestampsUs,
                frameTransforms,
                validity
            );

            GD.Print($"[FBX Test] Native return code: {result}");
            GD.Print($"[FBX Test] File exists: {File.Exists(path)}");

            if (result == 0 && File.Exists(path))
                GD.Print("[FBX Test] SUCCESS");
            else
                GD.PushError("[FBX Test] Export failed.");
        }
        catch (Exception exception)
        {
            GD.PushError($"[FBX Test] Native call exception: {exception}");
        }
    }
}

