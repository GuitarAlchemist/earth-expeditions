// The Vulkan setup, frame loop and capture are adapted from GuitarAlchemist/ga-brutal, HallSlice (MIT), by way of
// planetary-expeditions. See THIRD_PARTY.md.
using System.Runtime.InteropServices;
using Brutal;
using Brutal.GlfwApi;
using Brutal.Numerics;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;

namespace EarthExpeditions;

internal sealed record Texture(VkImage Image, VkDeviceMemory Memory, VkImageView View, long Bytes);
internal sealed record GpuBuffer(VkBuffer Buffer, VkDeviceMemory Memory, nint Mapped, int Size);

/// <summary>One window, one queue, two frames in flight. The scene is drawn in linear light with several samples per
/// pixel, then developed to the screen.</summary>
internal sealed unsafe class Gpu : IDisposable
{
    public const int Frames = 2;
    private const VkFormat Screen = VkFormat.B8G8R8A8SRGB, Light = VkFormat.R16G16B16A16SFloat, Depth = VkFormat.D32SFloat;
    public const VkShaderStageFlags Both = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit;
    private readonly Instance instance; private readonly VkSurfaceKHR surface; private readonly PhysicalDevice physical; private readonly Queue queue;
    public readonly Device Device; public readonly VkRenderPass ScenePass, ScreenPass; public readonly VkSampleCountFlags Samples; public readonly bool Anisotropy; public readonly string Name, AdapterIdentity;
    private readonly VkCommandPool[] pools = new VkCommandPool[Frames]; private readonly CommandBuffer[] commands = new CommandBuffer[Frames]; private readonly VkFence[] fences = new VkFence[Frames]; private readonly VkSemaphore[] acquired = new VkSemaphore[Frames];
    private VkExtent2D extent; private VkSwapchainKHR swapchain; private VkImage[] images = []; private VkImageView[] views = []; private VkFramebuffer[] screens = []; private VkSemaphore[] done = []; private GpuBuffer? readback; private bool stale; private int frame;
    private sealed record Target(Texture Many, Texture Depth, Texture Light, VkFramebuffer Frame);
    private readonly Target?[] targets = new Target?[Frames];
    public (int Width, int Height) Size => (extent.Width, extent.Height);
    public VkImageView LightOf(int slot) => targets[slot]!.Light.View;
    public event Action? Resized;

    public Gpu(GlfwWindow window, int samples)
    {
        var names = Glfw.GetRequiredInstanceExtensions(out var count); var wanted = new HashSet<string>(); for (int i = 0; i < count; i++) wanted.Add(Marshal.PtrToStringUTF8((nint)names[i])!);
        instance = Vulkan.CreateInstance(new Instance.CreateInfo { AppInfo = new VkApplicationInfo { ApiVersion = (1 << 22) | (3 << 12) }, EnabledExtensions = wanted, EnabledLayers = [] });
        if (Glfw.CreateWindowSurface(instance.VkHandle, window, out var raw) != 0) throw new InvalidOperationException("No window surface");
        surface = new VkSurfaceKHR((nint)raw); (physical, var family) = Pick(); var props = physical.GetProperties(); Name = props.DeviceType.ToString();
        var identity=new VkPhysicalDeviceIdProperties();var props2=new VkPhysicalDeviceProperties2{Next=&identity};physical.GetProperties2(ref props2);
        var uuid=Convert.ToHexStringLower(new ReadOnlySpan<byte>(identity.DeviceUUID,16));
        if(uuid.All(c=>c=='0'))uuid="unknown"; // interactive rendering remains available; parity receipt will refuse this identity
        AdapterIdentity=$"{props.VendorID:x8}:{props.DeviceID:x8}:{props.DriverVersion:x8}:{props.ApiVersion:x8}:{uuid}";
        var can = physical.GetFeatures(); Anisotropy = can.SamplerAnisotropy; var features = new VkPhysicalDeviceFeatures { SamplerAnisotropy = can.SamplerAnisotropy };
        var limits = props.Limits.FramebufferColorSampleCounts & props.Limits.FramebufferDepthSampleCounts; Samples = (VkSampleCountFlags)samples; if ((limits & Samples) == 0) Samples = VkSampleCountFlags._1Bit;
        var priority = 1f; var ask = new VkDeviceQueueCreateInfo { QueueFamilyIndex = family, QueueCount = 1, QueuePriorities = &priority };
        Device = physical.CreateDevice(new Device.CreateInfo { Extensions = ["VK_KHR_swapchain"], Features = &features, QueueCreateInfos = new ReadOnlySpan<VkDeviceQueueCreateInfo>(&ask, 1) }); queue = Device.GetQueue(family, 0);
        var formats = new VkSurfaceFormatKHR[physical.GetSurfaceFormatsKHR_Count(surface)]; physical.GetSurfaceFormatsKHR_Write(surface, formats);
        if (!formats.Any(f => f.Format == Screen && f.ColorSpace == VkColorSpaceKHR.SRGBNonlinearKHR)) throw new NotSupportedException("The window offers no sRGB BGRA format");
        for (int i = 0; i < Frames; i++)
        {
            pools[i] = Device.CreateCommandPool(new VkCommandPoolCreateInfo { QueueFamilyIndex = family }, null); commands[i] = Device.AllocateCommandBuffer(new VkCommandBufferAllocateInfo { CommandPool = pools[i], Level = VkCommandBufferLevel.Primary });
            fences[i] = Device.CreateFence(new VkFenceCreateInfo { Flags = VkFenceCreateFlags.SignaledBit }, null); acquired[i] = Device.CreateSemaphore(new VkSemaphoreCreateInfo(), null);
        }
        ScenePass = MakeScenePass(); ScreenPass = MakeScreenPass(); MakeSwapchain(physical.GetSurfaceCapabilitiesKHR(surface));
    }

