using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;

namespace KatRender.Graphics.Vulkan;

public sealed class FrameSync : IDisposable
{
    private readonly DeviceEx _device;
    public VkSemaphore ImageAvailable;
    public VkSemaphore[] RenderFinished;
    public VkFence FrameFence;

    private FrameSync(DeviceEx device, VkSemaphore imageAvailable, VkSemaphore[] renderFinished, VkFence frameFence)
    {
        _device = device;
        ImageAvailable = imageAvailable;
        RenderFinished = renderFinished;
        FrameFence =  frameFence;
    }

    public static FrameSync Create(DeviceEx device, VkImage[] images)
    {
        var imageAvailable = device.CreateSemaphore(new VkSemaphoreCreateInfo(), null);
        var renderFinished = images.Select(_ => device.CreateSemaphore(new VkSemaphoreCreateInfo(), null)).ToArray();
        var frameFence = device.CreateFence(VkFenceCreateFlags.SignaledBit, null);
        return new FrameSync(device, imageAvailable, renderFinished, frameFence);
    }
    public int BeginFrame(VkSwapchainKHR swapchain)
    {
        _device.WaitForFence(FrameFence, -1);

        _device.ResetFences([FrameFence]);
        
        // The window can't be resized, so the swapchain is never rebuilt: ErrorOutOfDateKHR throws here and a
        // SuboptimalKHR result is ignored. A resizable window would recreate the swapchain in both cases.
        _device.AcquireNextImageKHR(swapchain, -1, ImageAvailable, VkFence.NullHandle, out var imageIndex);

        return imageIndex;
    }
    
    public VkSemaphore GetRenderFinished(int imageIndex)
    {
        return RenderFinished[imageIndex];
    }
    public void Dispose()
    {
        _device.DestroyFence(FrameFence, null);
        _device.DestroySemaphore(ImageAvailable, null);
        foreach (var semaphore in RenderFinished)
            _device.DestroySemaphore(semaphore, null);
    }
}