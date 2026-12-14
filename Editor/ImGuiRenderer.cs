using Brutal;
using Brutal.ImGuiApi;
using Brutal.ImGuiApi.Backends;
using Brutal.Pointers.Extensions;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using CommunityToolkit.HighPerformance;
using KatRender.Core;
using KatRender.Graphics.Buffers;
using KatRender.Graphics.Vulkan;

namespace KatRender.Editor;

public class ImGuiRenderer : IDisposable
{
    private GraphicsContext _context;
    private GpuBuffer _vertexBuffer;
    private GpuBuffer _indexBuffer;

    private VkPipeline _pipeline;
    private VkPipelineLayout _pipelineLayout;
    private readonly DescriptorPoolEx _descriptorPool;
    private readonly DescriptorSetLayoutEx _descriptorSetLayout;

    private GpuTexture? _fontTexture;
    private VkDescriptorSet _fontDescriptorSet;

     public ImGuiRenderer(GraphicsContext context, VkFormat colourFormat)
     {
         _context = context;
         _vertexBuffer = GpuBuffer.CreateDynamicVertexBuffer<ImDrawVert>(context.Allocator, 10_000);
         _indexBuffer = GpuBuffer.CreateDynamicIndexBuffer<ushort>(context.Allocator, 20_000);
         _descriptorSetLayout = context.Device.CreateDescriptorSetLayout(
             new DescriptorSetLayoutEx.CreateInfo
             {
                 Bindings =
                 [
                     new VkDescriptorSetLayoutBinding
                     {
                         Binding = 0,
                         DescriptorType =
                             VkDescriptorType.CombinedImageSampler,

                         DescriptorCount = 1,

                         StageFlags =
                             VkShaderStageFlags.FragmentBit
                     }
                 ]
             },
             null
         );
         _descriptorPool = context.Device.CreateDescriptorPool(
             new DescriptorPoolEx.CreateInfo
             {
                 Flags =
                     VkDescriptorPoolCreateFlags.FreeDescriptorSetBit,

                 MaxSets = 16,

                 PoolSizes =
                 [
                     new VkDescriptorPoolSize
                     {
                         Type =
                             VkDescriptorType.CombinedImageSampler,

                         DescriptorCount = 16
                     }
                 ]
             },
             null
         );
         
         

         CreatePipeline(colourFormat);
         EnsureTextures();
     }
     private unsafe void CreateShaderModules(out VkShaderModule vert, out VkShaderModule frag)
     {
         // Create the shader modules
         fixed (uint* vertSourcePtr = ShaderSource.Vert)
             vert = _context.Device.CreateShaderModule(
                 new VkShaderModuleCreateInfo { CodeSize = ByteSize.Of(ShaderSource.Vert), Code = (int*)vertSourcePtr },
                 null
             );

         fixed (uint* fragSourcePtr = ShaderSource.Frag)
             frag = _context.Device.CreateShaderModule(
                 new VkShaderModuleCreateInfo { CodeSize = ByteSize.Of(ShaderSource.Frag), Code = (int*)fragSourcePtr },
                 null
             );
     }

