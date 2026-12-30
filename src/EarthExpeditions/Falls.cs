using System.Numerics;

namespace EarthExpeditions;

/// <summary>The list of waterfalls: counts, extent, two entries per fall, the points it passes, the places of spray, then paths of water every quarter of a second.</summary>
internal static class Falls
{
    /// <summary>True when every index the shaders will follow stays inside the list.</summary>
    public static bool Sound(ReadOnlySpan<Vector4> e)
    {
        if (e.Length < 3 || !Count(e[0].X, 1, 64) || !Count(e[0].Y, 2, 4096) || !Count(e[0].Z, 1, 256) || !(e[0].W is > 0.01f and < 10)) return false; int falls = (int)e[0].X, points = 2 + 2 * falls, paths = points + (int)e[0].Y + (int)e[0].Z; if (paths > e.Length) return false;
        for (int f = 0; f < falls; f++)
        {
            var (a, b) = (e[2 + 2 * f], e[3 + 2 * f]); if (!Count(a.X, paths, e.Length) || !Count(a.Y, 1, 4096) || !Count(a.Z, 2, 4096) || (long)a.X + (long)a.Y * (long)a.Z > e.Length || !(a.W is > 0 and <= 1)) return false;
            if (!Count(b.X, points, paths) || !Count(b.Y, 2, 4096) || (int)b.X + (int)b.Y > points + (int)e[0].Y || !(b.Z is > 0 and < 100) || !(b.W is > 0.1f and < 1000)) return false;
        }
        return true;
    }
    /// <summary>The middle of the first fall of the list, the Grande Cascade: halfway along the points it passes.</summary>
    public static Vector3 Middle(ReadOnlySpan<Vector4> e) { int from = (int)e[3].X, count = (int)e[3].Y; var p = e[from + count / 2]; return new(p.X, p.Y, p.Z); }
    private static bool Count(float v, int least, int most) => v >= least && v <= most && v == MathF.Floor(v);
}
