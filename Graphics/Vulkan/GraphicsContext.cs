using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;

namespace KatRender.Core;

public sealed class GraphicsContext
{
    public Instance Instance { get; }
    public PhysicalDevice PhysicalDevice { get; }
    public DeviceEx Device { get; }
    public Queue GraphicsQueue { get; }
    public VmaAllocator Allocator { get; }
}