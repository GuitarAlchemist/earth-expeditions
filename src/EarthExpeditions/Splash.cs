using System.Diagnostics;
using System.Security.Cryptography;
using Brutal.GlfwApi;

namespace EarthExpeditions;

/// <summary>The BRUTAL logo at start, as its licence asks: the official file, unaltered, for three seconds of frames that really reached the screen.
/// Captures go through it too. Only a developer build (-p:Developer=true) may hide its window and skip it.</summary>
internal static class Splash
{
    public const string LogoFile = "LOGO_BRUTAL_WHT.png", LogoSha = "59768c2ab60fc835af29b1d686e5a76604e959fb4e84adf2bfb7fd26e7355d0c"; public const double Still = 3, Fade = 0.4;
#if DEVELOPER
    public const bool MayHide = true;
#else
    public const bool MayHide = false;
#endif

    /// <summary>The bytes that were checked, for the decoder: the file is never opened a second time.</summary>
    public static byte[] CheckedLogo(string? folder = null)
    {
        var path = Path.Combine(folder ?? Path.Combine(AppContext.BaseDirectory, "branding"), LogoFile); if (!File.Exists(path)) throw new InvalidDataException($"The BRUTAL logo is missing: run tools/get-logo, then build again");
        using var file = File.OpenRead(path); var bytes = file.Length > 1 << 20 ? [] : new byte[file.Length]; file.ReadExactly(bytes); return Convert.ToHexStringLower(SHA256.HashData(bytes)) == LogoSha ? bytes : throw new InvalidDataException("The BRUTAL logo is not the official file");
    }

    /// <summary>Counts time only between two frames that were both shown, a tenth of a second at most each: a hidden or stalled window adds nothing.</summary>
    public sealed class Counter { private double? last; public double Seconds { get; private set; } public void Frame(double now, bool shown) { if (shown && last is { } l) Seconds += Math.Clamp(now - l, 0, 0.1); last = shown ? now : null; } }

    /// <summary>False if the visitor closed the window meanwhile.</summary>
    public static bool Show(GlfwWindow window, Gpu gpu, Overlay words, bool hidden)
    {
        if (!hidden)
        {
            var clock = Stopwatch.StartNew(); var counter = new Counter(); const double whole = Still + 2 * Fade;
            while (counter.Seconds < whole) { Glfw.PollEvents(); if (window.ShouldClose) return false; double s = counter.Seconds; words.Clear(); Screens.Framework(words, gpu.Size, (float)Math.Clamp(Math.Min(s / Fade, (whole - s) / Fade), 0, 1)); bool shown = gpu.Ready() && gpu.Draw(null, words.Draw, null); counter.Frame(clock.Elapsed.TotalSeconds, shown); if (!shown) Thread.Sleep(10); }
            Console.WriteLine($"BRUTAL logo shown, {Still} s still");
        }
        words.Clear(); Screens.Loading(words, gpu.Size); if (gpu.Ready()) gpu.Draw(null, words.Draw, null); return true;
    }
}