    private (PhysicalDevice, int) Pick()
    {
        foreach (var gpu in instance.PhysicalDevices.OrderBy(p => p.GetProperties().DeviceType == VkPhysicalDeviceType.DiscreteGpu ? 0 : 1))
        {
            var families = new VkQueueFamilyProperties[gpu.GetQueueFamilyProperties_Count()]; gpu.GetQueueFamilyProperties_Write(families);
            for (int i = 0; i < families.Length; i++) if (families[i].QueueFlags.HasFlag(VkQueueFlags.GraphicsBit) && gpu.GetSurfaceSupportKHR(i, surface)) return (gpu, i);
        }
        throw new NotSupportedException("No GPU can draw and present to this window");
    }

    private static VkAttachmentDescription Attach(VkFormat f, VkSampleCountFlags s, bool clear, bool keep, VkImageLayout last) => new()
    { Format = f, Samples = s, LoadOp = clear ? VkAttachmentLoadOp.Clear : VkAttachmentLoadOp.DontCare, StoreOp = keep ? VkAttachmentStoreOp.Store : VkAttachmentStoreOp.DontCare, StencilLoadOp = VkAttachmentLoadOp.DontCare, StencilStoreOp = VkAttachmentStoreOp.DontCare, InitialLayout = VkImageLayout.Undefined, FinalLayout = last };

    private bool Many => Samples != VkSampleCountFlags._1Bit;
    private VkRenderPass MakeScenePass()
    {
        const VkAccessFlags writes = VkAccessFlags.ColorAttachmentWriteBit | VkAccessFlags.DepthStencilAttachmentWriteBit; const VkPipelineStageFlags stages = VkPipelineStageFlags.ColorAttachmentOutputBit | VkPipelineStageFlags.EarlyFragmentTestsBit | VkPipelineStageFlags.LateFragmentTestsBit;
        var a = stackalloc VkAttachmentDescription[] { Attach(Light, Samples, true, !Many, Many ? VkImageLayout.ColorAttachmentOptimal : VkImageLayout.ShaderReadOnlyOptimal), Attach(Depth, Samples, true, false, VkImageLayout.DepthStencilAttachmentOptimal), Attach(Light, VkSampleCountFlags._1Bit, false, true, VkImageLayout.ShaderReadOnlyOptimal) };
        var color = new VkAttachmentReference { Attachment = 0, Layout = VkImageLayout.ColorAttachmentOptimal }; var depth = new VkAttachmentReference { Attachment = 1, Layout = VkImageLayout.DepthStencilAttachmentOptimal }; var resolve = new VkAttachmentReference { Attachment = 2, Layout = VkImageLayout.ColorAttachmentOptimal };
        var sub = new VkSubpassDescription { PipelineBindPoint = VkPipelineBindPoint.Graphics, ColorAttachmentCount = 1, ColorAttachments = &color, ResolveAttachments = Many ? &resolve : null, DepthStencilAttachment = &depth };
        var d = stackalloc VkSubpassDependency[] { new() { SrcSubpass = VK.SUBPASS_EXTERNAL, DstSubpass = 0, SrcStageMask = stages, DstStageMask = stages, SrcAccessMask = writes, DstAccessMask = writes }, new() { SrcSubpass = 0, DstSubpass = VK.SUBPASS_EXTERNAL, SrcStageMask = VkPipelineStageFlags.ColorAttachmentOutputBit, DstStageMask = VkPipelineStageFlags.FragmentShaderBit, SrcAccessMask = VkAccessFlags.ColorAttachmentWriteBit, DstAccessMask = VkAccessFlags.ShaderReadBit } };
        return Device.CreateRenderPass(new VkRenderPassCreateInfo { AttachmentCount = Many ? 3 : 2, Attachments = a, SubpassCount = 1, Subpasses = &sub, DependencyCount = 2, Dependencies = d }, null);
    }

