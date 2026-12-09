using Brutal.VulkanApi;

namespace KatRender.Editor;

public class EditorViewport
{
    public VkImage ColorImage;
    public VkImageView ColorView;

    public int Width;
    public int Height;
    
}