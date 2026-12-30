using System.Numerics;
using System.Runtime.InteropServices;

namespace EarthExpeditions;

/// <summary>All the light of one moment, worked out from the relief and the date: nothing is stored per hour.</summary>
internal sealed class Lighting
{
    public required Moment When; public required float Haze; public required Vector3 Towards, Direct, SkyMean; public required float Mie, SunHeight, MoonLit; public required bool Moonlit; public required Vector3 Sun, Moon;
    public required Half[] Sky; public required Half[] Shade, ShadeFar, Bounce; public required int ShadeSide, FarSide, BounceSide; public required Vector4[] SkyShape; public double Milliseconds; public Vector3 White = Vector3.One; public float Lit;
    /// <summary>What every light was multiplied by at night, so that the maps' half floats still hold it. 1 by day.</summary>
    public float Lift = 1;

    private static readonly Dictionary<float, Air> airs = [];
    private static Air AirOf(float haze) { lock (airs) return airs.TryGetValue(haze, out var a) ? a : airs[haze] = new Air(haze); }

    /// <param name="step">metres between two points of the shade map: 1 for a still, 2 while moving</param>
    public static Lighting Make(Ground g, Moment when, float haze, int step)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew(); var air = AirOf(haze); var (saz, sh) = when.Sun(); var (maz, mh, lit) = when.Moon(); const float height = 1600;
        Vector3 sun = Moment.Towards(saz, sh), moon = Moment.Towards(maz, mh); var sky = air.Dome(height, sun);
        // full moon: about 1/400 000 of the sun's light; the part lit counts more than in proportion, for the moon has no soft edge
        float moonShare = 2.5e-6f * MathF.Pow((float)lit, 2.2f); if (mh > -2) { var second = air.Dome(height, moon); for (int i = 0; i < sky.Length; i++) sky[i] += second[i] * moonShare; }
        var night = new Vector3(0.7f, 0.9f, 1.15f) * 6e-10f; for (int i = 0; i < sky.Length; i++) sky[i] += night; // glow of the air and stars, order of magnitude only
        var direct = sh > -0.6 ? air.Through(height, sun.Z) : default; bool byMoon = sh < -4 && mh > 0; var towards = byMoon ? moon : sun; if (byMoon) direct = air.Through(height, moon.Z) * moonShare * new Vector3(1, 0.96f, 0.88f);
        float faint = direct.Y; foreach (var c in sky) faint = MathF.Max(faint, c.Y); float lift = Math.Clamp(0.02f / faint, 1, 3e7f); if (lift > 1) { direct *= lift; for (int i = 0; i < sky.Length; i++) sky[i] *= lift; }
        // the sky as a mean and a slope in each direction: what a slope that sees only part of it needs
        Vector3 mean = default; var shape = new Vector3[4]; float whole = 0;
        for (int j = Air.SkyH / 2; j < Air.SkyH; j++) for (int i = 0; i < Air.SkyW; i++) { var (el, az, w) = Air.Cell(i, j); var c = sky[j * Air.SkyW + i]; mean += c * w; whole += w; shape[0] += c * w; shape[1] += c * (w * 2 * MathF.Cos(el) * MathF.Sin(az)); shape[2] += c * (w * 2 * MathF.Cos(el) * MathF.Cos(az)); shape[3] += c * (w * 8 * (MathF.Sin(el) - 0.5f)); }
        mean /= whole; for (int k = 0; k < 4; k++) shape[k] *= (k == 0 ? 1f : 1.5f) / whole;
        int side = (Ground.Side - 1) / step + 1; var shade = Sweep(g, towards, side, step, 2500, true); const int farSide = 1001; var far = Sweep(g, towards, farSide, 30, 15000, false);
        var (bounce, bounceSide) = Rebound(g, towards, direct, mean, shade, side, step);
        // white balance: most of the way to the mean light on the ground within 2 km, the share a camera left on automatic takes
        int sunny = 0, seen = 0; for (int j = side / 10; j < side * 9 / 10; j += 40 / step) for (int i = side / 10; i < side * 9 / 10; i += 40 / step) { seen++; if ((float)shade[(j * side + i) * 2] <= 0) sunny++; }
        float share = (float)sunny / seen; var all = direct * (MathF.Max(towards.Z, 0.1f) * (0.04f + 0.96f * share)) + mean * (MathF.PI * 0.7f); float grey = Vector3.Dot(all, new(0.2126f, 0.7152f, 0.0722f)); float take = (0.95f - 0.2f * share) * (1 - 0.55f * Math.Clamp((1 - (float)sh) / 6, 0, 1)); /* after sunset the eye keeps the blue of dusk */ var white = new Vector3(MathF.Pow(grey / all.X, take), MathF.Pow(grey / all.Y, take), MathF.Pow(grey / all.Z, take)); white /= Vector3.Dot(white, new(0.2126f, 0.7152f, 0.0722f));
        return new Lighting { When = when, Haze = haze, White = white, Lit = share, Lift = lift, Towards = towards, Direct = direct, SkyMean = mean, Mie = air.Mie, SunHeight = (float)sh, MoonLit = (float)lit, Moonlit = byMoon, Sun = sun, Moon = moon, Sky = Pack(sky), Shade = shade, ShadeSide = side, ShadeFar = far, FarSide = farSide, Bounce = bounce, BounceSide = bounceSide, SkyShape = [.. shape.Select(s => new Vector4(s, 0))], Milliseconds = clock.Elapsed.TotalMilliseconds };
    }

    private static Half[] Pack(Vector3[] a) { var h = new Half[a.Length * 4]; for (int i = 0; i < a.Length; i++) { h[i * 4] = (Half)a[i].X; h[i * 4 + 1] = (Half)a[i].Y; h[i * 4 + 2] = (Half)a[i].Z; h[i * 4 + 3] = Half.One; } return h; }

    /// <summary>For each point, the height under which mountains and trees hide the light, above the ground, and how far the obstacle is.
    /// One pass along each line that runs with the light: exact, whatever the distance.</summary>
    private static Half[] Sweep(Ground g, Vector3 to, int side, float step, float half, bool trees)
    {
        float flat = MathF.Max(new Vector2(to.X, to.Y).Length(), 1e-4f), ux = to.X / flat, uy = to.Y / flat, vx = -uy, vy = ux, climb = MathF.Max(to.Z, 0.002f) / flat, reach = half * 1.4145f; int length = (int)(2 * reach / step) + 3; var high = new float[length * length]; var away = new float[length * length]; float before = trees ? 13000 : 6000;
        Parallel.For(0, length, l =>
        {
            float w = (l - length / 2) * step, p = -1e9f, q = 0; const float coarse = 30;
            for (float t = reach + before; t > reach; t -= coarse) { float x = ux * t + vx * w, y = uy * t + vy * w; p -= coarse * climb; q += coarse; if (MathF.Abs(x) > 14900 || MathF.Abs(y) > 14900) continue; float z = g.Height(x, y); if (z > p) { p = z; q = 0; } }
            // the obstacle stands more than two steps away, or a slope would shade itself
            float h0 = -1e9f, h1 = -1e9f, h2 = -1e9f; float drop = 3 * step * climb;
            for (int k = 0; k < length; k++)
            {
                float t = reach - k * step, x = ux * t + vx * w, y = uy * t + vy * w; p -= step * climb; q += step; if (h0 - drop > p) { p = h0 - drop; q = 3 * step; }
                h0 = h1; h1 = h2; h2 = MathF.Abs(x) > half + 40 || MathF.Abs(y) > half + 40 ? -1e9f : g.Height(x, y) + (trees ? g.Canopy(x, y) : 0); high[l * length + k] = p; away[l * length + k] = q;
            }
        });
        var o = new Half[side * side * 2];
        Parallel.For(0, side, j =>
        {
            for (int i = 0; i < side; i++)
            {
                float x = i * step - half, y = half - j * step, k = (reach - (x * ux + y * uy)) / step, l = (x * vx + y * vy) / step + length / 2; int a = Math.Clamp((int)k, 0, length - 2), b = Math.Clamp((int)l, 0, length - 2); k -= a; l -= b;
                float Mix(float[] m) => (m[b * length + a] * (1 - k) + m[b * length + a + 1] * k) * (1 - l) + (m[(b + 1) * length + a] * (1 - k) + m[(b + 1) * length + a + 1] * k) * l;
                o[(j * side + i) * 2] = (Half)Math.Clamp(Mix(high) - g.Height(x, y), -800, 3000); o[(j * side + i) * 2 + 1] = (Half)MathF.Min(Mix(away), 20000);
            }
        }); return o;
    }

    /// <summary>Light sent back by the lit ground around, every 40 m, spread over 400 m and over the basin. It fills the shade of a wall that faces a sunny one.</summary>
    private static (Half[], int) Rebound(Ground g, Vector3 to, Vector3 direct, Vector3 sky, Half[] shade, int side, int step)
    {
        const int n = 126; var a = new Vector3[n * n];
        Parallel.For(0, n, j => { for (int i = 0; i < n; i++) { Vector3 s = default; for (int k = 0; k < 16; k++) { float x = Math.Clamp(i * 40 - 2500 + (k % 4 - 1.5f) * 10, -2490, 2490), y = Math.Clamp(2500 - j * 40 + (k / 4 - 1.5f) * 10, -2490, 2490); var m = g.Normal(x, y, 3); int u = (int)((x + 2500) / step), v = (int)((2500 - y) / step); bool lit = (float)shade[(v * side + u) * 2] <= 0; s += (lit ? direct * MathF.Max(0, Vector3.Dot(m, to)) : default) + sky * (MathF.PI * 0.6f); } a[j * n + i] = s / 16; } });
        // near ground for a half, the whole basin for the other: across a cirque, a sunny wall lights the shade a kilometre away
        Vector3[] Spread(Vector3[] from, int passes) { for (int pass = 0; pass < passes; pass++) { var b = new Vector3[n * n]; const int r = 5; var last = from; Parallel.For(0, n, j => { for (int i = 0; i < n; i++) { Vector3 s = default; float w = 0; for (int y = -r; y <= r; y++) for (int x = -r; x <= r; x++) { int u = i + x, v = j + y; if (u < 0 || v < 0 || u >= n || v >= n) continue; float q = MathF.Exp(-(x * x + y * y) / 12f); s += last[v * n + u] * q; w += q; } b[j * n + i] = s / w; } }); from = b; } return from; }
        var close = Spread(a, 2); var basin = Spread(close, 14); for (int i = 0; i < a.Length; i++) a[i] = (close[i] + basin[i]) / 2;
        return (Pack(a), n);
    }
}

