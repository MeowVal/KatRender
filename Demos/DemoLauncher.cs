using System.Diagnostics;
using Brutal.GlfwApi;
using Brutal.ImGuiApi;
using Brutal.ImGuiApi.Backends;
using Brutal.Numerics;
using Brutal.Pointers.Extensions;
using Brutal.TextureApi;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using KatRender.Core;
using KatRender.Graphics.Rendering;
using KatRender.Graphics.Vulkan;
namespace KatRender.Demos;

public sealed class DemoLauncher
{
    private enum LauncherState
    {
        Splash,
        Menu
    }

    private readonly Dictionary<string, Func<IDemo>> _demos;

    public DemoLauncher(Dictionary<string, Func<IDemo>> demos)
    {
        _demos = demos;
    }
    private static unsafe GpuTexture LoadLogo(GraphicsContext context, string path, out float2 size)
    {
        var image = TextureLoader.LoadFromFile(path);

        try
        {
            if (image.Format != TextureFormat.R8G8B8A8_UNorm)
                throw new NotSupportedException(
                    $"Unsupported logo format: {image.Format}");

            size = new float2(image.Extent.X, image.Extent.Y);

            return GpuTexture.CreateRgba8Texture(
                context,
                image.Data.AsPointer(),
                image.Extent.X,
                image.Extent.Y,
                image.Data.Length);
        }
        finally
        {
            TextureLoader.Unload(image);
        }
    }
    public unsafe IDemo? Run()
    {
        Glfw.WindowHint(GlfwWindowHint.ClientApi, Glfw.Constants.GLFW_NO_API);

        Glfw.WindowHint(GlfwWindowHint.Resizable, Glfw.Constants.GLFW_FALSE);

        using var window = Glfw.CreateWindow(new GlfwWindow.CreateInfo
            {
                Title = "KatRender Launcher",
                Size = new int2(600, 400)
            });

        window.OnKey += (handle, key, _, _, _) =>
        {
            if (key == GlfwKey.Escape)
                handle.ShouldClose = true;
        };

        var io = ImGui.GetIO();
        io.IniFilename = null;
        io.BackendFlags |= ImGuiBackendFlags.RendererHasTextures;

        using var context = GraphicsContext.Create(window);

        using var swapchain = Swapchain.Create(context.PhysicalDevice, context.Device, context.Surface, window);

        using var commands = CommandContext.Create(context.Device, context.GraphicsQueueFamily);

        using var frameSync = FrameSync.Create(context.Device, swapchain.Images);

        using var glfwBackend = new GlfwBackend(window, GlfwBackend.ClientApi.Vulkan);

        using var imGuiRenderer = new ImGuiRenderer(context, swapchain.Format);

        var state = LauncherState.Splash;
        var stopwatch = Stopwatch.StartNew();

        string? selectedDemo = null;
        
        var logoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Logos", "LOGO_BRUTAL_WHT.png"); // Replace with the actual filename.

        using var logoTexture = LoadLogo(context, logoPath, out var logoSize);

        var logoDescriptorSet = imGuiRenderer.RegisterTexture(logoTexture);

        while (!window.ShouldClose && selectedDemo == null)
        {
            Glfw.PollEvents();

            glfwBackend.NewFrame();
            ImGui.NewFrame();

            switch (state)
            {
                case LauncherState.Splash:
                    DrawSplash(logoDescriptorSet, new float2(256*2f, 256));

                    if (stopwatch.Elapsed.TotalSeconds >= 1.5)
                        state = LauncherState.Menu;

                    break;

                case LauncherState.Menu:
                    selectedDemo = DrawMenu();
                    break;
            }

            ImGui.Render();

            // Wait for the previous frame's submission.
            var imageIndex = frameSync.BeginFrame(swapchain.Handle);

            imGuiRenderer.ProcessCompletedSubmissions();

            var image = swapchain.Images[imageIndex];

            commands.Buffer.Reset();
            commands.Buffer.Begin(
                VkCommandBufferUsageFlags.OneTimeSubmitBit);

            KatsVulkanHelpers.TransitionImage(
                commands.Buffer,
                image,
                swapchain.ColourRange,
                VkImageLayout.Undefined,
                VkImageLayout.ColorAttachmentOptimal,
                VkPipelineStageFlags2.ColorAttachmentOutputBit,
                VkPipelineStageFlags2.ColorAttachmentOutputBit,
                VkAccessFlags2.None,
                VkAccessFlags2.ColorAttachmentWriteBit);

            var clearColour = new float4(
                0.07f, 0.08f, 0.10f, 1.0f);

            var colorAttachment = new VkRenderingAttachmentInfo
            {
                ImageView = swapchain.ImageViews[imageIndex],
                ImageLayout = VkImageLayout.ColorAttachmentOptimal,
                LoadOp = VkAttachmentLoadOp.Clear,
                StoreOp = VkAttachmentStoreOp.Store,
                ClearValue = new VkClearColorValue
                {
                    Float32 = clearColour
                }
            };

            commands.Buffer.BeginRendering(new VkRenderingInfo
                {
                    RenderArea = new VkRect2D(swapchain.Extent),
                    LayerCount = 1,
                    ColorAttachmentCount = 1,
                    ColorAttachments = &colorAttachment
                });

            imGuiRenderer.EnsureTextures();

            imGuiRenderer.Render(ImGui.GetDrawData(), commands.Buffer,
                new float2(swapchain.Extent.Width, swapchain.Extent.Height));

            commands.Buffer.EndRendering();

            KatsVulkanHelpers.TransitionImage(
                commands.Buffer,
                image,
                swapchain.ColourRange,
                VkImageLayout.ColorAttachmentOptimal,
                VkImageLayout.PresentSrcKHR,
                VkPipelineStageFlags2.ColorAttachmentOutputBit,
                VkPipelineStageFlags2.BottomOfPipeBit,
                VkAccessFlags2.ColorAttachmentWriteBit,
                VkAccessFlags2.None);

            commands.Buffer.End();

            var signalSemaphore = frameSync.GetRenderFinished(imageIndex);

            context.GraphicsQueue.Submit(
                [frameSync.ImageAvailable],
                [VkPipelineStageFlags.ColorAttachmentOutputBit],
                [commands.Buffer],
                [signalSemaphore],
                frameSync.FrameFence);

            var swapchainHandle = swapchain.Handle;

            context.GraphicsQueue.PresentKHR(new VkPresentInfoKHR
                {
                    WaitSemaphoreCount = 1,
                    WaitSemaphores = &signalSemaphore,
                    SwapchainCount = 1,
                    Swapchains = &swapchainHandle,
                    ImageIndices = &imageIndex
                });
        }

        // Finish all GPU work before leaving the launcher.
        context.Device.WaitIdle();

        imGuiRenderer.UnregisterTexture(logoDescriptorSet);

        if (selectedDemo == null)
            return null;

        return _demos[selectedDemo]();
    }

    private static void DrawSplash(VkDescriptorSet logoDescriptorSet, float2 logoSize)
    {
        ImGui.Begin("KatRender Startup"u8);

        var textureRef = new ImTextureRef
        {
            _TexID = new ImTextureID(logoDescriptorSet.VkHandle)
        };
        float width = Math.Min(300f, logoSize.X);
        float height = width * logoSize.Y / logoSize.X;
        ImGui.Image(textureRef, new float2(width, height));
        
        ImGui.Text("Powered by the Brutal Framework"u8);
        ImGui.Text("Starting KatRender..."u8);

        ImGui.End();
    }

    private static string? DrawMenu()
    {
        string? selected = null;

        ImGui.Begin("KatRender - Demo Launcher"u8);

        ImGui.Text("Select a demo to run:"u8);
        ImGui.Separator();

        if (ImGui.Button("Triangle"u8))
            selected = "Triangle";

        if (ImGui.Button("Rotating Square"u8))
            selected = "Rotating Square";

        if (ImGui.Button("Bouncing Circle"u8))
            selected = "Bouncing Circle";

        if (ImGui.Button("Input Devices & Interaction"u8))
            selected = "Input Devices & Interaction";

        ImGui.End();

        return selected;
    }
}