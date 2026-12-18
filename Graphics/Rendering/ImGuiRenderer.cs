using System.Runtime.InteropServices;
using Brutal;
using Brutal.ImGuiApi;
using Brutal.Numerics;
using Brutal.Pointers.Extensions;
using Brutal.SlangApi;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using CommunityToolkit.HighPerformance;
using KatRender.Core;
using KatRender.Graphics.Buffers;
using KatRender.Graphics.Shaders;
using KatRender.Graphics.Vulkan;

namespace KatRender.Graphics.Rendering;

public class ImGuiRenderer : IDisposable
{
    private GraphicsContext _context;
    private GpuBuffer _vertexBuffer;
    private GpuBuffer _indexBuffer;

    private VkPipeline _pipeline;
    private VkPipelineLayout _pipelineLayout;
    private readonly DescriptorPoolEx _descriptorPool;
    private readonly DescriptorSetLayoutEx _descriptorSetLayout;
    private int _vertexCapacity = 10_000;
    private int _indexCapacity = 20_000;
    
     public ImGuiRenderer(GraphicsContext context, VkFormat colourFormat)
     {
         _context = context;
         _vertexBuffer = GpuBuffer.CreateDynamicVertexBuffer<ImDrawVert>(context.Allocator, _vertexCapacity);
         _indexBuffer = GpuBuffer.CreateDynamicIndexBuffer<ushort>(context.Allocator, _indexCapacity);
         _descriptorSetLayout = context.Device.CreateDescriptorSetLayout(new DescriptorSetLayoutEx.CreateInfo
             { Bindings = [new VkDescriptorSetLayoutBinding
                     {
                         Binding = 0,
                         DescriptorType = VkDescriptorType.CombinedImageSampler,
                         DescriptorCount = 1,
                         StageFlags = VkShaderStageFlags.FragmentBit
                     }
                 ]
             },
             null
         );
         _descriptorPool = context.Device.CreateDescriptorPool(new DescriptorPoolEx.CreateInfo
             {
                 Flags = VkDescriptorPoolCreateFlags.FreeDescriptorSetBit,

                 MaxSets = 16,
                 PoolSizes =
                 [
                     new VkDescriptorPoolSize
                     {
                         Type = VkDescriptorType.CombinedImageSampler,
                         DescriptorCount = 16
                     }
                 ]
             },
             null
         );
         
         

         CreatePipeline(colourFormat);
     }

     private unsafe void CreatePipeline(VkFormat colourFormat)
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
         

         
         
         _pipelineLayout = _context.Device.CreatePipelineLayout(
             [_descriptorSetLayout],
             [pushConstants],
             null
         );
         var shaderName = "main"u8;

         var shaderSource = "Shaders/ImGui.slang"u8;
         // ShaderStages owns the modules and destroys them on Dispose.
         using var shaderStages = new ShaderStages(
             _context.Device,
             [
                 Presets.ShaderStage.Vertex(
                     SlangShaderCompiler.Compile(
                         _context.Device,
                         shaderSource,
                         "vertexMain"u8,
                         Stage.Vertex
                     )
                 ),
                 Presets.ShaderStage.Fragment(
                     SlangShaderCompiler.Compile(
                         _context.Device,
                         shaderSource,
                         "fragmentMain"u8,
                         Stage.Fragment
                     )
                 ),
             ],
             null
         );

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
                 Stages = shaderStages,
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
     public class ImGuiTexture
     {
         public required GpuTexture Texture { get; init; }
         public required VkDescriptorSet DescriptorSet { get; init; }
     }
     private sealed class PendingTextureDeletion
     {
         public required ImGuiTexture Texture { get; init; }
         public required GCHandle Handle { get; init; }
     }

