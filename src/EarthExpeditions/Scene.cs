using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;

namespace EarthExpeditions;

/// <summary>One place drawn from its measured relief. The relief is read and never written.</summary>
internal sealed unsafe class Scene : IDisposable
{
    private const int Patch = 64, Levels = 6, Maps = 12, UniformFloats = ShaderHostContract.UniformFloats, Packets = 15600, Spray = 700, Leaves = 26, Sprays = 7; private const float LeafReach = 70, LimbReach = 90, SprayReach = 240;
    private readonly Gpu gpu; public readonly Ground Ground; private readonly (int X, int Y, float Low, float High, float[] Error)[] patches; private readonly List<Texture> still = []; private Texture[] moving = [];
    private readonly VkSampler clamp, turn, screen; private readonly DescriptorSetLayoutEx setLayout, lightLayout; private readonly DescriptorPoolEx pool; private readonly VkDescriptorSet[] sets = new VkDescriptorSet[Gpu.Frames], lights = new VkDescriptorSet[Gpu.Frames]; private readonly GpuBuffer[] uniform = new GpuBuffer[Gpu.Frames];
    private readonly VkPipelineLayout layout, lightPipe; private VkPipeline ground, sky, develop, spots, crowns, grass, water, leaves, limbs, stones; private readonly int treeCount; private readonly GpuBuffer forest, trees, falls; private readonly int[] packets; private readonly (int First, int Count, float Low, float High, float Density)[] squares; private bool built; private readonly Held held = new();
    /// <summary>Halfway down the Grande Cascade: what the key G aims at.</summary>
    public Vector3 Cascade { get; }
    public Lighting Light { get; private set; } = null!; public int Triangles, Draws, Spots; public long MapBytes => still.Concat(moving).Sum(t => t.Bytes);

