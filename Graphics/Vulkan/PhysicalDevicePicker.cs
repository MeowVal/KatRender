using Brutal.VulkanApi;

namespace KatRender.Graphics.Vulkan;

public readonly record struct PhysicalDeviceSelection(PhysicalDevice Device, int GraphicsQueueFamily);

public static class PhysicalDevicePicker
{
    public static PhysicalDeviceSelection? PickDevice(Instance instance, VkSurfaceKHR surface)
    {
        foreach (var candidate in instance.PhysicalDevices)
        {
            var families = new VkQueueFamilyProperties[candidate.GetQueueFamilyProperties_Count()];
            candidate.GetQueueFamilyProperties_Write(families);

            for (var i = 0; i < families.Length; i++)
            {
                if ((families[i].QueueFlags & VkQueueFlags.GraphicsBit) != 0 && candidate.GetSurfaceSupportKHR(i, surface))
                    return new PhysicalDeviceSelection(candidate, i);
                
            }
        }
        return null;
    }
}