    private VkRenderPass MakeScreenPass()
    {
        var a = Attach(Screen, VkSampleCountFlags._1Bit, true, true, VkImageLayout.PresentSrcKHR); var color = new VkAttachmentReference { Attachment = 0, Layout = VkImageLayout.ColorAttachmentOptimal }; var sub = new VkSubpassDescription { PipelineBindPoint = VkPipelineBindPoint.Graphics, ColorAttachmentCount = 1, ColorAttachments = &color };
        var d = new VkSubpassDependency { SrcSubpass = VK.SUBPASS_EXTERNAL, DstSubpass = 0, SrcStageMask = VkPipelineStageFlags.ColorAttachmentOutputBit, DstStageMask = VkPipelineStageFlags.ColorAttachmentOutputBit, DstAccessMask = VkAccessFlags.ColorAttachmentWriteBit };
        return Device.CreateRenderPass(new VkRenderPassCreateInfo { AttachmentCount = 1, Attachments = &a, SubpassCount = 1, Subpasses = &sub, DependencyCount = 1, Dependencies = &d }, null);
    }

    private static VkImageViewCreateInfo Seen(VkImage image, VkFormat f, VkImageAspectFlags aspect, VkImageViewType type = VkImageViewType._2D, int levels = 1, int layers = 1) => new() { Image = image, ViewType = type, Format = f, SubresourceRange = new VkImageSubresourceRange { AspectMask = aspect, LevelCount = levels, LayerCount = layers } };

    private Texture MakeTarget(VkFormat f, VkSampleCountFlags samples, VkImageUsageFlags usage, VkImageAspectFlags aspect)
    {
        var image = Device.CreateImage(new VkImageCreateInfo { ImageType = VkImageType._2D, Format = f, Extent = new VkExtent3D { Width = extent.Width, Height = extent.Height, Depth = 1 }, MipLevels = 1, ArrayLayers = 1, Samples = samples, Tiling = VkImageTiling.Optimal, Usage = usage, SharingMode = VkSharingMode.Exclusive, InitialLayout = VkImageLayout.Undefined }, null);
        var memory = Device.AllocateMemory(physical, image, VkMemoryPropertyFlags.DeviceLocalBit, null); Device.BindImageMemory(image, memory, ByteSize.Zero);
        return new(image, memory, Device.CreateImageView(Seen(image, f, aspect), null), (long)extent.Width * extent.Height * (f == Light ? 8 : 4) * (int)samples);
    }
    public long TargetBytes => targets.Where(t => t is not null).Sum(t => (Many ? t!.Many.Bytes : 0) + t!.Depth.Bytes + t.Light.Bytes);

