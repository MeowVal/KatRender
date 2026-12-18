
using System.Diagnostics;
using Brutal.GlfwApi;
using Brutal.ImGuiApi;
using Brutal.VulkanApi;
using KatRender.Demos;


if (!Glfw.Init())
{
    var errorCode = Glfw.GetError(out var errorMessage);
    throw new InvalidOperationException($"Failed to initialize GLFW: {errorCode}, {errorMessage}");
}

// GLFW can't find Brutal's Vulkan loader (libVulkanEx, not libvulkan.1) by itself, so touching Vulkan first loads it.
_ = Vulkan.GetInstanceProcAddr;

Dictionary<string, Func<IDemo>> demos = new()
    {
        ["Triangle"] = () => new TriangleDemo(),
        ["Rotating Square"] = () => new RotatingSquareDemo(),
        ["Bouncing Circle"] = () => new BouncingCircleDemo(),
        ["Input Devices & Interaction"] = () => new InputDevicesAndInteractionDemo(),
    };
var context = ImGui.CreateContext();

try
{
    DemoLauncher launcher = new DemoLauncher(demos);

    IDemo? selectedDemo = launcher.Run();
    Console.WriteLine(
        $"Selected demo: {selectedDemo?.GetType().Name ?? "None"}");

    selectedDemo?.Run();
}
finally
{
    ImGui.DestroyContext(context);
    Glfw.Terminate();
}

enum LauncherState
{
    Splash,
    Menu,
    Launching
}