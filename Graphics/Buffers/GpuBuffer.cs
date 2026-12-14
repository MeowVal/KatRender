using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Vma;

namespace KatRender.Graphics.Buffers;

public sealed class GpuBuffer : IDisposable
{
    private readonly VmaAllocator _allocator;

    public VkBuffer Buffer { get; }

    public VmaAllocation Allocation { get; }
    
    public VmaAllocationInfo AllocationInfo { get; }

    public ByteSize Size { get; }

    private GpuBuffer(
        VmaAllocator allocator,
        VkBuffer buffer,
        VmaAllocation allocation,
        VmaAllocationInfo allocationInfo,
        ByteSize size)
    {
        _allocator = allocator;
        Buffer = buffer;
        Allocation = allocation;
        AllocationInfo = allocationInfo;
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

        return new GpuBuffer(allocator, buffer, allocation, allocationInfo, verticesSize);
    }
    public static GpuBuffer CreateDynamicVertexBuffer<T>(VmaAllocator allocator, int capacity) where T : unmanaged
    {
        var size = ByteSize.Of<T>() * capacity;

        allocator.CreateBuffer(
            new VkBufferCreateInfo { Size = size, Usage = VkBufferUsageFlags.VertexBufferBit },
            new VmaAllocationCreateInfo
            {
                Usage = VmaMemoryUsage.Auto,
                Flags = VmaAllocationCreateFlags.HostAccessSequentialWriteBit | VmaAllocationCreateFlags.MappedBit
            },
            out var buffer,
            out var allocation,
            out var allocationInfo);

        return new GpuBuffer(allocator, buffer, allocation, allocationInfo, size);
    }
    
    public static GpuBuffer CreateDynamicIndexBuffer<T>(VmaAllocator allocator, int capacity) where T : unmanaged
    {
        var size = ByteSize.Of<T>() * capacity;

        allocator.CreateBuffer(
            new VkBufferCreateInfo { Size = size, Usage = VkBufferUsageFlags.IndexBufferBit },
            new VmaAllocationCreateInfo
            {
                Usage = VmaMemoryUsage.Auto,
                Flags = VmaAllocationCreateFlags.HostAccessSequentialWriteBit | VmaAllocationCreateFlags.MappedBit
            },
            out var buffer,
            out var allocation,
            out var allocationInfo);

        return new GpuBuffer(allocator, buffer, allocation, allocationInfo, size);
    }
    
    public static unsafe GpuBuffer CreateUniformBuffer<T>(VmaAllocator allocator, ReadOnlySpan<T> uniforms) where T : unmanaged
    {
        var uniformSize = ByteSize.Of(uniforms);

        allocator.CreateBuffer(
            new VkBufferCreateInfo { Size = uniformSize, Usage = VkBufferUsageFlags.UniformBufferBit },
            new VmaAllocationCreateInfo
            {
                Usage = VmaMemoryUsage.Auto, 
                Flags = VmaAllocationCreateFlags.HostAccessSequentialWriteBit | VmaAllocationCreateFlags.MappedBit
            },
            out var buffer,
            out var allocation,
            out var allocationInfo
        );

        uniforms.CopyTo(new Span<T>((void*)allocationInfo.PMappedData, uniforms.Length));

        allocator.FlushAllocation(allocation, ByteSize.Zero, uniformSize);

        return new GpuBuffer(allocator, buffer, allocation, allocationInfo, uniformSize);
    }
    public static GpuBuffer CreateStagingBuffer(VmaAllocator allocator, ByteSize size) 
    {
        allocator.CreateBuffer(
            new VkBufferCreateInfo { Size = size, Usage = VkBufferUsageFlags.TransferSrcBit },
            new VmaAllocationCreateInfo
            {
                Usage = VmaMemoryUsage.Auto,
                Flags = VmaAllocationCreateFlags.HostAccessSequentialWriteBit | VmaAllocationCreateFlags.MappedBit
            },
            out var buffer,
            out var allocation,
            out var allocationInfo);
        return new GpuBuffer(allocator, buffer, allocation, allocationInfo, size);
    }
    
    public unsafe void Upload<T>(ReadOnlySpan<T> data) where T : unmanaged
    { 
        if (ByteSize.Of(data) > Size) 
            throw new InvalidOperationException("Upload exceeds buffer capacity.");
        
        var destination = new Span<T>((void*)AllocationInfo.PMappedData, data.Length);
        
        data.CopyTo(destination);

        _allocator.FlushAllocation(Allocation, ByteSize.Zero, Size);
    }

    public void Dispose()
    {
        _allocator.DestroyBuffer(Buffer, Allocation);
    }

}