    private void MakeSwapchain(VkSurfaceCapabilitiesKHR caps)
    {
        extent = caps.CurrentExtent; int count = Math.Max(caps.MinImageCount, 3); if (caps.MaxImageCount != 0) count = Math.Min(count, caps.MaxImageCount);
        swapchain = Device.CreateSwapchainKHR(new VkSwapchainCreateInfoKHR { Surface = surface, MinImageCount = count, ImageFormat = Screen, ImageColorSpace = VkColorSpaceKHR.SRGBNonlinearKHR, ImageExtent = extent, ImageArrayLayers = 1, ImageUsage = VkImageUsageFlags.ColorAttachmentBit | VkImageUsageFlags.TransferSrcBit, ImageSharingMode = VkSharingMode.Exclusive, PreTransform = caps.CurrentTransform, CompositeAlpha = VkCompositeAlphaFlagsKHR.OpaqueBitKHR, PresentMode = VkPresentModeKHR.FifoKHR, Clipped = true }, null);
        images = new VkImage[Device.GetSwapchainImagesKHR_Count(swapchain)]; Device.GetSwapchainImagesKHR_Write(swapchain, images); views = new VkImageView[images.Length]; screens = new VkFramebuffer[images.Length]; done = new VkSemaphore[images.Length];
        for (int i = 0; i < images.Length; i++)
        {
            views[i] = Device.CreateImageView(Seen(images[i], Screen, VkImageAspectFlags.ColorBit), null); var v = views[i]; screens[i] = Device.CreateFramebuffer(new VkFramebufferCreateInfo { RenderPass = ScreenPass, AttachmentCount = 1, Attachments = &v, Width = extent.Width, Height = extent.Height, Layers = 1 }, null); done[i] = Device.CreateSemaphore(new VkSemaphoreCreateInfo(), null);
        }
        var attached = stackalloc VkImageView[3];
        for (int s = 0; s < Frames; s++)
        {
            var light = MakeTarget(Light, VkSampleCountFlags._1Bit, VkImageUsageFlags.ColorAttachmentBit | VkImageUsageFlags.SampledBit, VkImageAspectFlags.ColorBit); var many = Many ? MakeTarget(Light, Samples, VkImageUsageFlags.ColorAttachmentBit | VkImageUsageFlags.TransientAttachmentBit, VkImageAspectFlags.ColorBit) : light; var depth = MakeTarget(Depth, Samples, VkImageUsageFlags.DepthStencilAttachmentBit, VkImageAspectFlags.DepthBit);
            attached[0] = many.View; attached[1] = depth.View; attached[2] = light.View;
            targets[s] = new(many, depth, light, Device.CreateFramebuffer(new VkFramebufferCreateInfo { RenderPass = ScenePass, AttachmentCount = Many ? 3 : 2, Attachments = attached, Width = extent.Width, Height = extent.Height, Layers = 1 }, null));
        }
        readback = MakeBuffer(extent.Width * extent.Height * 4, VkBufferUsageFlags.TransferDstBit); Resized?.Invoke();
    }

    private void DropSwapchain()
    {
        for (int i = 0; i < images.Length; i++) { Device.DestroySemaphore(done[i], null); Device.DestroyFramebuffer(screens[i], null); Device.DestroyImageView(views[i], null); }
        for (int s = 0; s < Frames; s++) if (targets[s] is { } t) { Device.DestroyFramebuffer(t.Frame, null); if (Many) Drop(t.Many); Drop(t.Depth); Drop(t.Light); targets[s] = null; }
        Drop(readback); Device.DestroySwapchainKHR(swapchain, null);
    }

    public void Drop(Texture? t) { if (t is null) return; Device.DestroyImageView(t.View, null); Device.DestroyImage(t.Image, null); Device.FreeMemory(t.Memory, null); }
    public void Drop(GpuBuffer? b) { if (b is null) return; Device.UnmapMemory(b.Memory); Device.DestroyBuffer(b.Buffer, null); Device.FreeMemory(b.Memory, null); }