     public unsafe void CreatePipeline(VkFormat colourFormat)
     {
         var renderingInfo = new VkPipelineRenderingCreateInfo
         {
             ColorAttachmentCount = 1,
             ColorAttachmentFormats = &colourFormat
         };
         
         var pushConstants =
             new VkPushConstantRange
             {
                 StageFlags =
                     VkShaderStageFlags.VertexBit,

                 Offset = ByteSize.Zero,

                 Size = ByteSize.Of<float>(4)
             };
         

         CreateShaderModules(out var shaderModuleVert, out var shaderModuleFrag);
         
         _pipelineLayout = _context.Device.CreatePipelineLayout(
             [_descriptorSetLayout],
             [pushConstants],
             null
         );
         var shaderName = "main"u8;

        Span<VkPipelineShaderStageCreateInfo> stages =
        [
            new()
            {
                Stage = VkShaderStageFlags.VertexBit,
                Module = shaderModuleVert,
                Name = shaderName.AsPointer(),
            },
            new()
            {
                Stage = VkShaderStageFlags.FragmentBit,
                Module = shaderModuleFrag,
                Name = shaderName.AsPointer(),
            },
        ];

        var bindingDesc = new VkVertexInputBindingDescription
        {
            Stride = ByteSize.Of<ImDrawVert>(),
            InputRate = VkVertexInputRate.Vertex,
        };

        Span<VkVertexInputAttributeDescription> attributeDesc =
        [
            new()
            {
                Location = 0,
                Binding = bindingDesc.Binding,
                Format = VkFormat.R32G32SFloat,
                Offset = ByteSize.OffsetOf<ImDrawVert>(nameof(ImDrawVert.pos)),
            },
            new()
            {
                Location = 1,
                Binding = bindingDesc.Binding,
                Format = VkFormat.R32G32SFloat,
                Offset = ByteSize.OffsetOf<ImDrawVert>(nameof(ImDrawVert.uv)),
            },
            new()
            {
                Location = 2,
                Binding = bindingDesc.Binding,
                Format = VkFormat.R8G8B8A8UNorm,
                Offset = ByteSize.OffsetOf<ImDrawVert>(nameof(ImDrawVert.col)),
            },
        ];

        var vertexInfo = new VkPipelineVertexInputStateCreateInfo
        {
            VertexBindingDescriptionCount = 1,
            VertexBindingDescriptions = &bindingDesc,
            VertexAttributeDescriptionCount = 3,
            VertexAttributeDescriptions = attributeDesc.AsPointer(),
        };

        var inputAssemblyStateCreateInfo = new VkPipelineInputAssemblyStateCreateInfo
        {
            Topology = VkPrimitiveTopology.TriangleList,
        };

        var viewportInfo = new VkPipelineViewportStateCreateInfo { ViewportCount = 1, ScissorCount = 1 };

        var rasterInfo = new VkPipelineRasterizationStateCreateInfo
        {
            PolygonMode = VkPolygonMode.Fill,
            CullMode = VkCullModeFlags.None,
            FrontFace = VkFrontFace.CounterClockwise,
            LineWidth = 1.0f,
        };
        
        var multisampleInfo = new VkPipelineMultisampleStateCreateInfo { RasterizationSamples = VkSampleCountFlags._1Bit };
        
        var colorAttachment = new VkPipelineColorBlendAttachmentState
        {
            BlendEnable = true,
            SrcColorBlendFactor = VkBlendFactor.SrcAlpha,
            DstColorBlendFactor = VkBlendFactor.OneMinusSrcAlpha,
            ColorBlendOp = VkBlendOp.Add,
            SrcAlphaBlendFactor = VkBlendFactor.One,
            DstAlphaBlendFactor = VkBlendFactor.OneMinusSrcAlpha,
            AlphaBlendOp = VkBlendOp.Add,
            ColorWriteMask =
                VkColorComponentFlags.RBit
                | VkColorComponentFlags.GBit
                | VkColorComponentFlags.BBit
                | VkColorComponentFlags.ABit,
        };

        var depthInfo = new VkPipelineDepthStencilStateCreateInfo();

        var blendInfo = new VkPipelineColorBlendStateCreateInfo { AttachmentCount = 1, Attachments = &colorAttachment };
         Span<VkDynamicState> dynamicStates = [VkDynamicState.Viewport, VkDynamicState.Scissor];

         var dynamicState = new VkPipelineDynamicStateCreateInfo
         {
             DynamicStateCount = dynamicStates.Length,
             DynamicStates = dynamicStates.AsPointer(),
         };
         
         _pipeline = _context.Device.CreateGraphicsPipeline(
             VkPipelineCache.NullHandle,
             new VkGraphicsPipelineCreateInfo
             {
                 Next = &renderingInfo,
                 StageCount = 2,
                 Stages = stages.AsPointer(),
                 VertexInputState = &vertexInfo,
                 InputAssemblyState = &inputAssemblyStateCreateInfo,
                 ViewportState = &viewportInfo,
                 RasterizationState = &rasterInfo,
                 MultisampleState = &multisampleInfo,
                 DepthStencilState = &depthInfo,
                 ColorBlendState = &blendInfo,
                 DynamicState = &dynamicState,
                 Layout = _pipelineLayout,
             },
             null
         );
     }

