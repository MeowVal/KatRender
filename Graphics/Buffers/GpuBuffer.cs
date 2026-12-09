using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Vma;

namespace KatRender.Graphics.Buffers;

public readonly record struct GpuBuffer(VkBuffer Buffer, VmaAllocation Allocation, ByteSize Size)
{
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

        return new GpuBuffer(buffer, allocation, verticesSize);
    }
}