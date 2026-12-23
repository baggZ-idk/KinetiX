
using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Godot;

namespace KinetiX.Core.Export;

public static class NativeFbxExporter
{
    static NativeFbxExporter()
    {
        NativeLibrary.SetDllImportResolver(
            typeof(NativeFbxExporter).Assembly,
            ResolveNativeLibrary
        );
    }

    private static IntPtr ResolveNativeLibrary(
        string libraryName,
        Assembly assembly,
        DllImportSearchPath? searchPath)
    {
        if (libraryName != "kinetix_fbx")
            return IntPtr.Zero;


        if (OS.GetName() == "Android")
            return IntPtr.Zero;

        string resourcePath = OS.GetName() switch
        {
            "Linux" => "res://Native/Bin/Linux-x86_64/libkinetix_fbx.so",
            "Windows" => "res://Native/Bin/Windows-x86_64/kinetix_fbx.dll",
            _ => throw new PlatformNotSupportedException(
                $"FBX export is not supported on {OS.GetName()}.")
        };

        if (!Godot.FileAccess.FileExists(resourcePath))
            throw new FileNotFoundException(
                $"Native FBX library was not packaged: {resourcePath}");

        string extension = OS.GetName() == "Windows" ? ".dll" : ".so";
        string directory = ProjectSettings.GlobalizePath("user://native");
        DirAccess.MakeDirRecursiveAbsolute(directory);

        string destination = Path.Combine(
            directory,
            "kinetix_fbx" + extension
        );


        byte[] libraryBytes = Godot.FileAccess.GetFileAsBytes(resourcePath);

        using (Godot.FileAccess output = Godot.FileAccess.Open(
            destination,
            Godot.FileAccess.ModeFlags.Write))
        {
            if (output == null)
                throw new IOException(
                    $"Could not extract native FBX library: {destination}");

            output.StoreBuffer(libraryBytes);
            output.Flush();
        }

        return NativeLibrary.Load(destination);
    }
    [DllImport(
        "kinetix_fbx",
        EntryPoint = "kinetix_export",
        CallingConvention = CallingConvention.Cdecl
    )]
    private static extern int ExportNative(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string outputPath,
        int boneCount,
        IntPtr names,
        IntPtr parents,
        IntPtr restTransforms,
        int frameCount,
        double sampleRate,
        IntPtr timestampsUs,
        IntPtr frameTransforms,
        IntPtr validity
    );

    public static int Export(
        string outputPath,
        string[] boneNames,
        int[] parentIndices,
        double[] restTransforms,
        double sampleRate,
        long[] timestampsUs,
        double[] frameTransforms,
        byte[] validity
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        ArgumentNullException.ThrowIfNull(boneNames);
        ArgumentNullException.ThrowIfNull(parentIndices);
        ArgumentNullException.ThrowIfNull(restTransforms);
        ArgumentNullException.ThrowIfNull(timestampsUs);
        ArgumentNullException.ThrowIfNull(frameTransforms);
        ArgumentNullException.ThrowIfNull(validity);

        int boneCount = boneNames.Length;
        int frameCount = timestampsUs.Length;

        if (!double.IsFinite(sampleRate) || sampleRate <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(sampleRate));

        if (boneCount == 0)
            throw new ArgumentException("At least one bone is required.");

        if (parentIndices.Length != boneCount)
            throw new ArgumentException("Parent count must match bone count.");

        if (restTransforms.Length != boneCount * 7)
            throw new ArgumentException("Rest transforms must contain 7 values per bone.");

        if (frameTransforms.Length != frameCount * boneCount * 7)
            throw new ArgumentException("Frame transforms must contain 7 values per frame and bone.");

        if (validity.Length != frameCount * boneCount)
            throw new ArgumentException("Validity must contain one value per frame and bone.");

        IntPtr nameArray = IntPtr.Zero;
        IntPtr[] allocatedNames = new IntPtr[boneCount];

        GCHandle parentsHandle = default;
        GCHandle restHandle = default;
        GCHandle timestampsHandle = default;
        GCHandle framesHandle = default;
        GCHandle validityHandle = default;

        try
        {
            nameArray = Marshal.AllocHGlobal(IntPtr.Size * boneCount);

            for (int i = 0; i < boneCount; i++)
            {
                if (string.IsNullOrWhiteSpace(boneNames[i]))
                    throw new ArgumentException($"Bone name {i} is empty.");

                allocatedNames[i] = Marshal.StringToCoTaskMemUTF8(boneNames[i]);

                Marshal.WriteIntPtr(
                    nameArray,
                    i * IntPtr.Size,
                    allocatedNames[i]
                );
            }

            parentsHandle = GCHandle.Alloc(parentIndices, GCHandleType.Pinned);
            restHandle = GCHandle.Alloc(restTransforms, GCHandleType.Pinned);
            timestampsHandle = GCHandle.Alloc(timestampsUs, GCHandleType.Pinned);
            framesHandle = GCHandle.Alloc(frameTransforms, GCHandleType.Pinned);
            validityHandle = GCHandle.Alloc(validity, GCHandleType.Pinned);

            return ExportNative(
                outputPath,
                boneCount,
                nameArray,
                parentsHandle.AddrOfPinnedObject(),
                restHandle.AddrOfPinnedObject(),
                frameCount,
                sampleRate,
                timestampsHandle.AddrOfPinnedObject(),
                framesHandle.AddrOfPinnedObject(),
                validityHandle.AddrOfPinnedObject()
            );
        }
        finally
        {
            if (validityHandle.IsAllocated) validityHandle.Free();
            if (framesHandle.IsAllocated) framesHandle.Free();
            if (timestampsHandle.IsAllocated) timestampsHandle.Free();
            if (restHandle.IsAllocated) restHandle.Free();
            if (parentsHandle.IsAllocated) parentsHandle.Free();

            foreach (IntPtr pointer in allocatedNames)
            {
                if (pointer != IntPtr.Zero)
                    Marshal.FreeCoTaskMem(pointer);
            }

            if (nameArray != IntPtr.Zero)
                Marshal.FreeHGlobal(nameArray);
        }
    }
}
