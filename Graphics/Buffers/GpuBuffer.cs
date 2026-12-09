using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Vma;

namespace KatRender.Graphics.Buffers;

public sealed class GpuBuffer : IDisposable
{
    private readonly VmaAllocator _allocator;

    public VkBuffer Buffer { get; }

    public VmaAllocation Allocation { get; }

    public ByteSize Size { get; }

    private GpuBuffer(
        VmaAllocator allocator,
        VkBuffer buffer,
        VmaAllocation allocation,
        ByteSize size)
    {
        _allocator = allocator;
        Buffer = buffer;
        Allocation = allocation;
        Size = size;
    }
    
    public static unsafe GpuBuffer CreateVertexBuffer<T>(VmaAllocator allocator, ReadOnlySpan<T> vertices) where T : unmanaged
    {
        var verticesSize = ByteSize.Of(vertices);

        allocator.CreateBuffer(
            new VkBufferCreateInfo { Size = verticesSize, Usage = VkBufferUsageFlags.VertexBufferBit },
            new VmaAllocationCreateInfo
            {
                Usage = VmaMemoryUsage.Auto, 
                Flags = VmaAllocationCreateFlags.HostAccessSequentialWriteBit | VmaAllocationCreateFlags.MappedBit
            },
            out var buffer,
            out var allocation,
            out var allocationInfo
        );

        vertices.CopyTo(new Span<T>((void*)allocationInfo.PMappedData, vertices.Length));

        allocator.FlushAllocation(allocation, ByteSize.Zero, verticesSize);

        return new GpuBuffer(allocator, buffer, allocation, verticesSize);
    }

    public void Dispose()
    {
        _allocator.DestroyBuffer(Buffer, Allocation);
    }

}