     public void EnsureTextures()
     {
         var platformIo = ImGui.GetPlatformIO();

         foreach (var tex in platformIo.Textures)
         {
             switch (tex.Status)
             {
                 case ImTextureStatus.WantCreate:
                     UploadImGuiTexture(_context, tex);
                     break;

                 case ImTextureStatus.WantDestroy:
                     // later
                     break;

                 case ImTextureStatus.WantUpdates:
                     // later
                     break;
             }
         }
     }

     private unsafe VkDescriptorSet CreateImGuiDescriptorSet(GraphicsContext context, GpuTexture texture)
    {
        var descriptorSet = context.Device.AllocateDescriptorSet(_descriptorPool, _descriptorSetLayout);

        
        
        var imageInfo =
            new VkDescriptorImageInfo
            {
                Sampler = texture.Sampler,
                ImageView = texture.View,
                ImageLayout =
                    VkImageLayout.ShaderReadOnlyOptimal
            };

        context.Device.UpdateDescriptorSets(
            [
                new VkWriteDescriptorSet
                {
                    DstSet = descriptorSet,
                    DescriptorCount = 1,
                    DescriptorType =
                        VkDescriptorType.CombinedImageSampler,

                    ImageInfo = &imageInfo
                }
            ],
            []);
        

        return descriptorSet;
    }
     
     private void UploadImGuiTexture(GraphicsContext context, ImTextureDataPtr tex)
     {
         _fontTexture = GpuTexture.CreateRgba8Texture(
                 context,
                 tex.GetPixels(),
                 tex.Width,
                 tex.Height,
                 tex.GetSizeInBytes()
                 );

         _fontDescriptorSet = CreateImGuiDescriptorSet(context, _fontTexture);

         tex.SetTexID(new ImTextureID(_fontDescriptorSet.VkHandle));

         tex.SetStatus(ImTextureStatus.OK);

     }
     
    public void UploadDrawData(ImDrawDataPtr drawData)
    {
        if (drawData.TotalVtxCount == 0)
            return;

        Span<ImDrawVert> vertices = new ImDrawVert[drawData.TotalVtxCount];

        Span<ushort> indices = new ushort[drawData.TotalIdxCount];

        int vertexOffset = 0;
        int indexOffset = 0;

        foreach (var drawList in drawData.CmdLists)
        {
            drawList.VtxBuffer.Span.CopyTo(
                vertices.Slice(
                    vertexOffset,
                    drawList.VtxBuffer.Count));

            drawList.IdxBuffer.Span.CopyTo(
                indices.Slice(
                    indexOffset,
                    drawList.IdxBuffer.Count));

            vertexOffset += drawList.VtxBuffer.Count;
            indexOffset += drawList.IdxBuffer.Count;
        }

        _vertexBuffer.Upload(vertices);
        _indexBuffer.Upload(indices);
    }

