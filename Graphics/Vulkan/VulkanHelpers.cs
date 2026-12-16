using Brutal.VulkanApi;

namespace KatRender.Graphics.Vulkan;

public static class KatsVulkanHelpers
{
    public static unsafe void TransitionImage(
        CommandBuffer commandBuffer,
        VkImage image,
        VkImageSubresourceRange range,
        VkImageLayout from,
        VkImageLayout to,
        VkPipelineStageFlags2 srcStage,
        VkPipelineStageFlags2 dstStage,
        VkAccessFlags2 srcAccess,
        VkAccessFlags2 dstAccess
    )
    {
        var barrier = new VkImageMemoryBarrier2
        {
            SrcStageMask  = srcStage,
            SrcAccessMask = srcAccess,
            DstStageMask  = dstStage,
            DstAccessMask = dstAccess,
            OldLayout = from,
            NewLayout = to,
            Image = image,
            SubresourceRange = range,
        };
        
        
        commandBuffer.PipelineBarrier2(new VkDependencyInfo { ImageMemoryBarrierCount = 1, ImageMemoryBarriers = &barrier });
    }
}