/// <summary>The measured relief and canopy, read by the light and by the eye. Never written.</summary>
internal sealed class Ground
{
    public const int Side = 5001, FarSide = 2001, CanopySide = 2501; public readonly float[] Near, Far; private readonly byte[] canopy;
    public Ground(Pack pack)
    {
        Near = Read(pack, "hauteur.r32f"); Far = Read(pack, "loin.r32f"); canopy = pack.Read("canopee.r8");
    }
    /// <summary>A made-up relief, for the checks.</summary>
    public Ground(float[] near, float[] far, byte[] canopy) { Near = near; Far = far; this.canopy = canopy; }
    private static float[] Read(Pack pack, string name) => MemoryMarshal.Cast<byte, float>(pack.Read(name)).ToArray();
    private static float Bilinear(float[] h, int n, float a, float b) { a = Math.Clamp(a, 0, n - 1.001f); b = Math.Clamp(b, 0, n - 1.001f); int i = (int)a, j = (int)b, k = j * n + i; a -= i; b -= j; return (h[k] * (1 - a) + h[k + 1] * a) * (1 - b) + (h[k + n] * (1 - a) + h[k + n + 1] * a) * b; }
    public float Height(float x, float y) => MathF.Abs(x) < 2499.5f && MathF.Abs(y) < 2499.5f ? Bilinear(Near, Side, x + 2500, 2500 - y) : Bilinear(Far, FarSide, (x + 15000) / 15, (15000 - y) / 15);
    public Vector3 Normal(float x, float y, float e) => Vector3.Normalize(new((Height(x - e, y) - Height(x + e, y)) / (2 * e), (Height(x, y - e) - Height(x, y + e)) / (2 * e), 1));
    /// <summary>Height of the trees in metres, four fifths of it: light passes through their tops.</summary>
    public float Canopy(float x, float y) { int i = (int)((x + 2500) / 2 + 0.5f), j = (int)((2500 - y) / 2 + 0.5f); return i < 0 || j < 0 || i >= CanopySide || j >= CanopySide ? 0 : canopy[j * CanopySide + i] * 0.2f; }
}