    /// <summary>Whole or not at all: what was made before a failure is given back.</summary>
    public Scene(Gpu gpu, Pack pack)
    {
        try
        {
            this.gpu = gpu; Ground = new(pack); patches = Split(Ground.Near); const VkFormat r32 = VkFormat.R32SFloat, rgba = VkFormat.R8G8B8A8UNorm;
            (string Name, int Side, VkFormat Format, int Bytes, bool Reduced)[] files = [("hauteur.r32f", 5001, r32, 4, false), ("loin.r32f", 2001, r32, 4, false), ("normale", 5001, VkFormat.R16G16SNorm, 4, true), ("masque-a.rgba8", 5001, rgba, 4, true), ("masque-b.rgba8", 5001, rgba, 4, true), ("detail.rgba8", 5001, rgba, 4, true), ("loin-masque.rgba8", 1001, rgba, 4, true), ("ciel-vu.rgba16f", 1001, VkFormat.R16G16B16A16SFloat, 8, false)];
            // slopes and smaller copies are worked out here: the pack holds only what cannot be
            foreach (var f in files) still.Add(held.Keep(gpu.MakeTexture(f.Format == r32 ? MemoryMarshal.AsBytes((f.Name[0] == 'h' ? Ground.Near : Ground.Far).AsSpan()) : f.Name == "normale" ? Reductions.Signed(Reductions.Slopes(Ground.Near, f.Side), f.Side) : f.Reduced ? Reductions.Bytes(pack.Read(f.Name), f.Side) : pack.Read(f.Name), f.Side, f.Side, f.Format, f.Bytes, f.Reduced, f.Name), gpu.Drop));
            forest = held.Keep(gpu.MakeBuffer<byte>(pack.Read("foret.bin"), VkBufferUsageFlags.StorageBufferBit), gpu.Drop); trees = held.Keep(gpu.MakeBuffer<byte>(pack.Read("arbres.f32"), VkBufferUsageFlags.StorageBufferBit), gpu.Drop); treeCount = trees.Size / 16; var list = pack.Read("eaux.f32"); falls = held.Keep(gpu.MakeBuffer<byte>(list, VkBufferUsageFlags.StorageBufferBit), gpu.Drop); var known = MemoryMarshal.Cast<byte, Vector4>(list); Cascade = Falls.Middle(known); packets = new int[(int)known[0].X]; for (int f = 0; f < packets.Length; f++) packets[f] = (int)(Packets * MathF.Pow(known[2 + 2 * f].W, 0.7f)) / 26 * 26;
            squares = [.. MemoryMarshal.Cast<byte, Vector4>(pack.Read("foret-carres.bin")).ToArray().Select((q, k) => ((int)q.X, (int)q.Y, q.Z, q.W, Pack.Density(pack.Starter, k % 79 * 64 - 2500 + 32, 2500 - k / 79 * 64 - 32)))];
            clamp = held.Keep(gpu.MakeSampler(VkSamplerAddressMode.ClampToEdge, 8), x => gpu.Device.DestroySampler(x, null)); turn = held.Keep(gpu.MakeSampler(VkSamplerAddressMode.Repeat), x => gpu.Device.DestroySampler(x, null)); screen = held.Keep(gpu.MakeSampler(VkSamplerAddressMode.ClampToEdge), x => gpu.Device.DestroySampler(x, null)); var d = gpu.Device;
            setLayout = held.Keep(d.CreateDescriptorSetLayout(new DescriptorSetLayoutEx.CreateInfo { Bindings = [new VkDescriptorSetLayoutBinding { Binding = 0, DescriptorType = VkDescriptorType.UniformBuffer, DescriptorCount = 1, StageFlags = Gpu.Both }, .. Enumerable.Range(1, Maps).Select(i => new VkDescriptorSetLayoutBinding { Binding = i, DescriptorType = VkDescriptorType.CombinedImageSampler, DescriptorCount = 1, StageFlags = Gpu.Both }), .. new[] { Maps + 1, Maps + 2, Maps + 3 }.Select(i => new VkDescriptorSetLayoutBinding { Binding = i, DescriptorType = VkDescriptorType.StorageBuffer, DescriptorCount = 1, StageFlags = Gpu.Both })] }, null), x => x.Dispose());
            lightLayout = held.Keep(d.CreateDescriptorSetLayout(new DescriptorSetLayoutEx.CreateInfo { Bindings = [new VkDescriptorSetLayoutBinding { Binding = 0, DescriptorType = VkDescriptorType.CombinedImageSampler, DescriptorCount = 1, StageFlags = Gpu.Both }] }, null), x => x.Dispose());
            pool = held.Keep(d.CreateDescriptorPool(new DescriptorPoolEx.CreateInfo { MaxSets = Gpu.Frames * 2, PoolSizes = [new VkDescriptorPoolSize { Type = VkDescriptorType.UniformBuffer, DescriptorCount = Gpu.Frames }, new VkDescriptorPoolSize { Type = VkDescriptorType.CombinedImageSampler, DescriptorCount = Gpu.Frames * (Maps + 1) }, new VkDescriptorPoolSize { Type = VkDescriptorType.StorageBuffer, DescriptorCount = Gpu.Frames * 3 }] }, null), x => x.Dispose());
            for (int s = 0; s < Gpu.Frames; s++)
            {
                sets[s] = d.AllocateDescriptorSet(pool, setLayout); lights[s] = d.AllocateDescriptorSet(pool, lightLayout); uniform[s] = held.Keep(gpu.MakeBuffer(UniformFloats * 4, VkBufferUsageFlags.UniformBufferBit), gpu.Drop); gpu.Bind(sets[s], 0, uniform[s], VkDescriptorType.UniformBuffer); for (int i = 0; i < still.Count; i++) gpu.Bind(sets[s], i + 1, still[i].View, clamp); gpu.Bind(sets[s], Maps + 1, forest, VkDescriptorType.StorageBuffer); gpu.Bind(sets[s], Maps + 2, trees, VkDescriptorType.StorageBuffer); gpu.Bind(sets[s], Maps + 3, falls, VkDescriptorType.StorageBuffer);
            }
            layout = held.Keep(d.CreatePipelineLayout([setLayout], [new VkPushConstantRange { StageFlags = Gpu.Both, Size = new ByteSize(ShaderHostContract.ScenePushBytes) }], null), x => gpu.Device.DestroyPipelineLayout(x, null)); lightPipe = held.Keep(d.CreatePipelineLayout([lightLayout], [new VkPushConstantRange { StageFlags = Gpu.Both, Size = new ByteSize(ShaderHostContract.ScenePushBytes) }], null), x => gpu.Device.DestroyPipelineLayout(x, null)); Reload(); gpu.Resized += Follow; Follow();
        }
        catch { Dispose(); throw; }
    }

