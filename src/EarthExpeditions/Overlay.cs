using System.Numerics;
using System.Text.Json;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;

namespace EarthExpeditions;

/// <summary>Words, plain panels and the framework's logo, drawn over the picture.</summary>
internal sealed unsafe class Overlay : IDisposable
{
    private const int Most = 6000, Stride = ShaderHostContract.OverlayStride;
    private readonly Gpu gpu; private readonly Texture letters, logo; private readonly int height, atlasW, atlasH; private readonly float logoRatio; private readonly Dictionary<string, float[]> glyphs; private readonly VkSampler smooth;
    private readonly DescriptorSetLayoutEx setLayout; private readonly DescriptorPoolEx pool; private readonly VkDescriptorSet[] sets = new VkDescriptorSet[Gpu.Frames]; private readonly GpuBuffer[] cases = new GpuBuffer[Gpu.Frames]; private readonly VkPipelineLayout layout; private readonly VkPipeline pipeline;
    private readonly List<Vector4> list = []; private readonly Held held = new();

    private sealed record Atlas(int Height, Dictionary<string, float[]> Glyphs);

    public Overlay(Gpu gpu)
    {
        try
        {
            this.gpu = gpu; var home = AppContext.BaseDirectory;
            var (a, w, h) = Png.Load(File.ReadAllBytes(Path.Combine(home, "ui", "letters.png")), "letters.png"); letters = held.Keep(gpu.MakeTexture(Reduce(a, w, h), w, h, VkFormat.R8G8B8A8UNorm, 4, true, "letters"), gpu.Drop); (atlasW, atlasH) = (w, h);
            var atlas = JsonSerializer.Deserialize<Atlas>(File.ReadAllText(Path.Combine(home, "ui", "letters.json")), View.Json)!; (height, glyphs) = (atlas.Height, atlas.Glyphs);
            // the picture is sRGB: reading it as such and writing to an sRGB screen gives back the file's own values
            (a, w, h) = Png.Load(Splash.CheckedLogo(), Splash.LogoFile); logo = held.Keep(gpu.MakeTexture(Reduce(a, w, h), w, h, VkFormat.R8G8B8A8SRGB, 4, true, "logo"), gpu.Drop); logoRatio = (float)w / h;
            smooth = held.Keep(gpu.MakeSampler(VkSamplerAddressMode.ClampToEdge), x => gpu.Device.DestroySampler(x, null));
            setLayout = held.Keep(gpu.Device.CreateDescriptorSetLayout(new DescriptorSetLayoutEx.CreateInfo { Bindings = [new() { Binding = 0, DescriptorType = VkDescriptorType.StorageBuffer, DescriptorCount = 1, StageFlags = Gpu.Both }, new() { Binding = 1, DescriptorType = VkDescriptorType.CombinedImageSampler, DescriptorCount = 1, StageFlags = Gpu.Both }, new() { Binding = 2, DescriptorType = VkDescriptorType.CombinedImageSampler, DescriptorCount = 1, StageFlags = Gpu.Both }] }, null), x => x.Dispose());
            pool = held.Keep(gpu.Device.CreateDescriptorPool(new DescriptorPoolEx.CreateInfo { MaxSets = Gpu.Frames, PoolSizes = [new VkDescriptorPoolSize { Type = VkDescriptorType.StorageBuffer, DescriptorCount = Gpu.Frames }, new VkDescriptorPoolSize { Type = VkDescriptorType.CombinedImageSampler, DescriptorCount = Gpu.Frames * 2 }] }, null), x => x.Dispose());
            for (int i = 0; i < Gpu.Frames; i++) { sets[i] = gpu.Device.AllocateDescriptorSet(pool, setLayout); cases[i] = held.Keep(gpu.MakeBuffer(Most * Stride, VkBufferUsageFlags.StorageBufferBit), gpu.Drop); gpu.Bind(sets[i], 0, cases[i], VkDescriptorType.StorageBuffer); gpu.Bind(sets[i], 1, letters.View, smooth); gpu.Bind(sets[i], 2, logo.View, smooth); }
            layout = held.Keep(gpu.Device.CreatePipelineLayout([setLayout], [new VkPushConstantRange { StageFlags = Gpu.Both, Size = new ByteSize(ShaderHostContract.OverlayPushBytes) }], null), x => gpu.Device.DestroyPipelineLayout(x, null)); pipeline = held.Keep(gpu.MakePipeline("panneau.vert", "panneau.frag", layout, toScreen: true, blend: true), x => gpu.Device.DestroyPipeline(x, null));
        }
        catch { held.Dispose(); throw; }
    }