    /// <summary>A buffer the app writes to and the GPU reads. In the GPU's own memory where it can be written to directly.</summary>
    public GpuBuffer MakeBuffer(int size, VkBufferUsageFlags usage)
    {
        using var held = new Held(); var bytes = new ByteSize((nuint)size); var buffer = held.Keep(Device.CreateBuffer(new VkBufferCreateInfo { Size = bytes, Usage = usage, SharingMode = VkSharingMode.Exclusive }, null), b => Device.DestroyBuffer(b, null)); const VkMemoryPropertyFlags open = VkMemoryPropertyFlags.HostVisibleBit | VkMemoryPropertyFlags.HostCoherentBit; VkDeviceMemory memory;
        try { memory = usage.HasFlag(VkBufferUsageFlags.TransferDstBit) ? Device.AllocateMemory(physical, buffer, open, null) : Device.AllocateMemory(physical, buffer, open | VkMemoryPropertyFlags.DeviceLocalBit, null); }
        catch (Exception e) when (e is not OutOfMemoryException) { memory = Device.AllocateMemory(physical, buffer, open, null); }
        held.Keep(memory, m => Device.FreeMemory(m, null)); Device.BindBufferMemory(buffer, memory, ByteSize.Zero); var made = new GpuBuffer(buffer, memory, (nint)(byte*)Device.MapMemory<byte>(new MapInfo(memory) { Region = new MapRegion { Size = bytes } }), size); held.Release(); return made;
    }
    public GpuBuffer MakeBuffer<T>(ReadOnlySpan<T> data, VkBufferUsageFlags usage) where T : unmanaged { var bytes = MemoryMarshal.AsBytes(data); var b = MakeBuffer(Math.Max(bytes.Length, 16), usage); bytes.CopyTo(new Span<byte>((byte*)b.Mapped, bytes.Length)); return b; }

    /// <summary>Uploads a map with all its reductions, one after the other in the file, largest first.</summary>
    public Texture MakeTexture(ReadOnlySpan<byte> data, int width, int height, VkFormat format, int bytesPerPixel, bool reduced, string name)
    {
        int levels = reduced ? System.Numerics.BitOperations.Log2((uint)Math.Max(width, height)) + 1 : 1; var regions = new VkBufferImageCopy[levels]; long offset = 0;
        for (int i = 0; i < levels; i++) { int w = Math.Max(1, width >> i), h = Math.Max(1, height >> i); regions[i] = new() { BufferOffset = new ByteSize((nuint)offset), ImageSubresource = new VkImageSubresourceLayers { AspectMask = VkImageAspectFlags.ColorBit, MipLevel = i, LayerCount = 1 }, ImageExtent = new VkExtent3D { Width = w, Height = h, Depth = 1 } }; offset += (long)w * h * bytesPerPixel; }
        if (data.Length != offset) throw new InvalidDataException($"{name}: {data.Length} bytes, {offset} expected");
        var staging = MakeBuffer(data.Length, VkBufferUsageFlags.TransferSrcBit | VkBufferUsageFlags.TransferDstBit); data.CopyTo(new Span<byte>((byte*)staging.Mapped, data.Length));
        using var held = new Held();
        try
        {
            var image = held.Keep(Device.CreateImage(new VkImageCreateInfo { ImageType = VkImageType._2D, Format = format, Extent = new VkExtent3D { Width = width, Height = height, Depth = 1 }, MipLevels = levels, ArrayLayers = 1, Samples = VkSampleCountFlags._1Bit, Tiling = VkImageTiling.Optimal, Usage = VkImageUsageFlags.TransferDstBit | VkImageUsageFlags.SampledBit, SharingMode = VkSharingMode.Exclusive, InitialLayout = VkImageLayout.Undefined }, null), i => Device.DestroyImage(i, null));
            var memory = held.Keep(Device.AllocateMemory(physical, image, VkMemoryPropertyFlags.DeviceLocalBit, null), m => Device.FreeMemory(m, null)); Device.BindImageMemory(image, memory, ByteSize.Zero); var range = new VkImageSubresourceRange { AspectMask = VkImageAspectFlags.ColorBit, LevelCount = levels, LayerCount = 1 };
            var cb = Device.AllocateCommandBuffer(new VkCommandBufferAllocateInfo { CommandPool = pools[0], Level = VkCommandBufferLevel.Primary }); cb.Begin(new VkCommandBufferBeginInfo { Flags = VkCommandBufferUsageFlags.OneTimeSubmitBit });
            cb.PipelineBarrier(VkPipelineStageFlags.TopOfPipeBit, VkPipelineStageFlags.TransferBit, VkDependencyFlags.None, [], [], [Turn(image, VkImageLayout.Undefined, VkImageLayout.TransferDstOptimal, default, VkAccessFlags.TransferWriteBit) with { SubresourceRange = range }]); cb.CopyBufferToImage(staging.Buffer, image, VkImageLayout.TransferDstOptimal, regions);
            cb.PipelineBarrier(VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.VertexShaderBit | VkPipelineStageFlags.FragmentShaderBit, VkDependencyFlags.None, [], [], [Turn(image, VkImageLayout.TransferDstOptimal, VkImageLayout.ShaderReadOnlyOptimal, VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit) with { SubresourceRange = range }]); cb.End();
            Device.WaitIdle(); var handle = cb.Handle; queue.Submit([new VkSubmitInfo { CommandBufferCount = 1, CommandBuffers = &handle }], default); Device.WaitIdle(); Device.FreeCommandBuffers(pools[0], [cb]);
            var made = new Texture(image, memory, Device.CreateImageView(Seen(image, format, VkImageAspectFlags.ColorBit, VkImageViewType._2D, levels), null), offset); held.Release(); return made;
        }
        finally { Drop(staging); }
    }

