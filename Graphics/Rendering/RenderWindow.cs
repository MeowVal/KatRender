using Brutal.GlfwApi;
using Brutal.VulkanApi;

namespace KatRender.Graphics.Rendering;

public sealed class RenderWindow
{
    public GlfwWindow Window;
    public VkSurfaceKHR Surface;
    public VkSwapchainKHR Swapchain;
}