    private void Follow() { for (int s = 0; s < Gpu.Frames; s++) gpu.Bind(lights[s], 0, gpu.LightOf(s), screen); }

    /// <summary>Compiles the scene's shaders again: a brick can be changed while the window is open.</summary>
    public void Reload()
    {
        Shaders.Again(); // the old pipelines stay until every new one is there: a shader with a mistake changes nothing
        var made = Whole.AllOrNone<VkPipeline>([() => gpu.MakePipeline("relief.vert", "relief.frag", layout), () => gpu.MakePipeline("ciel.vert", "ciel.frag", layout, write: false), () => gpu.MakePipeline("tache.vert", "tache.frag", layout), () => gpu.MakePipeline("arbre.vert", "arbre.frag", layout), () => gpu.MakePipeline("herbe.vert", "herbe.frag", layout), () => gpu.MakePipeline("eau.vert", "eau.frag", layout, blend: true, write: false), () => gpu.MakePipeline("feuille.vert", "feuille.frag", layout), () => gpu.MakePipeline("pierre.vert", "pierre.frag", layout), () => gpu.MakePipeline("branche.vert", "herbe.frag", layout), () => gpu.MakePipeline("ecran.vert", "developper.frag", lightPipe, toScreen: true)], p => gpu.Device.DestroyPipeline(p, null));
        gpu.Device.WaitIdle(); DropPipelines(); (ground, sky, spots, crowns, grass, water, leaves, stones, limbs, develop, built) = (made[0], made[1], made[2], made[3], made[4], made[5], made[6], made[7], made[8], made[9], true);
    }
    private void DropPipelines() { if (!built) return; built = false; foreach (var p in new[] { ground, sky, develop, spots, crowns, grass, water, leaves, limbs, stones }) gpu.Device.DestroyPipeline(p, null); }

    /// <summary>Puts a new light in place, whole or not at all: if one map cannot be made, the old light stays and nothing leaks.</summary>
    public void Set(Lighting light)
    {
        const VkFormat rg = VkFormat.R16G16SFloat, rgba = VkFormat.R16G16B16A16SFloat; static byte[] Raw(Half[] h) => MemoryMarshal.AsBytes(h.AsSpan()).ToArray();
        var next = Textures(() => gpu.MakeTexture(Raw(light.Shade), light.ShadeSide, light.ShadeSide, rg, 4, false, "shade"), () => gpu.MakeTexture(Raw(light.ShadeFar), light.FarSide, light.FarSide, rg, 4, false, "far shade"), () => gpu.MakeTexture(Raw(light.Bounce), light.BounceSide, light.BounceSide, rgba, 8, false, "bounce"), () => gpu.MakeTexture(Raw(light.Sky), Air.SkyW, Air.SkyH, rgba, 8, false, "sky"));
        void Show(Texture[] maps) { for (int s = 0; s < Gpu.Frames; s++) for (int i = 0; i < maps.Length; i++) gpu.Bind(sets[s], still.Count + 1 + i, maps[i].View, i == 3 ? turn : clamp); }
        gpu.Device.WaitIdle(); try { Show(next); } catch { Show(moving); foreach (var t in next) gpu.Drop(t); throw; } // the old maps go only once the new ones are in place
        foreach (var old in moving) gpu.Drop(old); moving = next; Light = light;
    }
    private Texture[] Textures(params Func<Texture>[] make) => Whole.AllOrNone(make, gpu.Drop);