    private static VkImageMemoryBarrier Turn(VkImage image, VkImageLayout from, VkImageLayout to, VkAccessFlags src, VkAccessFlags dst) => new() { SrcAccessMask = src, DstAccessMask = dst, OldLayout = from, NewLayout = to, SrcQueueFamilyIndex = VK.QUEUE_FAMILY_IGNORED, DstQueueFamilyIndex = VK.QUEUE_FAMILY_IGNORED, Image = image, SubresourceRange = new VkImageSubresourceRange { AspectMask = VkImageAspectFlags.ColorBit, LevelCount = 1, LayerCount = 1 } };

    public VkSampler MakeSampler(VkSamplerAddressMode u, float anisotropy = 1, bool linear = true) => Device.CreateSampler(new VkSamplerCreateInfo { MagFilter = linear ? VkFilter.Linear : VkFilter.Nearest, MinFilter = linear ? VkFilter.Linear : VkFilter.Nearest, MipmapMode = VkSamplerMipmapMode.Linear, AddressModeU = u, AddressModeV = VkSamplerAddressMode.ClampToEdge, AddressModeW = VkSamplerAddressMode.ClampToEdge, MaxLod = 14, AnisotropyEnable = Anisotropy && anisotropy > 1, MaxAnisotropy = Anisotropy ? anisotropy : 1 }, null);

    public void Bind(VkDescriptorSet set, int binding, VkImageView view, VkSampler sampler) { var info = new VkDescriptorImageInfo { Sampler = sampler, ImageView = view, ImageLayout = VkImageLayout.ShaderReadOnlyOptimal }; Device.UpdateDescriptorSets([new VkWriteDescriptorSet { DstSet = set, DstBinding = binding, DescriptorCount = 1, DescriptorType = VkDescriptorType.CombinedImageSampler, ImageInfo = &info }], []); }
    public void Bind(VkDescriptorSet set, int binding, GpuBuffer buffer, VkDescriptorType type) { var info = new VkDescriptorBufferInfo { Buffer = buffer.Buffer, Range = (ByteSize64)(nuint)buffer.Size }; Device.UpdateDescriptorSets([new VkWriteDescriptorSet { DstSet = set, DstBinding = binding, DescriptorCount = 1, DescriptorType = type, BufferInfo = &info }], []); }

