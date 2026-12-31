# Building Optick

This document explains all you need to get started with local Optick builds.
Windows builds are already provided with each release for `OptickCore` for both `Debug` and `Release`
applications (with DX12 and Vulkan support), as well as the GUI client.

## Prerequisites

### Optick library

The library (`OptickCore`) is meant to be linked to applications being profiled.
To build it you will need:
* A C++14 or later compiler (MSVC, GCC and Clang are officially supported)
* CMake 3.10 or later
* Vulkan SDK for optional Vulkan profiling support, or `vcpkg` (2026.07.29 or later) to install it

### Optick GUI client

The GUI is a standalone Windows C# application that can connect to any program linked with
`OptickCore` and profile it, as well as opened previously saved captures.
To build it you will need:
* Visual Studio 2022 or later with the .NET desktop development workload

### Optick samples

The various samples have the same requirements to build as the `OptickCore` library
on any given platform.

## Building Optick

First, clone the repository on your local machine.

### Building the library and samples

By default, the library builds without the samples nor any GPU profiling support.
To setup the build run CMake:

```bash
cmake -S . -B build -DCMAKE_BUILD_TYPE=Release
```

If using MSVC you can then open the generated solution inside the newly created `build` folder and build as
usual.

On Linux and Mac (and on Windows if you prefer the command line), you can then build with:

```bash
cmake --build build --config Release
```

Note that those commands build the `Release` version by default. This is the recommended choice on Linux and Mac
unless you need to debug `OptickCore` itself. On Windows you will need the `Release` variant to link with
applications that target the release runtime (`msvcrt`), and the `Debug` one for applications that use the
debug runtime (`msvcrtd`).

To also build the samples, run the CMake configure steps with an extra `-DOPTICK_BUILD_SAMPLES=ON` flag:

```bash
cmake -S . -B build -DCMAKE_BUILD_TYPE=Release -DOPTICK_BUILD_SAMPLES=ON
cmake --build build --config Release
```

(This step will also build the DX12 and Vulkan samples if their GPU profiling backend is enabled, see below).

Then run them directly on Windows (remember than applications must be run as administrator to get sampling data):
```powershell
.\build\Release\ConsoleApp.exe
```
And on Linux/Mac:
```bash
./build/ConsoleApp
```

### Enabling GPU events support

To add support for GPU events for DX12 and Vulkan, add `-DOPTICK_USE_D3D12=ON` and `-DOPTICK_USE_VULKAN=ON`
to the CMake configure command line, respectively:

```bash
cmake -S . -B build -DCMAKE_BUILD_TYPE=Release -DOPTICK_USE_D3D12=ON -DOPTICK_USE_VULKAN=ON -DOPTICK_BUILD_SAMPLES=ON
cmake --build build --config Release
```

In this case we also passed `-DOPTICK_BUILD_SAMPLES=ON` so the DX12 and Vulkan sample apps will also be built.

A few things to keep in mind:
* Enabling DX12 on Linux or Mac will generate build errors, as DirectX12 isn't supported on those platforms
* If the Vulkan SDK cannot be found the CMake generation step will fail.

A simple way to install Vulkan (and any other dependency the samples might require) is to use
[`vcpkg`](https://learn.microsoft.com/en-us/vcpkg/get_started/overview). Simply pass your
vcpkg install to CMake and it will automatically install and use any package necessary for
your desired options:

```bash
cmake -S . -B build -DCMAKE_BUILD_TYPE=Release -DOPTICK_USE_D3D12=ON -DOPTICK_USE_VULKAN=ON -DOPTICK_BUILD_SAMPLES=ON -DCMAKE_TOOLCHAIN_FILE="<path-to-vcpkg>/scripts/buildsystems/vcpkg.cmake"
cmake --build build --config Release
```

The published releases for Windows are built with both DX12 and Vulkan support, meaning they will
fail to start on a device without Vulkan runtime installed. This is a rare case on desktops, but
if needed this is needed you can either make your own build without Vulkan support, or open an issue
to request selective GPU backend loading support (using volk or equivalent).

### Building the GUI

Building the GUI is as simple as opening the Visual Studio solution under `gui\OptickApp_vs2022.sln`
and clicking "Build". The project requires .NET 4.8 which should be installed by default with the
C# development workload by default on Visual Studio 2022 and later. Using the `Release` target is
recommended unless you are trying to debug the GUI.
