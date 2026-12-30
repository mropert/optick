# Optick API

## Recording CPU events

### `OPTICK_EVENT()`

Scoped profiling event which automatically grabs current function name.
This acts as a RAII object that starts the event scope at construction and automatically ends it on
destruction.

Example:
```cpp
void Function()
{
	OPTICK_EVENT();
	... code ...
}
```

Alternatively:
```cpp
void Function()
{
	OPTICK_EVENT("CustomFunctionName");
	... code ...
}
```
Notes:
* Optick captures full name of the function including name space and arguments.
* Full name is usually shortened in the Optick GUI in order to highlight the most important bits.
* If passing a custom string label, it must be static as the value is cached the first time the scope
  is used. See `OPTICK_EVENT_DYNAMIC()` for alternatives.

### `OPTICK_EVENT()` with category

As previous but overrides the default color mechanism (based on the label's hash) for
a user-specified one.

Example:
```cpp
void ReadFile()
{
    OPTICK_EVENT(Optick::Category::IO);
    ... code ...
}
```

Or with a custom label:
```cpp
void ReadFile()
{
    OPTICK_EVENT("ReadFile", Optick::Category::IO);
    ... code ...
}
```

Optick pre-defines about 30 categories commonly found in games under `Optick::Category`
and assigns them a color. Users can define their own by calling `OPTICK_MAKE_CATEGORY()`.

```cpp
const auto MyCategory = OPTICK_MAKE_CATEGORY(0, Optick::Color::Orange);
// With custom ARGB
const auto MyBlueCategory = OPTICK_MAKE_CATEGORY(0, 0xFF000091);
```

Notes:
* Events using `Optick::Category::WaitEmpty`, `Optick::Color::White` and its corresponding hex (0xFFFFFFFF)
  will be stripped from the capture if they appear at the top level of a thread and leave the timeline empty
  in the UI.
* Categories today are only used to set custom colors and the category mask/ID is ignored by the UI.
  This may change in the future, but in the meantime it is recommended to use 0 for custom categories.
* `OPTICK_CATEGORY()` is an alias to `OPTICK_EVENT()` with explicit categories that is kept for backward compatibility.

### `OPTICK_EVENT_DYNAMIC(str)`

Like `OPTICK_EVENT()`, but allows for dynamic strings that change at runtime. As this requires
lookups and possible on-the-fly label generation, it comes with measurable overhead so it shouldn't be used in
tight loops. Consider using `OPTICK_CUSTOM_EVENT()` instead.

```cpp
void ProcessCommands(std::span<Commands> cmds)
{
    for (auto& cmd : cmds)
    {
        OPTICK_EVENT_DYNAMIC(cmd.GetName());
        cmd.Process();
    }
}
```

### `OPTICK_CUSTOM_EVENT(event)`

Similar to `OPTICK_EVENT_DYNAMIC()` but takes a predefined event description. This
accomplishes the same function but allows the user to construct and store event descriptions
ahead of time to avoid the cost of dynamic label generation.

```cpp
void CommandRegistry::Init()
{
    for (auto& command_type : all_types)
    {
        command_type.SetEventDesc(Optick::EventDescription::CreateShared(command_type.GetName()));
    }
}

void ProcessCommands(std::span<Commands> cmds)
{
    for (auto& cmd : cmds)
    {
        OPTICK_CUSTOM_EVENT(cmd.GetType().GetEventDesc());
        cmd.Process();
    }
}
```

Note: `EventDescription` are owned by Optick and should not be individually deleted by the application.
They will all be cleaned up when `OPTICK_SHUTDOWN()` is called.

### `OPTICK_TAG("Key", Value)`

Attaches a custom dynamic tag to the parent scope.
Supported types: int32_t, uint32_t, uint64_t, float, vec3, string (cut to 31 characters).

Example:
```cpp
OPTICK_TAG("PlayerName", name[index]);
OPTICK_TAG("Health", 100);
OPTICK_TAG("Score", 0x80000000u);
OPTICK_TAG("Height(cm)", 176.3f);
OPTICK_TAG("Address", (uint64_t)this);
OPTICK_TAG("Position", 123.0f, 456.0f, 789.0f);
```

### `OPTICK_PUSH()` and `OPTICK_POP()`

For the few cases where using RAII event scopes is inconvenient, Optick offers a manual push/pop API.

```cpp
OPTICK_PUSH("DoTheThing");
// Do something inline...
OPTICK_POP();
```

Notes:
* This also works with dynamic events with `OPTICK_PUSH_DYNAMIC()` and custom events with `Optick::Event::Push(*desc)`
* Failing to match every push with a pop will lead to undefined behaviour

## Application lifecycle

### `OPTICK_FRAME("MainThread")`

Marks the scope of the application's main event loop. This automatically registers the thread in Optick.
It also handles messages from Optick GUI once per iteration, which is required for the application to accept
connections and perform live captures from the UI.

```cpp
while (!quit)
{
    OPTICK_FRAME("MainThread");
    // poll events, process requests, etc...
}
```

Notes:
* The timing of each frame will be recorded in the capture and displayed at the top in the GUI in a bar chart.
* Applications should avoid calling `OPTICK_FRAME()` from multiple threads.

### `OPTICK_THREAD("WorkerThread")`

Marks the current thread as tracked by Optick. This is necessary for events to be recorded under that thread.
This is implicitly done for threads that call `OPTICK_FRAME()`, `OPTICK_START_CAPTURE()` or `OPTICK_APP()`.

It needs to be done only once per thread, ideally at initialization:
```cpp
std::jthread worker([]
{
    OPTICK_THREAD("WorkerThread");
    WorkerLoop();
});
```

Note: `OPTICK_THREAD()` creates a local scoped object like `OPTICK_EVENT()`. If it goes out of scope the
thread will be unregistered. It is recommended to put it at the top of the thread's main function.
When tracking a thread creation through `on_thread_create()` callbacks, use
`static thread_local OPTICK_THREAD("WorkerThread");`.

Events are indexed by thread + label. Meaning if the same thread calls `OPTICK_THREAD()` multiple times
with different labels, they will be recorded as separate entries in the timeline GUI.
Likewise, multiple threads using the same label will appear as different entries.

### `OPTICK_SET_STATE_CHANGED_CALLBACK(Callback)`

Registers state change callback. The callback will be repeated next frame if it returns `false` (not ready).
The states are:
* `START_CAPTURE` is sent when a capture starts (either through the GUI client or through programmatic means).
  This can be used to create a wait loop in the application that waits for a capture to start before proceeding.
* `STOP_CAPTURE` when a capture stops. It can be used to gather extra data that can then be attached to the capture,
  such as screenshots.
* `DUMP_CAPTURE` when a capture is being written (to disk or sent to the GUI).
  Use `Optick::AttachFile` and `Optick::AttachSummary` to attach custom data that will be exported with the capture
  and displayed in the GUI.
* `CANCEL_CAPTURE` if a capture is cancelled.

### `OPTICK_SET_MEMORY_ALLOCATOR(AllocFunction, FreeFunction, InitThreadFunction)`

Registers custom memory allocator within Optick to be used instead of the default new/delete,
as well as an init function called for Optick's internal threads if the custom memory allocator needs
to setup thread local data.

Example:
```cpp
OPTICK_SET_MEMORY_ALLOCATOR(custom_malloc, custom_free, nullptr);
```

Notes:
* This should be called before any other Optick function.
* Allocation and deallocation functions should be thread-safe, Optick doesn't do any synchronization for these calls

### `OPTICK_SHUTDOWN()`

Clears all the internal buffers allocated by Optick, as well as any GPU resource set up by `OPTICK_GPU_INIT_D3D12()`
and `OPTICK_GPU_INIT_VULKAN()`.

Notes:
* Users shouldn't call any Optick functions after shutting down the system (it might lead to undefined behaviour)
* If GPU capture is used, this should be called before freeing up the DX12/Vulkan device to avoid validation errors
  due to unfreed resources.

## Controlling captures

### `OPTICK_START_CAPTURE()`

Starts a new capture.

### `OPTICK_STOP_CAPTURE()`

Stops the current capture (Keeps data intact in the local buffers).

### `OPTICK_SAVE_CAPTURE(filename)`

Saves the current capture to a file. If the filename does not end in `.opt`, Optick will
automatically append a timestamp and the file extension to the path.

Example:
```cpp
OPTICK_SAVE_CAPTURE("ConsoleApp.opt");
```

Should the application need a custom writer, it can use the overload that takes a `CaptureSaveChunkCb` instead:

```cpp
backend->new_capture();
OPTICK_SAVE_CAPTURE([](const char* data, size_t sz)
{
    if (sz == 0)
    {
        // A zero block is sent as the EOF signal
        backend->send_capture();
    }
    else
    {
        backend->write_chunk(data, sz);
    }
});
```

Note that callbacks in Optick use C-style function pointers and cannot accept lambdas with captures.

### `OPTICK_APP(name)`

Generates and writes a capture for the whole scope.

Example:
```cpp
int main() {
    // Optick will automatically save a capture in the working directory
    // with the name "MyGame(2019-09-08.14-30-19).opt"
	OPTICK_APP("MyGame");
	...
}
```

## GPU events

### `OPTICK_GPU_INIT_D3D12(DEVICE, CMD_QUEUES, NUM_CMD_QUEUS)`

Initializes DirectX12 captures, this must be called once before `OPTICK_GPU_CONTEXT()` is used.

```cpp
ID3D12Device* pDevice = m_device.Get();
ID3D12CommandQueue* pCommandQueue = m_commandQueue.Get();
OPTICK_GPU_INIT_D3D12(pDevice, &pCommandQueue, 1);
```

Check [samples/WindowsD3D12](../samples/WindowsD3D12/) for more details.

### `OPTICK_GPU_INIT_VULKAN(DEVICES, PHYSICAL_DEVICES, CMD_QUEUES, CMD_QUEUES_FAMILY, NUM_CMD_QUEUS, FUNCTIONS)`

Initializes Vulkan captures, this must be called once before `OPTICK_GPU_CONTEXT()` is used.

```cpp
// Functions can be null, in which case Optick will use Vulkan API directly
OPTICK_GPU_INIT_VULKAN(&device, &physicalDevice, &queue, &vulkanDevice->queueFamilyIndices.graphics, 1, nullptr);
```

Check [samples/WindowsVulkan](../samples/WindowsVulkan/) for more details.

### `OPTICK_GPU_CONTEXT(CommandList)`

Setup GPU context for subsequent `OPTICK_GPU_EVENT()` calls.

Examples:
* `OPTICK_GPU_CONTEXT(cmdBuffer);` - all events will use the same command buffer within the scope
* `OPTICK_GPU_CONTEXT(cmdBuffer, Optick::GPU_QUEUE_COMPUTE);` - all events will use the same command buffer and queue for the scope
* `OPTICK_GPU_CONTEXT(cmdBuffer, Optick::GPU_QUEUE_COMPUTE, gpuIndex);` - all events will use the same command buffer and queue for the scope

### `OPTICK_GPU_EVENT(NAME)`

Creates a GPU scope that will encompass all the commands recorded during its lifetime.

```cpp
{
    OPTICK_GPU_EVENT("DrawShadows");
    // Vulkan commands
    vkCmdDrawIndexed(...);
    // DX12 commands
    cmdList->DrawIndexedInstanced(...);
}
```

Notes:
* Only the commands written to the command buffer supplied to the current `OPTICK_GPU_CONTEXT()` will be measured,
as internally Optick relies on inserting timestamp writes inside the command buffer.
* The current implementation supports about 1000 GPU events per frame on average (last 4 frames), after which it may
  raise asserts, validation errors or yield incorrect timings.

### `OPTICK_GPU_FLIP(SWAP_CHAIN)`

Signals to Optick that all the work for the current frame has been submitted to the GPU. Applications should call
this after all command buffers have been submitted and before waiting on presentation.

Notes:
* The swapchain argument can be null on Vulkan, allowing for GPU profiling on headless applications.
  This is not currently possible on DX12.
* Optick internally uses a ring of 4 buffers to avoid stalling on reading timestamps from past frames. If the application
  uses more than 3 frames in-flight, calling `OPTICK_GPU_FLIP()` might wait on the GPU to catch up.