    /// <summary>For each square of 64 m: how far each coarser grid strays from the 1 m survey, in metres.</summary>
    private static (int, int, float, float, float[])[] Split(float[] h)
    {
        int side = Ground.Side, n = (side - 1 + Patch - 1) / Patch; var all = new (int, int, float, float, float[])[n * n];
        Parallel.For(0, n * n, k =>
        {
            int x0 = k % n * Patch, y0 = k / n * Patch; float low = float.MaxValue, high = float.MinValue; var error = new float[Levels]; float At(int x, int y) => h[Math.Min(y0 + y, side - 1) * side + Math.Min(x0 + x, side - 1)];
            for (int y = 0; y <= Patch; y++) for (int x = 0; x <= Patch; x++) { var v = At(x, y); low = Math.Min(low, v); high = Math.Max(high, v); }
            for (int l = 1; l < Levels; l++)
            {
                int s = 1 << l; float worst = error[l - 1];
                for (int y = 0; y < Patch; y++) for (int x = 0; x < Patch; x++)
                {
                    int i = x / s * s, j = y / s * s; float u = (float)(x - i) / s, v = (float)(y - j) / s, a = At(i, j), b = At(i + s, j), c = At(i, j + s), d = At(i + s, j + s);
                    float z = u + v <= 1 ? a + (b - a) * u + (c - a) * v : d + (c - d) * (1 - u) + (b - d) * (1 - v); worst = Math.Max(worst, Math.Abs(z - At(x, y))); // the same diagonal as relief.vert
                }
                error[l] = worst;
            }
            all[k] = (x0, y0, low, high, error);
        }); return all;
    }

    /// <summary>What a camera would choose for this light; at night it stays darker than by day, as the eye expects.</summary>
    public float Exposure { get { float day = Season.Of(Light.When).SnowDay, snow = Math.Clamp((day - 60) / 40, 0, 1) * (1 - Math.Clamp((day - 170) / 80, 0, 1)); var e = Light.Direct * (MathF.Max(Light.Towards.Z, 0.12f + 0.43f * MathF.Min(3 * Light.Lit, 1)) * (0.12f + 0.88f * MathF.Sqrt(Light.Lit))) + Light.SkyMean * MathF.PI; float dusk = Math.Clamp((3 - Light.SunHeight) / 7, 0, 1); /* the eye lets dusk be dim */ return (1 - 0.5f * dusk) * (Light.SunHeight < -8 && !Light.Moonlit ? 0.34f : 1) * (1 - 0.40f * snow * MathF.Min(2 * Light.Lit, 1)) * 12f * MathF.Pow(0.83f / MathF.Max(Vector3.Dot(e, new(0.2126f, 0.7152f, 0.0722f)) / Light.Lift, 1e-9f), 0.86f) / Light.Lift; } }

