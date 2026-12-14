using System.Diagnostics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.GlfwApi;
using Brutal.ImGuiApi;
using Brutal.ImGuiApi.Backends;
using Brutal.ImGuiApi.FreeType;
using Brutal.Numerics;
using Brutal.SlangApi;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using KatRender.Core;
using KatRender.Editor;
using KatRender.Graphics.Buffers;
using KatRender.Graphics.Shaders;
using KatRender.Graphics.Vulkan;

namespace KatRender.Demos;

public class InputDevicesAndInteractionDemo : IDemo
{
    public unsafe void Run()
    {
        Glfw.WindowHint(GlfwWindowHint.ClientApi, Glfw.Constants.GLFW_NO_API);
        Glfw.WindowHint(GlfwWindowHint.Resizable,
            Glfw.Constants.GLFW_FALSE); // A fixed size means no swapchain rebuilds.

        using var window = Glfw.CreateWindow(
            new GlfwWindow.CreateInfo { Title = "Drawing demo", Size = new int2(600, 600) }
        );
        Console.WriteLine("window created "+window.Size);

        window.OnKey += (handle, key, _, _, _) =>
        {
            if (key == GlfwKey.Escape)
                handle.ShouldClose = true;
        };
        ImGui.GetIO().IniFilename = null;
        var io = ImGui.GetIO();

        io.BackendFlags |=
            ImGuiBackendFlags.RendererHasTextures;
        
        // Rasterize fonts with FreeType instead of the built-in stb_truetype.
        var fonts = ImGui.GetIO().Fonts;
        fonts.SetFontLoader(ImGuiFreeType.GetFontLoader());

        
        using var context = GraphicsContext.Create(window);

        var verticesList = new List<Vertex>();;
        var pointColour = new float3(0.0f, 0.0f, 0.0f);
        var clearColour = new float4(0.3921f, 0.5843f, 0.9294f, 1f);


        //var mousepos = new float2(0.0f, 0.0f);
        const int maxPoints = 1024;
        
        


        window.OnMouseButton += (handel, button, action, mods) =>
        {
            if (button != GlfwMouseButton.Left) return;
            //mousepos = new float2((float)handel.CursorX, (float)handel.CursorY);
            var point = new Vertex(
                new float3((float)handel.CursorX / handel.Size.X * 2.0f - 1.0f,
                    -1.0f + (float)handel.CursorY / handel.Size.Y * 2.0f, 0f),
                pointColour);
            AddPointQuad(verticesList, point, 0.04f);
        };
        
        //ReadOnlySpan<Vertex> vertices = CollectionsMarshal.AsSpan(verticesList);
        float3 v = new float3(0.0f, 0.0f, 0.0f);
        
        ReadOnlySpan<Uniforms> uniform =
        [
            new (v), 
        ];
        using var vertexBuffer = GpuBuffer.CreateDynamicVertexBuffer<Vertex>(context.Allocator, maxPoints);
        using var uniformBuffer = GpuBuffer.CreateUniformBuffer(context.Allocator, uniform);

        using var swapchain = Swapchain.Create(context.PhysicalDevice, context.Device, context.Surface, window);
        


        var shaderSource = "Shaders/InputDevicesAndInteraction.slang"u8;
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
        var descriptorSetLayout = context.Device.CreateDescriptorSetLayout(
            new DescriptorSetLayoutEx.CreateInfo
            {
                Bindings =
                [
                    new VkDescriptorSetLayoutBinding
                    {
                        Binding = 0,
                        DescriptorType = VkDescriptorType.UniformBuffer,
                        DescriptorCount = 1,
                        StageFlags = VkShaderStageFlags.VertexBit
                    }
                ]
            },
            null);
        
        var viewport = new VkViewport
        {
            Width = swapchain.Extent.Width,
            Height = swapchain.Extent.Height,
            MaxDepth = 1,
        };
        Console.WriteLine($"{swapchain.Extent.Width} x {swapchain.Extent.Height}");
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

        ReadOnlySpan<VkDescriptorSetLayout> layouts =
        [
            descriptorSetLayout
        ];
        var pipelineLayout = context.Device.CreatePipelineLayout(layouts, [], null);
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
        var poolSize = new VkDescriptorPoolSize
        {
            Type = VkDescriptorType.UniformBuffer,
            DescriptorCount = 1,
        };

        var descriptorPool = context.Device.CreateDescriptorPool(new DescriptorPoolEx.CreateInfo
            {
                MaxSets = 1,

                PoolSizes =
                [
                    new VkDescriptorPoolSize
                    {
                        Type = VkDescriptorType.UniformBuffer,
                        DescriptorCount = 1
                    }
                ]
            },
            null);
        
        var descriptorSet = context.Device.AllocateDescriptorSet(descriptorPool, descriptorSetLayout);

        var bufferInfo = new VkDescriptorBufferInfo
        {
            Buffer = uniformBuffer.Buffer,
            Offset = (ByteSize64)0,
            Range = uniformBuffer.Size,
        };
        
        context.Device.UpdateDescriptorSets(
            [
                new VkWriteDescriptorSet
                {
                    DstSet = descriptorSet,
                    DstBinding = 0,
                    DescriptorType = VkDescriptorType.UniformBuffer,
                    DescriptorCount = 1,
                    BufferInfo = &bufferInfo,
                }
            ],
            []);
        
        using var commands = CommandContext.Create(context.Device, context.GraphicsQueueFamily);

        using var frameSync = FrameSync.Create(context.Device,swapchain.Images);


        //var stopwatch = Stopwatch.StartNew();
        //var lastTime = stopwatch.Elapsed.TotalSeconds;

        using var glfwBackend = new GlfwBackend(window, GlfwBackend.ClientApi.Vulkan);

        using var imGuiRenderer = new ImGuiRenderer(context, swapchain.Format);
        
        while (!window.ShouldClose)
        {
            Glfw.PollEvents();
            //var currentTime = stopwatch.Elapsed.TotalSeconds;
            //var deltaTime = (float)(currentTime - lastTime);
            //lastTime = currentTime;
            
            //w[1]*= MathF.Sign(1.0f-0.5f- v.Length());
            
            //v[1] += w[1] * deltaTime;

            //Uniforms uniforms = new(v); 
            
            //uniformBuffer.Upload( MemoryMarshal.CreateReadOnlySpan(ref uniforms, 1));
            /*ImGui.NewFrame();
            
            ImGui.Begin("Input Devices & Interaction"u8);

            ImGui.Text("Point Colour"u8);
            
            if (ImGui.Button("Clear Canvas"u8))
            {
                verticesList.Clear();
            }
            
            ImGui.ColorEdit3("Point Colour"u8, ref pointColour);
            ImGui.ColorEdit4("Background Colour"u8, ref clearColour);

            ImGui.End();
            ImGui.Render();
            ImGui.EndFrame();*/
            
            glfwBackend.NewFrame();

            ImGui.NewFrame();

            ImGui.ShowDemoWindow();

            ImGui.Render();
            imGuiRenderer.EnsureTextures();
            foreach (var tex in ImGui.GetPlatformIO().Textures)
            {
                Console.WriteLine(tex.Status);
            }
            
            imGuiRenderer.CreatePipeline(swapchain.Format);

            imGuiRenderer.Render(ImGui.GetDrawData(), commands.Buffer);
            var drawData = ImGui.GetDrawData();
            
            

            Console.WriteLine(
                $"Verts: {drawData.TotalVtxCount}");

            Console.WriteLine(
                $"Indices: {drawData.TotalIdxCount}");

           /* foreach (var drawList in drawData.CmdLists)
            {
                foreach (var cmd in drawList.CmdBuffer)
                {
                    Console.WriteLine(
                        $"Elems: {cmd.ElemCount}");

                    Console.WriteLine(
                        $"Tex: {cmd.GetTexID()}");

                    Console.WriteLine(
                        $"{cmd.ClipRect.X}, {cmd.ClipRect.Y}, {cmd.ClipRect.Z}, {cmd.ClipRect.W}");
                }
            }*/
            vertexBuffer.Upload( CollectionsMarshal.AsSpan(verticesList));
            
            var imageIndex = frameSync.BeginFrame(swapchain.Handle);
            var image = swapchain.Images[imageIndex];

            commands.Buffer.Reset();
            commands.Buffer.Begin(VkCommandBufferUsageFlags.OneTimeSubmitBit);

            KatsVulkanHelpers.TransitionImage(
                commands.Buffer,
                image,
                swapchain.ColourRange,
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
                ClearValue = new VkClearColorValue { Float32 = clearColour },
            };

            commands.Buffer.BeginRendering(
                new VkRenderingInfo
                {
                    RenderArea = new VkRect2D(swapchain.Extent),
                    LayerCount = 1,
                    ColorAttachmentCount = 1,
                    ColorAttachments = &colorAttachment,
                }
            );
            commands.Buffer.BindPipeline(VkPipelineBindPoint.Graphics, pipeline);
            commands.Buffer.BindDescriptorSets(VkPipelineBindPoint.Graphics, pipelineLayout, 0, [descriptorSet], []);
            commands.Buffer.BindVertexBuffers(0, [vertexBuffer.Buffer], [new ByteSize64(0)]);
            commands.Buffer.Draw(maxPoints, 1, 0, 0);
            commands.Buffer.EndRendering();

            KatsVulkanHelpers.TransitionImage(
                commands.Buffer,
                image,
                swapchain.ColourRange,
                VkImageLayout.ColorAttachmentOptimal,
                VkImageLayout.PresentSrcKHR,
                VkPipelineStageFlags.ColorAttachmentOutputBit,
                VkPipelineStageFlags.BottomOfPipeBit,
                VkAccessFlags.ColorAttachmentWriteBit,
                VkAccessFlags.None
            );

            commands.Buffer.End();

            var signalSemaphore = frameSync.GetRenderFinished(imageIndex);
            context.GraphicsQueue.Submit(
                [frameSync.ImageAvailable],
                [VkPipelineStageFlags.ColorAttachmentOutputBit],
                [commands.Buffer],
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

        context.Device.DestroyPipeline(pipeline, null);
        context.Device.DestroyPipelineLayout(pipelineLayout, null);
    }

    struct Vertex(float3 position, float3 color)
    {
        public float3 Position = position;
        public float3 Color = color;
    }
    
    private static void AddPointQuad(List<Vertex> vertices, Vertex point, float size) {
        var offset = size / 2;
        vertices.AddRange(
        [
            new Vertex(new float3(point.Position.X - offset, point.Position.Y - offset, point.Position.Z), point.Color),
            new Vertex(new float3(point.Position.X + offset, point.Position.Y - offset, point.Position.Z), point.Color),
            new Vertex(new float3(point.Position.X - offset, point.Position.Y + offset, point.Position.Z), point.Color),
            new Vertex(new float3(point.Position.X - offset, point.Position.Y + offset, point.Position.Z), point.Color),
            new Vertex(new float3(point.Position.X + offset, point.Position.Y - offset, point.Position.Z), point.Color),
            new Vertex(new float3(point.Position.X + offset, point.Position.Y + offset, point.Position.Z), point.Color),
        ]);
    }
    
    struct Uniforms(float3 v)
    {
        public float3 V = v;
    }
}