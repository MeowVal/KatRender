using Brutal.GlfwApi;
using Brutal.Strings;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using KatRender.Graphics.Vulkan;

namespace KatRender.Core;

public sealed class GraphicsContext: IDisposable
{
    public Instance Instance { get; }

    public VkSurfaceKHR Surface { get; }

    public PhysicalDevice PhysicalDevice { get; }

    public DeviceEx Device { get; }

    public Queue GraphicsQueue { get; }

    public int GraphicsQueueFamily { get; }

    public VmaAllocator Allocator { get; }
    private GraphicsContext(
        Instance instance,
        VkSurfaceKHR surface,
        PhysicalDevice physicalDevice,
        DeviceEx device,
        Queue graphicsQueue,
        int graphicsQueueFamily,
        VmaAllocator allocator)
    {
        Instance = instance;
        Surface = surface;
        PhysicalDevice = physicalDevice;
        Device = device;
        GraphicsQueue = graphicsQueue;
        GraphicsQueueFamily = graphicsQueueFamily;
        Allocator = allocator;
    }
    
    public static unsafe GraphicsContext Create(GlfwWindow window)
    {
        // VulkanHelpers adds whatever this OS needs (e.g. portability enumeration for MoltenVK).
        var instanceExtensions = new HashSet<string>();
        VulkanHelpers.AddPlatformRequiredExtensions(instanceExtensions);
        var glfwExtensions = Glfw.GetRequiredInstanceExtensions(out var glfwExtensionCount);
        for (var i = 0; i < glfwExtensionCount; i++)
            instanceExtensions.Add(Utf8.GetString(glfwExtensions[i]));

        var instance = Vulkan.CreateInstance(new Instance.CreateInfo
            {
                // For dynamic rendering.
                AppInfo = new VkApplicationInfo { ApiVersion = (int)VulkanHelpers.Api.VERSION_1_4 },
                Flags = VulkanHelpers.GetPlatformRequiredInstanceCreateFlags(),
                EnabledExtensions = instanceExtensions,
                EnabledLayers = [],
            }
        );

        if (Glfw.CreateWindowSurface(instance.VkHandle, window, out var surfaceHandle) != (int)VkResult.Success)
            throw new InvalidOperationException("Failed to create a Vulkan surface for the window");
        var surface = new VkSurfaceKHR((nint)surfaceHandle);

        // One queue draws and presents, so find a device with a queue family that can do both.
        var selection = PhysicalDevicePicker.PickDevice(instance, surface);

        if (selection is null)
            throw new InvalidOperationException("No Vulkan device has a queue family that can draw and present to the window");

        var physicalDevice = selection.Value.Device;
        var queueFamily = selection.Value.GraphicsQueueFamily;
        
        var deviceExtensions = VulkanDeviceFactory.GetRequiredDeviceExtensions(physicalDevice);
        physicalDevice.GetFeatures2();
        var priority = 1.0f;
        var vulkan14Features = new VkPhysicalDeviceVulkan14Features
        {
            PushDescriptor = true,
            Maintenance5 = true,
            Maintenance6 = true,
            
        };
        
        var vulkan13Features = new VkPhysicalDeviceVulkan13Features
        {
            DynamicRendering = true, 
            Synchronization2 = true,
            Next = &vulkan14Features,
        };
        var  vulkan12Features = new VkPhysicalDeviceVulkan12Features
        {
            BufferDeviceAddress = true,
            TimelineSemaphore = true,
            DescriptorIndexing = true,
            Next = &vulkan13Features,
        };
        


        var device = physicalDevice.CreateDevice(new DeviceEx.CreateInfo
            {
                Extensions = deviceExtensions,
                QueueCreateInfos =
                [
                    new VkDeviceQueueCreateInfo
                    {
                        QueueFamilyIndex = queueFamily,
                        QueueCount = 1,
                        QueuePriorities = &priority,
                    },
                ],
                Next = &vulkan12Features,
            }
        );

        var queue = device.GetQueue(queueFamily, 0);

        var allocator = VulkanDeviceFactory.CreateAllocator(device, instance, physicalDevice);
        return new GraphicsContext(instance, surface, physicalDevice, device, queue, queueFamily, allocator);
    }
    
    public void Dispose()
    {
        Device.WaitIdle();

        Device.DestroyVmaAllocator(Allocator);
        Instance.DestroySurfaceKHR(Surface, null);

        Device.Dispose();
        Instance.Dispose();
    }
    
    
}