    /// <summary>A pipeline without vertex buffers: shaders fetch what they need. Depth is 1 near and 0 far.</summary>
    public VkPipeline MakePipeline(string vert, string frag, VkPipelineLayout layout, bool toScreen = false, bool blend = false, bool write = true, bool coverage = false)
    {
        var v = Module(Shaders.Compile(vert)); try { var f = Module(Shaders.Compile(frag)); try { return Build(v, f, layout, toScreen, blend, write, coverage); } finally { Device.DestroyShaderModule(f, null); } } finally { Device.DestroyShaderModule(v, null); }
    }
    private VkShaderModule Module(byte[] spirv) { fixed (byte* code = spirv) return Device.CreateShaderModule(new VkShaderModuleCreateInfo { CodeSize = (ByteSize64)(nuint)spirv.Length, Code = (int*)code }, null); }
    private static readonly byte[] Entry = "main\0"u8.ToArray();
    private VkPipeline Build(VkShaderModule vertex, VkShaderModule fragment, VkPipelineLayout layout, bool toScreen, bool blend, bool write, bool coverage)
    {
        fixed (byte* name = Entry)
        {
            var stages = stackalloc VkPipelineShaderStageCreateInfo[] { new() { Stage = VkShaderStageFlags.VertexBit, Module = vertex, Name = name }, new() { Stage = VkShaderStageFlags.FragmentBit, Module = fragment, Name = name } };
            var input = new VkPipelineVertexInputStateCreateInfo(); var assembly = new VkPipelineInputAssemblyStateCreateInfo { Topology = VkPrimitiveTopology.TriangleList }; var viewport = new VkPipelineViewportStateCreateInfo { ViewportCount = 1, ScissorCount = 1 };
            var raster = new VkPipelineRasterizationStateCreateInfo { PolygonMode = VkPolygonMode.Fill, CullMode = VkCullModeFlags.None, FrontFace = VkFrontFace.CounterClockwise, LineWidth = 1f };
            var many = new VkPipelineMultisampleStateCreateInfo { RasterizationSamples = toScreen ? VkSampleCountFlags._1Bit : Samples, AlphaToCoverageEnable = coverage && Many }; var depth = new VkPipelineDepthStencilStateCreateInfo { DepthTestEnable = !toScreen, DepthWriteEnable = write && !toScreen, DepthCompareOp = VkCompareOp.GreaterOrEqual };
            var target = new VkPipelineColorBlendAttachmentState { ColorWriteMask = VkColorComponentFlags.RBit | VkColorComponentFlags.GBit | VkColorComponentFlags.BBit | VkColorComponentFlags.ABit, BlendEnable = blend, SrcColorBlendFactor = VkBlendFactor.One, DstColorBlendFactor = VkBlendFactor.OneMinusSrcAlpha, ColorBlendOp = VkBlendOp.Add, SrcAlphaBlendFactor = VkBlendFactor.One, DstAlphaBlendFactor = VkBlendFactor.OneMinusSrcAlpha, AlphaBlendOp = VkBlendOp.Add };
            var colour = new VkPipelineColorBlendStateCreateInfo { AttachmentCount = 1, Attachments = &target }; var states = stackalloc VkDynamicState[] { VkDynamicState.Viewport, VkDynamicState.Scissor }; var dynamic = new VkPipelineDynamicStateCreateInfo { DynamicStateCount = 2, DynamicStates = states }; VkPipeline made;
            Device.CreateGraphicsPipelines(default, [new VkGraphicsPipelineCreateInfo { StageCount = 2, Stages = stages, VertexInputState = &input, InputAssemblyState = &assembly, ViewportState = &viewport, RasterizationState = &raster, MultisampleState = &many, DepthStencilState = &depth, ColorBlendState = &colour, DynamicState = &dynamic, Layout = layout, RenderPass = toScreen ? ScreenPass : ScenePass, Subpass = 0 }], default, new ReadOnlySpan<VkPipeline>(&made, 1)); return made;
        }
    }

    /// <summary>False while the window is minimized. A new size rebuilds what depends on it.</summary>
    public bool Ready()
    {
        var caps = physical.GetSurfaceCapabilitiesKHR(surface); if (caps.CurrentExtent.Width == 0 || caps.CurrentExtent.Height == 0) { stale = true; return false; }
        if (stale || caps.CurrentExtent.Width != extent.Width || caps.CurrentExtent.Height != extent.Height) { Device.WaitIdle(); DropSwapchain(); MakeSwapchain(caps); stale = false; }
        return true;
    }

    private static bool Late(Func<VkResult> call) { try { return call() == VkResult.ErrorOutOfDateKHR; } catch (VkResultError e) when (e.Result == VkResult.ErrorOutOfDateKHR) { return true; } }
    private static void Area(CommandBuffer cb, VkExtent2D a) { cb.SetViewport(0, [new VkViewport { Width = a.Width, Height = a.Height, MinDepth = 0f, MaxDepth = 1f }]); cb.SetScissor(0, [new VkRect2D { Extent = a }]); }

