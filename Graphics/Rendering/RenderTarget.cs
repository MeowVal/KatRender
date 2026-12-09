using Brutal.VulkanApi;

namespace KatRender.Graphics.Rendering;

public sealed class RenderTarget
{
    public VkImage Image;
    public VkImageView View;
    public VkSampler Sampler;

    public int Width;
    public int Height;
}