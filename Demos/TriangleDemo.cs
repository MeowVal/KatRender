using Brutal;
using Brutal.GlfwApi;
using Brutal.Numerics;
using Brutal.SlangApi;
using Brutal.Strings;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using KatRender.Core;
using KatRender.Graphics.Buffers;
using KatRender.Graphics.Shaders;
using KatRender.Graphics.Vulkan;

namespace KatRender.Demos;

public sealed class TriangleDemo : IDemo
{
    public unsafe void Run()
    {
        Glfw.WindowHint(GlfwWindowHint.ClientApi, Glfw.Constants.GLFW_NO_API);
        Glfw.WindowHint(GlfwWindowHint.Resizable,
            Glfw.Constants.GLFW_FALSE); // A fixed size means no swapchain rebuilds.

        using var window = Glfw.CreateWindow(
            new GlfwWindow.CreateInfo { Title = "Demo Vulkan", Size = new int2(640, 480) }
        );

        window.OnKey += (handle, key, _, _, _) =>
        {
            if (key == GlfwKey.Escape)
                handle.ShouldClose = true;
        };

        using var context = GraphicsContext.Create(window);

        ReadOnlySpan<Vertex> vertices =
        [
            new(new float2(0.0f, -0.5f), new float3(1.0f, 0.0f, 0.0f)),
            new(new float2(0.5f, 0.5f), new float3(0.0f, 1.0f, 0.0f)),
            new(new float2(-0.5f, 0.5f), new float3(0.0f, 0.0f, 1.0f)),
        ];
        
        var vertexBuffer = GpuBuffer.CreateVertexBuffer(context.Allocator, vertices);

        using var swapchain = Swapchain.Create(context.PhysicalDevice, context.Device, context.Surface, window);


        var shaderSource = "Shaders/Triangle.slang"u8;
        // ShaderStages owns the modules and destroys them on Dispose.
        using var shaderStages = new ShaderStages(
            context.Device,
            [
                Presets.ShaderStage.Vertex(
                    SlangShaderCompiler.Compile(
                        context.Device,
                        shaderSource,
                        "vertexMain"u8,
                        Stage.Vertex
                    )
                ),
                Presets.ShaderStage.Fragment(
                    SlangShaderCompiler.Compile(
                        context.Device,
                        shaderSource,
                        "fragmentMain"u8,
                        Stage.Fragment
                    )
                ),
            ],
            null
        );

        // Pipeline: Presets cover the common fixed-function state.
        // VertexInput builds the binding and attributes from the Vertex struct's fields.
        var vertexInput = new VertexInput(1, 2).AddBindingWithAttributes<Vertex>(0, 0, VkVertexInputRate.Vertex);
        var viewport = new VkViewport
        {
            Width = swapchain.Extent.Width,
            Height = swapchain.Extent.Height,
            MaxDepth = 1,
        };
        var scissor = new VkRect2D(swapchain.Extent);
        var viewportState = new VkPipelineViewportStateCreateInfo
        {
            ViewportCount = 1,
            Viewports = &viewport,
            ScissorCount = 1,
            Scissors = &scissor,
        };
        var format = swapchain.Format;
        var rendering = new VkPipelineRenderingCreateInfo { ColorAttachmentCount = 1, ColorAttachmentFormats = &format };

        var pipelineLayout = context.Device.CreatePipelineLayout([], [], null);
        var pipeline = context.Device.CreateGraphicsPipeline(
            VkPipelineCache.NullHandle,
            new VkGraphicsPipelineCreateInfo
            {
                Next = &rendering,
                StageCount = shaderStages.Count,
                Stages = shaderStages,
                VertexInputState = vertexInput,
                InputAssemblyState = Presets.InputAssembly.TriangleList,
                ViewportState = &viewportState,
                RasterizationState = Presets.Rasterization.Fill.CullNone,
                MultisampleState = Presets.Multisample.None,
                ColorBlendState = Presets.BlendState.BlendNone,
                Layout = pipelineLayout,
            },
            null
        );

        // Commands and synchronisation: one frame in flight.
        var commandPool = context.Device.CreateCommandPool(
            new VkCommandPoolCreateInfo
            {
                QueueFamilyIndex = context.GraphicsQueueFamily,
                Flags = VkCommandPoolCreateFlags.ResetCommandBufferBit,
            },
            null
        );
        var commandBuffer = context.Device.AllocateCommandBuffer(
            new VkCommandBufferAllocateInfo { CommandPool = commandPool, Level = VkCommandBufferLevel.Primary }
        );

        using var frameSync = FrameSync.Create(context.Device,swapchain.Images);

        void TransitionImage(
            VkImage image,
            VkImageLayout from,
            VkImageLayout to,
            VkPipelineStageFlags srcStage,
            VkPipelineStageFlags dstStage,
            VkAccessFlags srcAccess,
            VkAccessFlags dstAccess
        )
        {
            commandBuffer.PipelineBarrier(
                srcStage,
                dstStage,
                VkDependencyFlags.None,
                [],
                [],
                [
                    new VkImageMemoryBarrier
                    {
                        SrcAccessMask = srcAccess,
                        DstAccessMask = dstAccess,
                        OldLayout = from,
                        NewLayout = to,
                        SrcQueueFamilyIndex = VK.QUEUE_FAMILY_IGNORED,
                        DstQueueFamilyIndex = VK.QUEUE_FAMILY_IGNORED,
                        Image = image,
                        SubresourceRange = swapchain.ColourRange,
                    },
                ]
            );
        }

        while (!window.ShouldClose)
        {
            Glfw.PollEvents();

            var imageIndex = frameSync.BeginFrame(swapchain.Handle);
            var image = swapchain.Images[imageIndex];

            commandBuffer.Reset();
            commandBuffer.Begin(VkCommandBufferUsageFlags.OneTimeSubmitBit);

            TransitionImage(
                image,
                VkImageLayout.Undefined,
                VkImageLayout.ColorAttachmentOptimal,
                VkPipelineStageFlags.ColorAttachmentOutputBit,
                VkPipelineStageFlags.ColorAttachmentOutputBit,
                VkAccessFlags.None,
                VkAccessFlags.ColorAttachmentWriteBit
            );

            var colorAttachment = new VkRenderingAttachmentInfo
            {
                ImageView = swapchain.ImageViews[imageIndex],
                ImageLayout = VkImageLayout.ColorAttachmentOptimal,
                LoadOp = VkAttachmentLoadOp.Clear,
                StoreOp = VkAttachmentStoreOp.Store,
                ClearValue = new VkClearColorValue { Float32 = new float4(0.1f, 0.1f, 0.1f, 1.0f) },
            };

            commandBuffer.BeginRendering(
                new VkRenderingInfo
                {
                    RenderArea = new VkRect2D(swapchain.Extent),
                    LayerCount = 1,
                    ColorAttachmentCount = 1,
                    ColorAttachments = &colorAttachment,
                }
            );
            commandBuffer.BindPipeline(VkPipelineBindPoint.Graphics, pipeline);
            commandBuffer.BindVertexBuffers(0, [vertexBuffer.Buffer], [new ByteSize64(0)]);
            commandBuffer.Draw(3, 1, 0, 0);
            commandBuffer.EndRendering();

            TransitionImage(
                image,
                VkImageLayout.ColorAttachmentOptimal,
                VkImageLayout.PresentSrcKHR,
                VkPipelineStageFlags.ColorAttachmentOutputBit,
                VkPipelineStageFlags.BottomOfPipeBit,
                VkAccessFlags.ColorAttachmentWriteBit,
                VkAccessFlags.None
            );

            commandBuffer.End();

            var signalSemaphore = frameSync.GetRenderFinished(imageIndex);
            context.GraphicsQueue.Submit(
                [frameSync.ImageAvailable],
                [VkPipelineStageFlags.ColorAttachmentOutputBit],
                [commandBuffer],
                [signalSemaphore],
                frameSync.FrameFence
            );

            var swapchains = swapchain.Handle;
            context.GraphicsQueue.PresentKHR(
                new VkPresentInfoKHR
                {
                    WaitSemaphoreCount = 1,
                    WaitSemaphores = &signalSemaphore,
                    SwapchainCount = 1,
                    Swapchains = &swapchains,
                    ImageIndices = &imageIndex,
                }
            );
        }

        // The handles above aren't IDisposable, so they're destroyed here once the GPU is idle, before the
        // using declarations dispose the shader stages, device, instance and window.

        context.Allocator.DestroyBuffer(vertexBuffer.Buffer, vertexBuffer.Allocation);
        context.Device.DestroyCommandPool(commandPool, null);
        context.Device.DestroyPipeline(pipeline, null);
        context.Device.DestroyPipelineLayout(pipelineLayout, null);
    }

    struct Vertex(float2 position, float3 color)
    {
        public float2 Position = position;
        public float3 Color = color;
    }
}
