using Brutal;
using Brutal.GlfwApi;
using Brutal.ImGuiApi.Backends;
using Brutal.VulkanApi;
using KatRender.Core;

namespace KatRender.Editor;

public sealed class ImGuiLayer : IDisposable
{
    private readonly VulkanBackend _vulkanBackend;
    private readonly GlfwBackend _glfwBackend;
 
    public ImGuiLayer(
        GraphicsContext context,
        GlfwWindow window,
        VkRenderPass renderPass,
        int imageCount)
    {
        _glfwBackend = new GlfwBackend(window, GlfwBackend.ClientApi.Vulkan);
 
        _vulkanBackend = new VulkanBackend(
            new VulkanBackend.CreateInfo
            {
                Device = context.Device,
                GraphicsQueue = context.GraphicsQueue,
                RenderPass = renderPass,
 
                MinImageCount = imageCount,
                ImageCount = imageCount,
 
                SampleCount = VkSampleCountFlags._1Bit,
 
                DescriptorPoolSize = 100,
                MinAllocationSize = ByteSize.Of(1024 * 1024)
            });
    }

    void IDisposable.Dispose()
    {
        _vulkanBackend.Dispose();
        _glfwBackend.Dispose();
    }
}
