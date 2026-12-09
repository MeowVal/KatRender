using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;

namespace KatRender.Graphics.Vulkan;

public static class VulkanDeviceFactory
{
    public static VmaAllocator CreateAllocator(DeviceEx device, Instance instance, PhysicalDevice physicalDevice)
    {
        // VMA: allocate a host-visible, persistently mapped vertex buffer and write the triangle into it.
        var allocator = device.CreateVmaAllocator(
            new VmaAllocatorCreateInfo
            {
                Instance = instance,
                PhysicalDevice = physicalDevice,
                Device = device,
                VulkanApiVersion = (uint)VulkanHelpers.Api.VERSION_1_3,
            }
        );
        return allocator;
    }

    public static HashSet<string> GetRequiredDeviceExtensions(PhysicalDevice physicalDevice)
    {
        var deviceExtensions = new HashSet<string>();
        VulkanHelpers.AddSwapchainExtensions(deviceExtensions);
        VulkanHelpers.AddMandatoryIfSupportedDeviceExtensions(deviceExtensions, physicalDevice);
        return deviceExtensions;
    }
}