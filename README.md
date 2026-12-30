# Optick Relaunched: C++ Profiler for Games (and more)
![GitHub](https://img.shields.io/github/license/mropert/optick.svg) ![GitHub release](https://img.shields.io/github/release/mropert/optick.svg) <br/>
![](docs/images/Optick.png)
Optick Relaunched is a super-lightweight C++ profiler for Games and other realtime applications.<br/>
It provides access for all the necessary tools required for efficient performance analysis and optimization:<br/>
instrumentation, switch-contexts, sampling, GPU counters.<br/>
> While the original Optick was discontinued by its maintainer in 2022, this fork keeps it updated with bugfixes,
improvements and new features!

## Build Status
[![Build](https://github.com/mropert/optick/actions/workflows/build.yml/badge.svg?branch=master)](https://github.com/mropert/optick/actions/workflows/build.yml)

| Core library | GUI |
| ------------ | --- |
| Windows (x64: MSVC), Linux (x64: GCC, Clang), macOS (arm64: Apple Clang) | Windows (x64) |

| Features | Windows | Linux | MacOS |
| -------- | ------- | ----- | ----- |
| Instrumentation | :heavy_check_mark: | :heavy_check_mark: | :heavy_check_mark: |
| Switch Contexts | :heavy_check_mark: ETW | :heavy_check_mark: FTrace | :heavy_check_mark: DTrace |
| Sampling | :heavy_check_mark: ETW | | |
| GPU | :heavy_check_mark: D3D12, Vulkan | :heavy_check_mark: Vulkan | :heavy_check_mark: Vulkan |

## List of Games and Studios who have used Optick
* 4A Games
* Allods Team
* Crytech
* Larian Studios
* Paradox Development Studio
* Armored Warfare
* Metro Exodus
* Skyforge
* Warface

## Video Tutorial
[![Optick Video Tutorial](https://github.com/bombomby/brofiler/blob/gh-pages/images/VideoThumbnail.jpg)](https://www.youtube.com/watch?v=p57TV5342fo)

## Basic Integration (one line of code)
1) Copy 'src' folder from the repository or latest release to your game project
2) Add `OPTICK_FRAME("MainThread");` macro to the main loop of your game and `#include "optick.h"` header
```c++
#include "optick.h"
...
while( true ) 
{
	OPTICK_FRAME("MainThread");
	engine.Update();
}
```
3) Use `OPTICK_EVENT();` macro to instrument a function
```c++
void SlowFunction()
{ 
	OPTICK_EVENT();
	...
}
```
4) Add `OPTICK_THREAD("Name");` macro to declare a new thread with Optick
```c++
void WorkerThread(...)
{
	OPTICK_THREAD("Worker");
	while (isRunning)
	{
		...
	}
}
```
5) Edit `optick.config.h` to enable/disable some of the features in specific configs or platforms.<br/>(e.g. disabling Optick in final builds)

> :warning: If your Game uses **dynamic linking** and you are planning to **use Optick from multiple dlls** within the same executable - please make sure that Optick's code is added to the common **Dynamic Library** and this library is compiled with **OPTICK_EXPORT** define (Static Library won't work).<br/>
> You could also use precompiled **OptickCore.dll** which is packaged with every release:
> - Add `include` folder to the extra include dirs of your project
> - Add `lib/x64/debug` and `lib/x64/release` to the extra library dirs of your project
> - Copy `lib/x64/debug/OptickCore.dll` and `lib/x64/release/OptickCore.dll` to the debug and release output folders of your project respectively

## API
All the available API calls are documented [here](docs/API.md).

## Samples
Add `-DOPTICK_BUILD_SAMPLES=1` to the cmake configuration command line and the generated project will contain the samples available
to the current platform.

| [WindowsD3D12](samples/WindowsD3D12) | [WindowsVulkan](samples/WindowsVulkan) | [ConsoleApp](samples/ConsoleApp) |
| ---------- | ------------ | ------------- |
| ![WindowsD3D12](docs/images/WindowsD3D12.png) | ![WindowsVulkan](docs/images/WindowsVulkan.png) | ![ConsoleApp](docs/images/ConsoleApp2.png) |
| DirectX12 multithreading sample with Optick integration | SaschaWillems's vulkan multithreading sample with Optick integration | Basic ConsoleApp with Optick integration  (Windows, Linux, MacOS) |

## How To Start?
You can find a short instruction here:<br/>
https://github.com/bombomby/optick/wiki/How-to-start%3F-(Programmers-Setup)

## FAQ

### Does Optick Relaunched offer console support?

Not at the moment. The GUI client remains backwards compatible with the older captures and server-side code,
but the maintainers do not have the ability to provide updated sources or binaries for consoles.

### Does Optick Relaunched offer an Unreal plugin?

The original Unreal 4/5 plugin source is still part of the repository, but it is not actively maintained, and
this project does not provide prebuilt releases of it at the moment. This may change in the future
if requested by users, feel free to open an issue if you'd be interested.

### Why revive Optick if Tracy exists?

Tracy is a great profiling tool and if you like it, by all means use it. I personally enjoyed using Optick
for many years and have never made the jump to Tracy (even if my personal projects support both), so
I decided to spend some time improving it and keeping the project alive. Pick whichever you like best!