    /// <summary>Adds the smaller copies used when a picture is shown reduced. Colours are weighted by their opacity, so no edge changes hue.</summary>
    private static byte[] Reduce(byte[] image, int w, int h)
    {
        var all = new List<byte>(image); var from = image;
        while (w > 1 || h > 1)
        {
            int nw = Math.Max(1, w / 2), nh = Math.Max(1, h / 2); var to = new byte[nw * nh * 4];
            for (int y = 0; y < nh; y++) for (int x = 0; x < nw; x++)
            {
                int r = 0, g = 0, b = 0, a = 0; for (int k = 0; k < 4; k++) { int i = (Math.Min(y * 2 + k / 2, h - 1) * w + Math.Min(x * 2 + k % 2, w - 1)) * 4, o = from[i + 3]; r += from[i] * o; g += from[i + 1] * o; b += from[i + 2] * o; a += o; }
                int t = (y * nw + x) * 4; to[t] = (byte)(a > 0 ? r / a : from[(y * 2 * w + x * 2) * 4]); to[t + 1] = (byte)(a > 0 ? g / a : from[(y * 2 * w + x * 2) * 4 + 1]); to[t + 2] = (byte)(a > 0 ? b / a : from[(y * 2 * w + x * 2) * 4 + 2]); to[t + 3] = (byte)(a / 4);
            }
            all.AddRange(to); from = to; w = nw; h = nh;
        }
        return [.. all];
    }

    public void Clear() => list.Clear();
    private void Add(float x, float y, float w, float h, Vector4 corners, Vector4 tint, float kind) { if (list.Count / 4 >= Most) return; list.Add(new(x, y, w, h)); list.Add(corners); list.Add(tint); list.Add(new(kind, 0, 0, 0)); }
    public void Panel(float x, float y, float w, float h, float alpha) => Add(x, y, w, h, default, new(0.004f, 0.006f, 0.009f, alpha), 2);
    public void Mark(float x, float y, float w, float h, Vector3 tint, float alpha) => Add(x, y, w, h, default, new(tint, alpha), 2);
    /// <summary>The tube of the telescope: dark all around a round, clear opening.</summary>
    public void Tube(float w, float h) => Add(0, 0, w, h, new(-w / h, -1, w / h, 1), new(0.006f, 0.007f, 0.008f, 1), 3);
    /// <summary>The official logo, as it is in the file: only its size and its fading in and out change.</summary>
    public void Logo(float centreX, float centreY, float width, float alpha) => Add(centreX - width / 2, centreY - width / logoRatio / 2, width, width / logoRatio, new(0, 0, 1, 1), new(1, 1, 1, alpha), 1);
    public float Measure(string text, float size) { float w = 0; foreach (var c in text) w += (glyphs.GetValueOrDefault(c.ToString()) ?? glyphs["?"])[3]; return w * size / height; }
    public void Text(string text, float x, float y, float size, float alpha = 1, Vector3? tint = null)
    {
        float k = size / height; var t = new Vector4(tint ?? new(0.90f, 0.92f, 0.94f), alpha); x = MathF.Round(x); y = MathF.Round(y);
        foreach (var c in text) { var g = glyphs.GetValueOrDefault(c.ToString()) ?? glyphs["?"]; if (g[2] > 0) Add(x - 3 * k, y, g[2] * k, height * k, new(g[0] / atlasW, g[1] / atlasH, (g[0] + g[2]) / atlasW, (g[1] + height) / atlasH), t, 0); x += g[3] * k; }
    }

    public void Draw(CommandBuffer cb, int slot)
    {
        if (list.Count == 0) return; System.Runtime.InteropServices.CollectionsMarshal.AsSpan(list).CopyTo(new Span<Vector4>((void*)cases[slot].Mapped, Most * 4));
        var (w, h) = gpu.Size; var push = new Vector4(w, h, 0, 0); cb.BindPipeline(VkPipelineBindPoint.Graphics, pipeline); cb.BindDescriptorSets(VkPipelineBindPoint.Graphics, layout, 0, [sets[slot]], []); cb.PushConstants(layout, Gpu.Both, 0, new ReadOnlySpan<byte>(&push, 16)); cb.Draw(6, list.Count / 4, 0, 0);
    }

    public void Dispose()
    {
        gpu.Device.WaitIdle(); held.Dispose();
    }
}