    /// <summary>Draws the scene, develops it to the window and presents: true once the frame was accepted for the screen. With a path, it is saved too.</summary>
    public bool Draw(Action<CommandBuffer, int>? scene, Action<CommandBuffer, int> develop, string? save)
    {
        int slot = frame % Frames, index = 0; Device.WaitForFences([fences[slot]], true, -1); if (Late(() => Device.AcquireNextImageKHR(swapchain, -1, acquired[slot], default, out index))) { stale = true; return false; }
        Device.ResetFences([fences[slot]]); Device.ResetCommandPool(pools[slot], VkCommandPoolResetFlags.None); var cb = commands[slot]; cb.Begin(new VkCommandBufferBeginInfo { Flags = VkCommandBufferUsageFlags.OneTimeSubmitBit });
        var clears = stackalloc VkClearValue[3]; clears[0] = new() { Color = new VkClearColorValue { Float32 = default } }; clears[1] = new() { DepthStencil = new VkClearDepthStencilValue { Depth = 0f } }; clears[2] = clears[0];
        cb.BeginRenderPass(new VkRenderPassBeginInfo { RenderPass = ScenePass, Framebuffer = targets[slot]!.Frame, RenderArea = new VkRect2D { Extent = extent }, ClearValueCount = Many ? 3 : 2, ClearValues = clears }, VkSubpassContents.Inline); Area(cb, extent); scene?.Invoke(cb, slot); cb.EndRenderPass();
        cb.BeginRenderPass(new VkRenderPassBeginInfo { RenderPass = ScreenPass, Framebuffer = screens[index], RenderArea = new VkRect2D { Extent = extent }, ClearValueCount = 1, ClearValues = clears }, VkSubpassContents.Inline); Area(cb, extent); develop(cb, slot); cb.EndRenderPass();
        if (save is not null)
        {
            cb.PipelineBarrier(VkPipelineStageFlags.ColorAttachmentOutputBit, VkPipelineStageFlags.TransferBit, VkDependencyFlags.None, [], [], [Turn(images[index], VkImageLayout.PresentSrcKHR, VkImageLayout.TransferSrcOptimal, VkAccessFlags.ColorAttachmentWriteBit, VkAccessFlags.TransferReadBit)]);
            cb.CopyImageToBuffer(images[index], VkImageLayout.TransferSrcOptimal, readback!.Buffer, [new VkBufferImageCopy { ImageSubresource = new VkImageSubresourceLayers { AspectMask = VkImageAspectFlags.ColorBit, LayerCount = 1 }, ImageExtent = new VkExtent3D { Width = extent.Width, Height = extent.Height, Depth = 1 } }]);
            cb.PipelineBarrier(VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.BottomOfPipeBit, VkDependencyFlags.None, [], [], [Turn(images[index], VkImageLayout.TransferSrcOptimal, VkImageLayout.PresentSrcKHR, default, default)]);
        }
        cb.End(); var stage = VkPipelineStageFlags.ColorAttachmentOutputBit; var handle = cb.Handle; var wait = acquired[slot]; var signal = done[index];
        queue.Submit([new VkSubmitInfo { WaitSemaphoreCount = 1, WaitSemaphores = &wait, WaitDstStageMask = &stage, CommandBufferCount = 1, CommandBuffers = &handle, SignalSemaphoreCount = 1, SignalSemaphores = &signal }], fences[slot]);
        var shown = swapchain; int which = index; var present = new VkPresentInfoKHR { WaitSemaphoreCount = 1, WaitSemaphores = &signal, SwapchainCount = 1, Swapchains = &shown, ImageIndices = &which }; stale = Late(() => queue.PresentKHR(present)); frame++;
        if (save is not null && !stale) { Device.WaitIdle(); Png.Save(save, new ReadOnlySpan<byte>((byte*)readback!.Mapped, extent.Width * extent.Height * 4), extent.Width, extent.Height); }
        return !stale;
    }

    public void Dispose()
    {
        Device.WaitIdle(); DropSwapchain(); Device.DestroyRenderPass(ScenePass, null); Device.DestroyRenderPass(ScreenPass, null);
        for (int i = 0; i < Frames; i++) { Device.DestroySemaphore(acquired[i], null); Device.DestroyFence(fences[i], null); Device.DestroyCommandPool(pools[i], null); }
        Device.Dispose(); instance.DestroySurfaceKHR(surface, null); instance.Dispose();
    }
}
