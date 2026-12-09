using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;

namespace KatRender.Graphics.Vulkan;

public sealed class CommandContext : IDisposable
{
    private readonly DeviceEx _device;

    public VkCommandPool Pool { get; }

    public CommandBuffer Buffer { get; }

    private CommandContext(DeviceEx device, VkCommandPool pool, CommandBuffer buffer)
    {
        _device = device;
        Pool = pool;
        Buffer = buffer;
    }
    
    public static CommandContext Create(DeviceEx device, int queueFamily)
    {
        // Commands and synchronisation: one frame in flight.
        var commandPool = device.CreateCommandPool(
            new VkCommandPoolCreateInfo
            {
                QueueFamilyIndex = queueFamily,
                Flags = VkCommandPoolCreateFlags.ResetCommandBufferBit,
            },
            null
        );
        var commandBuffer = device.AllocateCommandBuffer(
            new VkCommandBufferAllocateInfo { CommandPool = commandPool, Level = VkCommandBufferLevel.Primary }
        );
        return new CommandContext(device, commandPool, commandBuffer);
        
    }

    public void Dispose()
    {
        _device.DestroyCommandPool(Pool, null);
    }
}