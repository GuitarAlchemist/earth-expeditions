using System.Runtime.InteropServices;

namespace EarthExpeditions;

/// <summary>Slopes and smaller copies of the maps, worked out when a place opens: each point is the mean of those it covers.</summary>
internal static class Reductions
{
    /// <summary>East and north parts of the upright of the ground at each metre, as signed fractions of 32767.</summary>
    public static short[] Slopes(float[] h, int n)
    {
        var o = new short[n * n * 2];
        Parallel.For(0, n, j => { for (int i = 0; i < n; i++) { float gx = (h[j * n + Math.Min(i + 1, n - 1)] - h[j * n + Math.Max(i - 1, 0)]) * 0.5f, gy = (h[Math.Max(j - 1, 0) * n + i] - h[Math.Min(j + 1, n - 1) * n + i]) * 0.5f, l = 32767 / MathF.Sqrt(gx * gx + gy * gy + 1); int k = (j * n + i) * 2; o[k] = (short)MathF.Round(-gx * l); o[k + 1] = (short)MathF.Round(-gy * l); } }); return o;
    }

    public static byte[] Signed(short[] a, int n) => MemoryMarshal.AsBytes(Chain(a, n, 2, (s, c) => (short)MathF.Round((float)s / c)).AsSpan()).ToArray();
    public static byte[] Bytes(byte[] a, int n) => Chain(a, n, 4, (s, c) => (byte)((s + c / 2) / c));

    private static T[] Chain<T>(T[] first, int n, int channels, Func<int, int, T> mean) where T : unmanaged, System.Numerics.IBinaryInteger<T>
    {
        long all = 0; for (int s = n; ; s = Math.Max(1, s / 2)) { all += (long)s * s * channels; if (s == 1) break; } var o = new T[all]; first.CopyTo(o, 0); long at = 0;
        for (int s = n; s > 1;)
        {
            int m = Math.Max(1, s / 2); long to = at + (long)s * s * channels, from = at; int side = s;
            Parallel.For(0, m, j => { int y0 = j * side / m, y1 = Math.Max(y0 + 1, (j + 1) * side / m); for (int i = 0; i < m; i++) { int x0 = i * side / m, x1 = Math.Max(x0 + 1, (i + 1) * side / m), count = (y1 - y0) * (x1 - x0); for (int c = 0; c < channels; c++) { int sum = 0; for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) sum += int.CreateChecked(o[from + ((long)y * side + x) * channels + c]); o[to + ((long)j * m + i) * channels + c] = mean(sum, count); } } });
            at = to; s = m;
        }
        return o;
    }
}