     public void Render(ImDrawDataPtr drawData, CommandBuffer commandBuffer)
       {
           if (drawData.TotalVtxCount == 0)
               return;
           if (_pipeline.IsNull())
               throw new Exception("ImGui pipeline was never created.");
           if (_pipelineLayout.IsNull())
               throw new Exception("ImGui pipeline layout was never created.");
           
           Console.WriteLine(
               $"DisplaySize: {drawData.DisplaySize}");
           
           Console.WriteLine(
               $"DisplayPos: {drawData.DisplayPos}");
           Span<float> scale =
           [
               2.0f / drawData.DisplaySize.X,
               2.0f / drawData.DisplaySize.Y
           ];

           Span<float> translate =
           [
               -1.0f - drawData.DisplayPos.X * scale[0],
               -1.0f - drawData.DisplayPos.Y * scale[1]
           ];

           UploadDrawData(drawData);

           commandBuffer.BindPipeline(VkPipelineBindPoint.Graphics, _pipeline);

           commandBuffer.BindVertexBuffers(0, [_vertexBuffer.Buffer], [ByteSize.Zero]);

           commandBuffer.BindIndexBuffer(_indexBuffer.Buffer,ByteSize.Zero, VkIndexType.UInt16);
           var framebufferSize = drawData.DisplaySize * drawData.FramebufferScale;
           commandBuffer.SetViewport(
               0,
               [
                   new VkViewport
                   {
                       Width = framebufferSize.X,
                       Height = framebufferSize.Y,
                       MinDepth = 0,
                       MaxDepth = 1
                   }
               ]
               );
           commandBuffer.PushConstants(
               _pipelineLayout,
               VkShaderStageFlags.VertexBit,
               0,
               scale.Cast<float, byte>());
           
           commandBuffer.PushConstants(
               _pipelineLayout,
               VkShaderStageFlags.VertexBit,
               sizeof(float) * 2,
               translate.Cast<float, byte>());
           

           int globalIndexOffset = 0;
           int globalVertexOffset = 0;

           foreach (var drawList in drawData.CmdLists)
           {
               foreach (var cmd in drawList.CmdBuffer)
               {
                   Span<VkRect2D> scissor =
                   [
                       new()
                       {
                           Offset = new VkOffset2D
                           {
                               X = (int)cmd.ClipRect.X,
                               Y = (int)cmd.ClipRect.Y
                           },

                           Extent = new VkExtent2D
                           {
                               Width  = (int)(cmd.ClipRect.Z - cmd.ClipRect.X),
                               Height = (int)(cmd.ClipRect.W - cmd.ClipRect.Y)
                           }
                       }
                   ];

                   commandBuffer.SetScissor(0, scissor);
                   var descriptorSet = new VkDescriptorSet(cmd.GetTexID());

                   commandBuffer.BindDescriptorSets(VkPipelineBindPoint.Graphics, _pipelineLayout, 0, [descriptorSet],
                       []);
                   
                   Console.WriteLine(
                       $"TexID: {cmd.GetTexID()}");

                   commandBuffer.DrawIndexed(
                       (int)cmd.ElemCount,
                       1,
                       globalIndexOffset + (int)cmd.IdxOffset,
                       globalVertexOffset + (int)cmd.VtxOffset,
                       0);
               }

               globalIndexOffset += drawList.IdxBuffer.Count;
               globalVertexOffset += drawList.VtxBuffer.Count;
           }
       }

    public void Dispose()
    {
        _fontTexture?.Dispose();
        _vertexBuffer.Dispose();
        _indexBuffer.Dispose();
        
        
    }
}

