using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Vma;

namespace KatRender.Graphics.Buffers;

public readonly record struct GpuBuffer(VkBuffer Buffer, VmaAllocation Allocation, ByteSize Size)
{
    public static unsafe GpuBuffer CreateVertexBuffer<T>(
        VmaAllocator allocator,
        ReadOnlySpan<T> data)
        where T : unmanaged
    {
        var size = ByteSize.Of(data);

        allocator.CreateBuffer(
            new VkBufferCreateInfo
            {
                Size = size,
                Usage = VkBufferUsageFlags.VertexBufferBit
            },
            new VmaAllocationCreateInfo
            {
                Usage = VmaMemoryUsage.Auto,
                Flags =
                    VmaAllocationCreateFlags.HostAccessSequentialWriteBit |
                    VmaAllocationCreateFlags.MappedBit
            },
            out var buffer,
            out var allocation,
            out var allocationInfo);

        data.CopyTo(
            new Span<T>(
                (void*)allocationInfo.PMappedData,
                data.Length));

        allocator.FlushAllocation(
            allocation,
            ByteSize.Zero,
            size);

        return new GpuBuffer(
            buffer,
            allocation,
            size);
    }
}