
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

Dictionary<string, Func<IDemo>> demos =
    new()
    {
        ["triangle"] = () => new TriangleDemo(),
        ["rotatingSquare"] = () => new RotatingSquareDemo(),
        ["bouncingCircle"] = () => new BouncingCircleDemo(),
        ["inputDevicesAndInteractionDemo"] = () => new InputDevicesAndInteractionDemo(),
    };
var context = ImGui.CreateContext();

try
{
    IDemo demo = new InputDevicesAndInteractionDemo();

    demo.Run();
}
finally
{
    ImGui.DestroyContext(context);
    Glfw.Terminate();
}