static class ShaderSource
    {
        /*
        #version 450 core
        layout(location = 0) in vec2 aPos;
        layout(location = 1) in vec2 aUV;
        layout(location = 2) in vec4 aColor;
        layout(push_constant) uniform uPushConstant { vec2 uScale; vec2 uTranslate; } pc;

        out gl_PerVertex { vec4 gl_Position; };
        layout(location = 0) out struct { vec4 Color; vec2 UV; } Out;

        void main()
        {
            Out.Color = aColor;
            Out.UV = aUV;
            gl_Position = vec4(aPos * pc.uScale + pc.uTranslate, 0, 1);
        }
        */

        // csharpier-ignore
        public static readonly uint[] Vert =
        [
            0x07230203,0x00010000,0x00080001,0x0000002e,0x00000000,0x00020011,0x00000001,0x0006000b,
            0x00000001,0x4c534c47,0x6474732e,0x3035342e,0x00000000,0x0003000e,0x00000000,0x00000001,
            0x000a000f,0x00000000,0x00000004,0x6e69616d,0x00000000,0x0000000b,0x0000000f,0x00000015,
            0x0000001b,0x0000001c,0x00030003,0x00000002,0x000001c2,0x00040005,0x00000004,0x6e69616d,
            0x00000000,0x00030005,0x00000009,0x00000000,0x00050006,0x00000009,0x00000000,0x6f6c6f43,
            0x00000072,0x00040006,0x00000009,0x00000001,0x00005655,0x00030005,0x0000000b,0x0074754f,
            0x00040005,0x0000000f,0x6c6f4361,0x0000726f,0x00030005,0x00000015,0x00565561,0x00060005,
            0x00000019,0x505f6c67,0x65567265,0x78657472,0x00000000,0x00060006,0x00000019,0x00000000,
            0x505f6c67,0x7469736f,0x006e6f69,0x00030005,0x0000001b,0x00000000,0x00040005,0x0000001c,
            0x736f5061,0x00000000,0x00060005,0x0000001e,0x73755075,0x6e6f4368,0x6e617473,0x00000074,
            0x00050006,0x0000001e,0x00000000,0x61635375,0x0000656c,0x00060006,0x0000001e,0x00000001,
            0x61725475,0x616c736e,0x00006574,0x00030005,0x00000020,0x00006370,0x00040047,0x0000000b,
            0x0000001e,0x00000000,0x00040047,0x0000000f,0x0000001e,0x00000002,0x00040047,0x00000015,
            0x0000001e,0x00000001,0x00050048,0x00000019,0x00000000,0x0000000b,0x00000000,0x00030047,
            0x00000019,0x00000002,0x00040047,0x0000001c,0x0000001e,0x00000000,0x00050048,0x0000001e,
            0x00000000,0x00000023,0x00000000,0x00050048,0x0000001e,0x00000001,0x00000023,0x00000008,
            0x00030047,0x0000001e,0x00000002,0x00020013,0x00000002,0x00030021,0x00000003,0x00000002,
            0x00030016,0x00000006,0x00000020,0x00040017,0x00000007,0x00000006,0x00000004,0x00040017,
            0x00000008,0x00000006,0x00000002,0x0004001e,0x00000009,0x00000007,0x00000008,0x00040020,
            0x0000000a,0x00000003,0x00000009,0x0004003b,0x0000000a,0x0000000b,0x00000003,0x00040015,
            0x0000000c,0x00000020,0x00000001,0x0004002b,0x0000000c,0x0000000d,0x00000000,0x00040020,
            0x0000000e,0x00000001,0x00000007,0x0004003b,0x0000000e,0x0000000f,0x00000001,0x00040020,
            0x00000011,0x00000003,0x00000007,0x0004002b,0x0000000c,0x00000013,0x00000001,0x00040020,
            0x00000014,0x00000001,0x00000008,0x0004003b,0x00000014,0x00000015,0x00000001,0x00040020,
            0x00000017,0x00000003,0x00000008,0x0003001e,0x00000019,0x00000007,0x00040020,0x0000001a,
            0x00000003,0x00000019,0x0004003b,0x0000001a,0x0000001b,0x00000003,0x0004003b,0x00000014,
            0x0000001c,0x00000001,0x0004001e,0x0000001e,0x00000008,0x00000008,0x00040020,0x0000001f,
            0x00000009,0x0000001e,0x0004003b,0x0000001f,0x00000020,0x00000009,0x00040020,0x00000021,
            0x00000009,0x00000008,0x0004002b,0x00000006,0x00000028,0x00000000,0x0004002b,0x00000006,
            0x00000029,0x3f800000,0x00050036,0x00000002,0x00000004,0x00000000,0x00000003,0x000200f8,
            0x00000005,0x0004003d,0x00000007,0x00000010,0x0000000f,0x00050041,0x00000011,0x00000012,
            0x0000000b,0x0000000d,0x0003003e,0x00000012,0x00000010,0x0004003d,0x00000008,0x00000016,
            0x00000015,0x00050041,0x00000017,0x00000018,0x0000000b,0x00000013,0x0003003e,0x00000018,
            0x00000016,0x0004003d,0x00000008,0x0000001d,0x0000001c,0x00050041,0x00000021,0x00000022,
            0x00000020,0x0000000d,0x0004003d,0x00000008,0x00000023,0x00000022,0x00050085,0x00000008,
            0x00000024,0x0000001d,0x00000023,0x00050041,0x00000021,0x00000025,0x00000020,0x00000013,
            0x0004003d,0x00000008,0x00000026,0x00000025,0x00050081,0x00000008,0x00000027,0x00000024,
            0x00000026,0x00050051,0x00000006,0x0000002a,0x00000027,0x00000000,0x00050051,0x00000006,
            0x0000002b,0x00000027,0x00000001,0x00070050,0x00000007,0x0000002c,0x0000002a,0x0000002b,
            0x00000028,0x00000029,0x00050041,0x00000011,0x0000002d,0x0000001b,0x0000000d,0x0003003e,
            0x0000002d,0x0000002c,0x000100fd,0x00010038
        ];

        /*
        #version 450 core
        layout(location = 0) out vec4 fColor;
        layout(set=0, binding=0) uniform sampler2D sTexture;
        layout(location = 0) in struct { vec4 Color; vec2 UV; } In;
        void main()
        {
            fColor = In.Color * texture(sTexture, In.UV.st);
        }
        */

        // csharpier-ignore
        public static readonly uint[] Frag =
        [
            0x07230203,0x00010000,0x00080001,0x0000001e,0x00000000,0x00020011,0x00000001,0x0006000b,
            0x00000001,0x4c534c47,0x6474732e,0x3035342e,0x00000000,0x0003000e,0x00000000,0x00000001,
            0x0007000f,0x00000004,0x00000004,0x6e69616d,0x00000000,0x00000009,0x0000000d,0x00030010,
            0x00000004,0x00000007,0x00030003,0x00000002,0x000001c2,0x00040005,0x00000004,0x6e69616d,
            0x00000000,0x00040005,0x00000009,0x6c6f4366,0x0000726f,0x00030005,0x0000000b,0x00000000,
            0x00050006,0x0000000b,0x00000000,0x6f6c6f43,0x00000072,0x00040006,0x0000000b,0x00000001,
            0x00005655,0x00030005,0x0000000d,0x00006e49,0x00050005,0x00000016,0x78655473,0x65727574,
            0x00000000,0x00040047,0x00000009,0x0000001e,0x00000000,0x00040047,0x0000000d,0x0000001e,
            0x00000000,0x00040047,0x00000016,0x00000022,0x00000000,0x00040047,0x00000016,0x00000021,
            0x00000000,0x00020013,0x00000002,0x00030021,0x00000003,0x00000002,0x00030016,0x00000006,
            0x00000020,0x00040017,0x00000007,0x00000006,0x00000004,0x00040020,0x00000008,0x00000003,
            0x00000007,0x0004003b,0x00000008,0x00000009,0x00000003,0x00040017,0x0000000a,0x00000006,
            0x00000002,0x0004001e,0x0000000b,0x00000007,0x0000000a,0x00040020,0x0000000c,0x00000001,
            0x0000000b,0x0004003b,0x0000000c,0x0000000d,0x00000001,0x00040015,0x0000000e,0x00000020,
            0x00000001,0x0004002b,0x0000000e,0x0000000f,0x00000000,0x00040020,0x00000010,0x00000001,
            0x00000007,0x00090019,0x00000013,0x00000006,0x00000001,0x00000000,0x00000000,0x00000000,
            0x00000001,0x00000000,0x0003001b,0x00000014,0x00000013,0x00040020,0x00000015,0x00000000,
            0x00000014,0x0004003b,0x00000015,0x00000016,0x00000000,0x0004002b,0x0000000e,0x00000018,
            0x00000001,0x00040020,0x00000019,0x00000001,0x0000000a,0x00050036,0x00000002,0x00000004,
            0x00000000,0x00000003,0x000200f8,0x00000005,0x00050041,0x00000010,0x00000011,0x0000000d,
            0x0000000f,0x0004003d,0x00000007,0x00000012,0x00000011,0x0004003d,0x00000014,0x00000017,
            0x00000016,0x00050041,0x00000019,0x0000001a,0x0000000d,0x00000018,0x0004003d,0x0000000a,
            0x0000001b,0x0000001a,0x00050057,0x00000007,0x0000001c,0x00000017,0x0000001b,0x00050085,
            0x00000007,0x0000001d,0x00000012,0x0000001c,0x0003003e,0x00000009,0x0000001d,0x000100fd,
            0x00010038
        ];
    }