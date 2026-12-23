# KinetiX

Open-source VR motion capture software built with Godot and OpenXR.

KinetiX is designed to capture tracked VR body movement and export recordings
as FBX animations for use in external 3D applications.

## Features

- OpenXR-based tracking.
- Support for compatible OpenXR runtimes.
- VR headset, controller, and positional tracker support.
- Optional Meta body tracking integration on supported hardware.
- Recording and playback pipeline.
- Native FBX export.
- Standalone Android support for Meta Quest.
- Linux and Windows desktop targets.

## Platforms

| Platform | Architecture |
|---|---|
| Meta Quest / Android | ARM64 |
| Linux | x86_64 |
| Windows | x86_64 |

Hardware and tracking capabilities depend on the active OpenXR runtime.

## Requirements

- Godot 4.8 .NET
- .NET 10 SDK
- CMake
- A C compiler
- Android SDK and NDK for Android builds
- An OpenXR-compatible runtime for VR operation

## Building

Clone the repository:

```bash
git clone https://github.com/baggZ-idk/KinetiX.git
cd KinetiX
```

Build the managed project:

```bash
dotnet build KinetiX.slnx
```

The native FBX exporter is located in `Native/KinetiXFbx`.

Platform-specific native libraries are stored in `Native/Bin/`.

The Android native library must be built for ARM64 and staged in the
Android project's `jniLibs/arm64-v8a` directory before exporting.

Open `project.godot` with Godot 4.8 .NET to run or export the application.

## FBX Export

KinetiX uses a native FBX exporter based on the vendored
[ufbx-write](https://github.com/ufbx/ufbx-write) project.

The exporter produces binary FBX files containing the recorded skeleton
and animation data.

## Third-party components

Third-party source code and its original license notices are retained
in their respective directories.

In particular, `Native/ufbx-write` retains its own licensing terms.
The KinetiX MIT license does not replace third-party licenses.

## License

KinetiX is licensed under the MIT License. See [LICENSE](LICENSE).