     private readonly List<PendingTextureDeletion> _pendingTextureDeletions = [];
     private static ImGuiTexture GetBackendTexture(ImTextureDataPtr tex)
     {
         if (tex.BackendUserData == 0)
             throw new InvalidOperationException("Texture has no backend data.");

         var handle = GCHandle.FromIntPtr(tex.BackendUserData);

         return (ImGuiTexture)handle.Target!;
     }
     private void UpdateImGuiTexture(GraphicsContext context, ImTextureDataPtr tex)
     {
         var backendTexture = GetBackendTexture(tex);

         backendTexture.Texture.UpdateRgba8Region(context, tex);

         tex.SetStatus(ImTextureStatus.OK);
     }
     
     
     private void DestroyImGuiTexture(ImTextureDataPtr tex)
     {
         if (tex.BackendUserData == 0)
             return;

         var handle = GCHandle.FromIntPtr(tex.BackendUserData);
         var backendTexture = (ImGuiTexture)handle.Target!;

         _pendingTextureDeletions.Add(new PendingTextureDeletion
         {
             Texture = backendTexture,
             Handle = handle,
             
         });

         tex.BackendUserData = 0;
         tex.SetTexID(ImTextureID.Invalid);
         tex.SetStatus(ImTextureStatus.Destroyed);
     }
     private void ReleaseTexture(ImGuiTexture texture, GCHandle handle)
     {
         _context.Device.FreeDescriptorSets(_descriptorPool, [texture.DescriptorSet]);

         texture.Texture.Dispose();
         handle.Free();
     }
     public void ProcessCompletedSubmissions()
     {
         for (var i = _pendingTextureDeletions.Count - 1; i >= 0; i--)
         {
             var pending = _pendingTextureDeletions[i];
             
             ReleaseTexture(pending.Texture, pending.Handle);

             _pendingTextureDeletions.RemoveAt(i);
         }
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

                 case ImTextureStatus.WantUpdates:
                     UpdateImGuiTexture(_context, tex);
                     break;

                 case ImTextureStatus.WantDestroy:
                     DestroyImGuiTexture(tex);
                     break;
                 case ImTextureStatus.OK:
                     break;
                 case ImTextureStatus.Destroyed:
                     break;
                 default:
                     throw new ArgumentOutOfRangeException();
             }
         }
     }
     
     public VkDescriptorSet RegisterTexture(GpuTexture texture)
     {
         return CreateImGuiDescriptorSet(_context, texture);
     }

     public void UnregisterTexture(VkDescriptorSet descriptorSet)
     {
         _context.Device.FreeDescriptorSets(
             _descriptorPool,
             [descriptorSet]);
     }

     private unsafe VkDescriptorSet CreateImGuiDescriptorSet(GraphicsContext context, GpuTexture texture)
    {
        var descriptorSet = context.Device.AllocateDescriptorSet(_descriptorPool, _descriptorSetLayout);
        
        var imageInfo = new VkDescriptorImageInfo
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
                    DescriptorType = VkDescriptorType.CombinedImageSampler,

                    ImageInfo = &imageInfo
                }
            ],
            []);
        

        return descriptorSet;
    }
     
     private void UploadImGuiTexture(GraphicsContext context, ImTextureDataPtr tex)
     {
         if (tex.BackendUserData != 0)
             throw new InvalidOperationException("Texture already has backend data.");
         
         var texture = GpuTexture.CreateRgba8Texture(
                 context,
                 tex.GetPixels(),
                 tex.Width,
                 tex.Height,
                 tex.GetSizeInBytes()
                 );

         var descriptorSet  = CreateImGuiDescriptorSet(context, texture);
         
         var backendTexture = new ImGuiTexture
         {
             Texture = texture,
             DescriptorSet = descriptorSet
         };
         var handle = GCHandle.Alloc(backendTexture);

         tex.BackendUserData = GCHandle.ToIntPtr(handle);
         
         tex.SetTexID(new ImTextureID(descriptorSet.VkHandle));

         tex.SetStatus(ImTextureStatus.OK);

     }
     
    public void UploadDrawData(ImDrawDataPtr drawData)
    {
        if (drawData.TotalVtxCount == 0)
            return;

        if (drawData.TotalVtxCount > _vertexCapacity)
        {
            _vertexCapacity = Math.Max(_vertexCapacity * 2, drawData.TotalVtxCount);

            _vertexBuffer.Dispose();
            _vertexBuffer = GpuBuffer.CreateDynamicVertexBuffer<ImDrawVert>(_context.Allocator, _vertexCapacity);
        }

        if (drawData.TotalIdxCount > _indexCapacity)
        {
            _indexCapacity = Math.Max(_indexCapacity * 2, drawData.TotalIdxCount);

            _indexBuffer.Dispose();
            _indexBuffer = GpuBuffer.CreateDynamicIndexBuffer<ushort>(_context.Allocator, _indexCapacity);
        }
        Span<ImDrawVert> vertices = new ImDrawVert[drawData.TotalVtxCount];

        Span<ushort> indices = new ushort[drawData.TotalIdxCount];

        var vertexOffset = 0;
        var indexOffset = 0;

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

     public void Render(ImDrawDataPtr drawData, CommandBuffer commandBuffer, float2 framebufferSize)
       {
           if (drawData.TotalVtxCount == 0)
               return;
           if (_pipeline.IsNull())
               throw new Exception("ImGui pipeline was never created.");
           if (_pipelineLayout.IsNull())
               throw new Exception("ImGui pipeline layout was never created.");
           UploadDrawData(drawData);

           commandBuffer.BindPipeline(VkPipelineBindPoint.Graphics, _pipeline);

           commandBuffer.BindVertexBuffers(0, [_vertexBuffer.Buffer], [ByteSize.Zero]);
            
           commandBuffer.BindIndexBuffer(_indexBuffer.Buffer,ByteSize.Zero, VkIndexType.UInt16);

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
           var clipScale = new float2(framebufferSize.X / drawData.DisplaySize.X, framebufferSize.Y / drawData.DisplaySize.Y);

           foreach (var drawList in drawData.CmdLists)
           {
               foreach (var cmd in drawList.CmdBuffer)
               {
                   var clipMinX = (cmd.ClipRect.X - drawData.DisplayPos.X) * clipScale.X;

                   var clipMinY = (cmd.ClipRect.Y - drawData.DisplayPos.Y) * clipScale.Y;

                   var clipMaxX = (cmd.ClipRect.Z - drawData.DisplayPos.X) * clipScale.X;

                   var clipMaxY = (cmd.ClipRect.W - drawData.DisplayPos.Y) * clipScale.Y;
                   
                   // Clamp to the actual framebuffer dimensions.
                   clipMinX = Math.Clamp(clipMinX, 0f, framebufferSize.X);
                   clipMinY = Math.Clamp(clipMinY, 0f, framebufferSize.Y);
                   clipMaxX = Math.Clamp(clipMaxX, 0f, framebufferSize.X);
                   clipMaxY = Math.Clamp(clipMaxY, 0f, framebufferSize.Y);

                    // Nothing visible after clipping.
                   if (clipMaxX <= clipMinX || clipMaxY <= clipMinY)
                       continue;
                   
                   // Convert to pixel boundaries.
                   int minX = (int)MathF.Floor(clipMinX);
                   int minY = (int)MathF.Floor(clipMinY);
                   int maxX = (int)MathF.Ceiling(clipMaxX);
                   int maxY = (int)MathF.Ceiling(clipMaxY);
                   
                   Span<VkRect2D> scissor =
                   [
                       new()
                       {
                           Offset = new VkOffset2D
                           {
                               X = minX,
                               Y = minY
                           },

                           Extent = new VkExtent2D
                           {
                               Width  = maxX - minX,
                               Height = maxY - minY
                           }
                       }
                   ];

                   commandBuffer.SetScissor(0, scissor);
                   var descriptorSet = new VkDescriptorSet(cmd.GetTexID());

                   commandBuffer.BindDescriptorSets(VkPipelineBindPoint.Graphics, _pipelineLayout, 0, [descriptorSet], []);
                   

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
        _context.Device.WaitIdle();
        
        // Release textures awaiting deferred destruction.
        ProcessCompletedSubmissions();

        // Release textures still registered with ImGui.
        foreach (var tex in ImGui.GetPlatformIO().Textures)
        {
            if (tex.BackendUserData == 0)
                continue;

            var handle = GCHandle.FromIntPtr(tex.BackendUserData);
            var texture = (ImGuiTexture)handle.Target!;

            ReleaseTexture(texture, handle);

            tex.BackendUserData = 0;
            tex.SetTexID(ImTextureID.Invalid);
            tex.SetStatus(ImTextureStatus.Destroyed);
        }


        _pendingTextureDeletions.Clear();
        
        _context.Device.DestroyPipeline(_pipeline, null);
        _context.Device.DestroyPipelineLayout(_pipelineLayout, null);
        _vertexBuffer.Dispose();
        _indexBuffer.Dispose();
        _descriptorPool.Dispose();
        _descriptorSetLayout.Dispose();
        
    }
}