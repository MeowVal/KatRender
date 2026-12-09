using Brutal.VulkanApi;
using Brutal.VulkanApi.Vma;

namespace KatRender.Graphics.Buffers;

public sealed class MeshBuffer<T>
{
    public VkBuffer Buffer;
    public VmaAllocation Allocation;
}