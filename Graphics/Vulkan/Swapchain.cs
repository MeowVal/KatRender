using Brutal.GlfwApi;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;

namespace KatRender.Graphics.Vulkan;

public sealed class Swapchain : IDisposable
{
    private readonly DeviceEx _device;

    public VkSwapchainKHR Handle;

    public VkImage[] Images;

    public VkImageView[] ImageViews;

    public VkFormat Format;

    public VkExtent2D Extent;

    public VkImageSubresourceRange ColourRange;

    private Swapchain(DeviceEx device, VkSwapchainKHR handle, VkImage[] images, VkImageView[] imageViews, VkFormat format, VkExtent2D extent, VkImageSubresourceRange colourRange)
    {
        _device = device;
        Handle = handle;
        Images = images;
        ImageViews = imageViews;
        Format = format;
        Extent = extent;
        ColourRange = colourRange;
    }

    public static Swapchain Create(
        PhysicalDevice physicalDevice,
        DeviceEx device,
        VkSurfaceKHR surface,
        GlfwWindow window)
    {
        // Swapchain: one image view per swapchain image.
        var capabilities = physicalDevice.GetSurfaceCapabilitiesKHR(surface);

        // CurrentExtent is 0xFFFFFFFF (-1 as an int) when the surface lets the swapchain pick its size.
        var extent = capabilities.CurrentExtent;
        if (extent.Width == -1 && extent.Height == -1)
            extent = new VkExtent2D(
                Math.Clamp(window.FramebufferSize.X, capabilities.MinImageExtent.Width,
                    capabilities.MaxImageExtent.Width),
                Math.Clamp(window.FramebufferSize.Y, capabilities.MinImageExtent.Height,
                    capabilities.MaxImageExtent.Height)
            );

        // Ask for double buffering, within the surface's limits (a MaxImageCount of 0 means no limit).
        var imageCount = Math.Max(capabilities.MinImageCount, 2);
        if (capabilities.MaxImageCount > 0)
            imageCount = Math.Min(imageCount, capabilities.MaxImageCount);

        // Opaque if the surface supports it, otherwise the first mode it does support.
        VkCompositeAlphaFlagsKHR[] alphaModes =
        [
            VkCompositeAlphaFlagsKHR.OpaqueBitKHR,
            VkCompositeAlphaFlagsKHR.PreMultipliedBitKHR,
            VkCompositeAlphaFlagsKHR.PostMultipliedBitKHR,
            VkCompositeAlphaFlagsKHR.InheritBitKHR,
        ];
        var compositeAlpha = alphaModes.First(mode => (capabilities.SupportedCompositeAlpha & mode) != 0);

        Span<VkSurfaceFormatKHR> surfaceFormats =
            stackalloc VkSurfaceFormatKHR[physicalDevice.GetSurfaceFormatsKHR_Count(surface)];
        physicalDevice.GetSurfaceFormatsKHR_Write(surface, surfaceFormats);
        var format = surfaceFormats[0].Format;

        var swapchain = device.CreateSwapchainKHR(
            new VkSwapchainCreateInfoKHR
            {
                Surface = surface,
                MinImageCount = imageCount,
                ImageFormat = format,
                ImageColorSpace = surfaceFormats[0].ColorSpace,
                ImageExtent = extent,
                ImageArrayLayers = 1,
                ImageUsage = VkImageUsageFlags.ColorAttachmentBit,
                ImageSharingMode = VkSharingMode.Exclusive,
                PreTransform = capabilities.CurrentTransform,
                CompositeAlpha = compositeAlpha,
                PresentMode = VkPresentModeKHR.FifoKHR,
                Clipped = true,
            },
            null
        );

        var images = new VkImage[device.GetSwapchainImagesKHR_Count(swapchain)];
        device.GetSwapchainImagesKHR_Write(swapchain, images);
        
        var colourRange = new VkImageSubresourceRange
        {
            AspectMask = VkImageAspectFlags.ColorBit,
            LevelCount = 1,
            LayerCount = 1,
        };
        var imageViews = new VkImageView[images.Length];
        for (var i = 0; i < images.Length; i++)
            imageViews[i] = device.CreateImageView(
                new VkImageViewCreateInfo
                {
                    Image = images[i],
                    ViewType = VkImageViewType._2D,
                    Format = format,
                    SubresourceRange = colourRange,
                },
                null
            );
        return new Swapchain(device, swapchain, images, imageViews, format, extent, colourRange);
    }
    
    public void Dispose()
    {
        foreach (var imageView in ImageViews)
            _device.DestroyImageView(imageView, null);

        _device.DestroySwapchainKHR(Handle, null);
    }

}