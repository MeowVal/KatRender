using Brutal.VulkanApi;
namespace KatRender.Editor;

public class ImGuiFontTexture
{
    public VkDeviceMemory Memory;
    public VkImage Image;
    public VkImageView ImageView;
    public VkDescriptorSet DescriptorSet;
}