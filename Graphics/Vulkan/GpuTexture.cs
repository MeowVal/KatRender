using Brutal;
using Brutal.ImGuiApi;
using Brutal.Memory;
using Brutal.Pointers;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using KatRender.Core;
using KatRender.Graphics.Buffers;

namespace KatRender.Graphics.Vulkan;

public sealed class GpuTexture : IDisposable
{
    private readonly DeviceEx _device;
    private readonly VmaAllocator _allocator;

    public VkImage Image { get; }

    public VkImageView View { get; }

    public VkSampler Sampler { get; }

    public VmaAllocation Allocation { get; }

    private GpuTexture(
        DeviceEx device,
        VmaAllocator allocator,
        VkImage image,
        VkImageView view,
        VkSampler sampler,
        VmaAllocation allocation)
    {
        _device = device;
        _allocator = allocator;

        Image = image;
        View = view;
        Sampler = sampler;
        Allocation = allocation;
    }
    
    
    public static GpuTexture CreateRgba8Texture(GraphicsContext context, Ptr pixels, int width, int height, int byteCount)
    {
        using var stagingBuffer = GpuBuffer.CreateStagingBuffer(context.Allocator, (ByteSize)byteCount);
        Mem.Copy(pixels, stagingBuffer.AllocationInfo.PMappedData, (ByteSize)byteCount);
        context.Allocator.FlushAllocation(stagingBuffer.Allocation, ByteSize.Zero, (ByteSize)byteCount);
        var imageRange = new VkImageSubresourceRange 
        {
                AspectMask = VkImageAspectFlags.ColorBit,
                LevelCount = 1,
                LayerCount = 1
            };
        

        var result = context.Allocator.CreateImage(
           new VkImageCreateInfo
           {
               ImageType = VkImageType._2D,
               Format = VkFormat.R8G8B8A8UNorm,

               Extent = new VkExtent3D
               {
                   Width = width,
                   Height = height,
                   Depth = 1,
               },

               MipLevels = 1,
               ArrayLayers = 1,

               Samples = VkSampleCountFlags._1Bit,
               Tiling = VkImageTiling.Optimal,

               Usage =
                   VkImageUsageFlags.TransferDstBit |
                   VkImageUsageFlags.SampledBit,
           },

           new VmaAllocationCreateInfo
           {
               Usage = VmaMemoryUsage.AutoPreferDevice
           },

           out var image,
           out var imageAllocation,
           out var imageAllocationInfo
           );

        if (result != VkResult.Success)
            throw new Exception("Failed to create image.");
        
        UploadToImage(context, width, height, image, imageRange, stagingBuffer);

        // Create ImageView
        var imageView =
            context.Device.CreateImageView(
                new VkImageViewCreateInfo
                {
                    Image = image,
                    ViewType = VkImageViewType._2D,
                    Format = VkFormat.R8G8B8A8UNorm,

                    SubresourceRange =
                        new VkImageSubresourceRange
                        {
                            AspectMask = VkImageAspectFlags.ColorBit,
                            LevelCount = 1,
                            LayerCount = 1
                        }
                },
                null);

        // Create Sampler
        var sampler =
            context.Device.CreateSampler(
                new VkSamplerCreateInfo
                {
                    MagFilter = VkFilter.Linear,
                    MinFilter = VkFilter.Linear,

                    MipmapMode =
                        VkSamplerMipmapMode.Linear,

                    AddressModeU = VkSamplerAddressMode.ClampToEdge,
                    AddressModeV = VkSamplerAddressMode.ClampToEdge,
                    AddressModeW = VkSamplerAddressMode.ClampToEdge,

                    MaxAnisotropy = 1.0f,
                },
                null);

        return new GpuTexture(
            context.Device,
            context.Allocator,
            image,
            imageView,
            sampler,
            imageAllocation
            );

    }