    /// <summary>Season, sun and shadows all come from the light in place, never from the hour asked for and still being worked out.</summary>
    public void Draw(CommandBuffer cb, int slot, View v)
    {
        var season = Season.Of(Light.When);
        var (w, h) = gpu.Size; var (right, up, ahead) = v.Axes(); var (fx, fy) = v.Focal(w, h); float near = 0.3f, pixel = 2f / (fx * w); var f = new Span<Vector4>((void*)uniform[slot].Mapped, UniformFloats / 4); var l = Light;
        f[0] = new(right, fx); f[1] = new(up, fy); f[2] = new(ahead, near); f[3] = new(v.Eye, pixel); f[4] = new(l.Towards, v.Exposition > 0 ? v.Exposition : Exposure * MathF.Pow(2, v.Clarte)); f[5] = new(l.Direct, l.Mie); for (int i = 0; i < 4; i++) f[6 + i] = l.SkyShape[i];
        f[10] = new(season.SnowDay, season.Leaves, season.Autumn, season.Grass); f[11] = new(season.Flow, season.Ice, Light.When.Sidereal, season.Mist); f[12] = new(l.Sun, l.SunHeight); f[13] = new(l.Moon, l.MoonLit); f[14] = new(w, h, v.Temps, v.Essai); for (int i = 0; i < 4; i++) f[15 + i] = new(B(i * 4), B(i * 4 + 1), B(i * 4 + 2), B(i * 4 + 3));
        float B(int i) => i < v.Briques.Length ? v.Briques[i] : 1;
        cb.BindDescriptorSets(VkPipelineBindPoint.Graphics, layout, 0, [sets[slot]], []); cb.BindPipeline(VkPipelineBindPoint.Graphics, sky); cb.Draw(3, 1, 0, 0); cb.BindPipeline(VkPipelineBindPoint.Graphics, ground); Triangles = 0; Draws = 0;
        Span<Vector3> planes = [Vector3.Normalize(ahead + right * fx), Vector3.Normalize(ahead - right * fx), Vector3.Normalize(ahead + up * fy), Vector3.Normalize(ahead - up * fy)]; var push = stackalloc int[8];
        void Square(int x, int y, int step, int cells, float skirt, bool far) { push[0] = x; push[1] = y; push[2] = step; push[3] = cells; ((float*)push)[4] = skirt; ((float*)push)[5] = far ? 1 : 0; cb.PushConstants(layout, Gpu.Both, 0, new ReadOnlySpan<byte>(push, 32)); int count = (cells + 2) * (cells + 2) * 6; cb.Draw(count, 1, 0, 0); Triangles += count / 3; Draws++; }
        foreach (var (x, y, low, high, error) in patches)
        {
            Vector3 centre = new Vector3(x - 2500 + Patch / 2f, 2500 - y - Patch / 2f, (low + high) / 2) - v.Eye; float radius = new Vector3(Patch / 2f, Patch / 2f, (high - low) / 2).Length() + 1; if (Vector3.Dot(centre, ahead) < -radius) continue;
            bool hidden = false; foreach (var p in planes) if (Vector3.Dot(centre, p) < -radius) { hidden = true; break; } if (hidden) continue;
            float distance = MathF.Max(centre.Length() - radius, 1f); int level = 0; while (level + 1 < Levels && error[level + 1] < v.ErreurPixels * pixel * distance) level++;
            Square(x, y, 1 << level, Patch >> level, 1f + error[Math.Min(level + 1, Levels - 1)] * 2, false);
        }
        for (int y = 0; y < Ground.FarSide - 1; y += 100) for (int x = 0; x < Ground.FarSide - 1; x += 100)
        {
            var c = new Vector3(x * 15 - 14250 - v.Eye.X, 14250 - y * 15 - v.Eye.Y, 0); bool hidden = Vector3.Dot(c, ahead) < -2400; foreach (var p in planes[..2]) if (Vector3.Dot(c, p) < -2400) hidden = true; if (!hidden) Square(x, y, 1, 100, 60, true);
        }
        void Ring(float gap, float from, float to, int vertices) { int n = (int)(2 * to / gap) + 2; push[0] = n; ((float*)push)[4] = gap; ((float*)push)[5] = from; ((float*)push)[6] = to; cb.PushConstants(layout, Gpu.Both, 0, new ReadOnlySpan<byte>(push, 32)); cb.Draw(n * n * vertices, 1, 0, 0); Triangles += n * n * vertices / 3; Draws++; }
        if (B(2) > 0) { cb.BindPipeline(VkPipelineBindPoint.Graphics, stones); Ring(0.11f, 0, 5, 60); Ring(0.20f, 0, 9, 60); Ring(0.55f, 0, 26, 60); Ring(1.7f, 0, 85, 60); }
        if (B(6) > 0)
        {
            cb.BindPipeline(VkPipelineBindPoint.Graphics, grass);
            foreach (var (gap, from, to) in new[] { (0.075f, 0f, 7f), (0.17f, 7f, 24f), (0.42f, 24f, 75f), (1.1f, 75f, 230f) }) Ring(gap, from, to, 15);
        }
        if (B(4) > 0 && B(5) <= 0.5f) { cb.BindPipeline(VkPipelineBindPoint.Graphics, crowns); push[0] = 12; push[1] = 9; ((float*)push)[5] = v.Degage; cb.PushConstants(layout, Gpu.Both, 0, new ReadOnlySpan<byte>(push, 32)); cb.Draw(12 * 9 * 6, treeCount, 0, 0); Triangles += 12 * 9 * 2 * treeCount; Draws++; }
        Spots = 0; if (B(4) > 0 && B(5) > 0.5f)
        {
            // far away a share of the spots is enough, each a little larger: they were shuffled for that
            cb.BindPipeline(VkPipelineBindPoint.Graphics, spots); const float edge = 64; var close = new List<(int First, int Count, float Distance)>();
            for (int k = 0; k < squares.Length; k++)
            {
                var (first, count, low, high, density) = squares[k]; if (count == 0) continue; var c = new Vector3(k % 79 * edge - 2500 + edge / 2, 2500 - k / 79 * edge - edge / 2, (low + high) / 2) - v.Eye; float radius = new Vector3(edge / 2, edge / 2, (high - low) / 2).Length() + 2; if (Vector3.Dot(c, ahead) < -radius) continue;
                bool hidden = false; foreach (var p in planes) if (Vector3.Dot(c, p) < -radius) { hidden = true; break; } if (hidden) continue;
                float distance = MathF.Max(c.Length() - radius, 1), share = Math.Clamp(MathF.Pow(1.1f / (distance * pixel * v.TachePixels), 2), 0.02f, density); int n = Math.Max(1, (int)(count * (share / density))); push[0] = first; ((float*)push)[4] = MathF.Min(MathF.Pow(share, -0.5f), 6); ((float*)push)[5] = v.Degage; ((float*)push)[6] = SprayReach; if (c.Length() - radius < SprayReach) close.Add((first, count, c.Length() - radius));
                cb.PushConstants(layout, Gpu.Both, 0, new ReadOnlySpan<byte>(push, 32)); cb.Draw(n * 6, 1, 0, 0); Spots += n; Draws++;
            }
            // near the eye the same laser points carry real leaves, and branches lead to them from the trunk
            void Near(int first, int count, int per, int vertices, float reach, int copies = 1, float from = 0) { push[0] = first; ((float*)push)[4] = from; push[1] = per; ((float*)push)[5] = v.Degage; ((float*)push)[6] = reach; ((float*)push)[7] = LeafReach; cb.PushConstants(layout, Gpu.Both, 0, new ReadOnlySpan<byte>(push, 32)); cb.Draw(count * vertices, copies, 0, 0); Triangles += count * vertices / 3 * copies; Draws++; }
            cb.BindPipeline(VkPipelineBindPoint.Graphics, limbs); Near(-1, 1, 0, 30, SprayReach, treeCount); foreach (var (first, count, away) in close) if (away < LimbReach) Near(first, count, 0, 42, LimbReach);
            cb.BindPipeline(VkPipelineBindPoint.Graphics, leaves); foreach (var (first, count, away) in close) { if (away < LeafReach) Near(first, count, Leaves, Leaves * 6, LeafReach); Near(first, count, Sprays, Sprays * 6, SprayReach, from: LeafReach); }
        }
        if (B(8) > 0)
        {
            // water last: it is drawn over what stands behind it, and hides nothing from the depth
            cb.BindPipeline(VkPipelineBindPoint.Graphics, water); for (int c = -1; c < packets.Length; c++) { int n = c < 0 ? Spray : packets[c]; push[0] = c; cb.PushConstants(layout, Gpu.Both, 0, new ReadOnlySpan<byte>(push, 32)); cb.Draw(n * 6, 1, 0, 0); Draws++; }
        }
    }

    public void Develop(CommandBuffer cb, int slot, float fade)
    {
        var push = stackalloc Vector4[] { new(Math.Clamp((-6 - Light.SunHeight) / 6, 0, 1), 0.10f, fade, 1.10f), new(Light.White, 0) }; cb.BindPipeline(VkPipelineBindPoint.Graphics, develop); cb.BindDescriptorSets(VkPipelineBindPoint.Graphics, lightPipe, 0, [lights[slot]], []); cb.PushConstants(lightPipe, Gpu.Both, 0, new ReadOnlySpan<byte>(push, 32)); cb.Draw(3, 1, 0, 0);
    }

    public void Dispose()
    {
        gpu.Resized -= Follow; gpu.Device.WaitIdle(); DropPipelines(); foreach (var t in moving) gpu.Drop(t); moving = []; held.Dispose();
    }
}