    private static void UploadToImage(GraphicsContext context, int width, int height, VkImage image,
        VkImageSubresourceRange imageRange, GpuBuffer stagingBuffer, VkImageLayout oldLayout = VkImageLayout.Undefined,
        int offsetX = 0, int offsetY = 0)
    {
        using var uploadCommands = CommandContext.Create(context.Device, context.GraphicsQueueFamily);
        uploadCommands.Buffer.Begin(VkCommandBufferUsageFlags.OneTimeSubmitBit);
        
        KatsVulkanHelpers.TransitionImage(
            uploadCommands.Buffer,
            image,
            imageRange,
            VkImageLayout.Undefined,
            VkImageLayout.TransferDstOptimal,
            oldLayout == VkImageLayout.Undefined ? VkPipelineStageFlags2.TopOfPipeBit : VkPipelineStageFlags2.FragmentShaderBit,
            VkPipelineStageFlags2.TransferBit,
            oldLayout == VkImageLayout.Undefined ? VkAccessFlags2.None : VkAccessFlags2.ShaderReadBit,
            VkAccessFlags2.TransferWriteBit
        );
        
        uploadCommands.Buffer.CopyBufferToImage(
            stagingBuffer.Buffer, 
            image, 
            VkImageLayout.TransferDstOptimal,
            [
                new VkBufferImageCopy
                {
                    BufferOffset = ByteSize.Zero,
                    BufferRowLength = 0,
                    BufferImageHeight = 0,
                    
                    ImageSubresource = new VkImageSubresourceLayers
                    {
                        AspectMask = VkImageAspectFlags.ColorBit,
                        MipLevel = 0,
                        BaseArrayLayer = 0,
                        LayerCount = 1
                    },
                    ImageOffset = new VkOffset3D
                    {
                        X = offsetX,
                        Y = offsetY,
                        Z = 0
                    },

                    ImageExtent = new VkExtent3D
                    {
                        Width = width,
                        Height = height,
                        Depth = 1
                    }
                }
            ]);
        KatsVulkanHelpers.TransitionImage(
            uploadCommands.Buffer,
            image,
            imageRange,
            VkImageLayout.TransferDstOptimal,
            VkImageLayout.ShaderReadOnlyOptimal,
            VkPipelineStageFlags2.TransferBit,
            VkPipelineStageFlags2.FragmentShaderBit,
            VkAccessFlags2.TransferWriteBit,
            VkAccessFlags2.ShaderReadBit
        );
        
        uploadCommands.Buffer.End();
        
        var fence = context.Device.CreateFence(VkFenceCreateFlags.None, null);

        context.GraphicsQueue.Submit(
            [],
            [],
            [uploadCommands.Buffer],
            [],
            fence
        );

        context.Device.WaitForFence(fence, -1);

        context.Device.DestroyFence(fence, null);
    }
    public unsafe void UpdateRgba8Region(GraphicsContext context, ImTextureDataPtr tex)
    {
        var rect = tex.UpdateRect;

        if (rect.w <= 0 || rect.h <= 0)
            return;

        if (tex.Format != ImTextureFormat.RGBA32)
            throw new NotSupportedException("Expected RGBA32 texture.");

        int rowSize = checked(rect.w * tex.BytesPerPixel);
        int byteCount = checked(rowSize * rect.h);

        using var stagingBuffer = GpuBuffer.CreateStagingBuffer(context.Allocator, (ByteSize)byteCount);

        byte* destination = (byte*)stagingBuffer.AllocationInfo.PMappedData;

        for (int y = 0; y < rect.h; y++)
        {
            byte* source = (byte*)tex.GetPixelsAt(rect.x, rect.y + y);

            Buffer.MemoryCopy(
                source,
                destination + y * rowSize,
                rowSize,
                rowSize
            );
        }

        context.Allocator.FlushAllocation(
            stagingBuffer.Allocation,
            ByteSize.Zero,
            (ByteSize)byteCount
        );

        var imageRange = new VkImageSubresourceRange
        {
            AspectMask = VkImageAspectFlags.ColorBit,
            LevelCount = 1,
            LayerCount = 1
        };

        UploadToImage(
            context,
            rect.w,
            rect.h,
            Image,
            imageRange,
            stagingBuffer,
            VkImageLayout.ShaderReadOnlyOptimal,
            rect.x,
            rect.y
        );
    }

    public void Dispose()
    {
        _device.DestroySampler(Sampler, null);
        _device.DestroyImageView(View, null);

        _allocator.DestroyImage(
            Image,
            Allocation);
    }
}
