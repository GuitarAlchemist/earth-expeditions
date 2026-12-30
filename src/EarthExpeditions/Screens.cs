namespace EarthExpeditions;

/// <summary>Where the app's few words go on the screen: the framework's logo, the credits, the date and hour, the telescope. The words are in Texts.</summary>
internal static class Screens
{
    private static float Unit((int Width, int Height) s) => Math.Max(13, s.Height / 48f);
    private static void Centre(Overlay o, string t, float x, float y, float size, float alpha = 1) => o.Text(t, x - o.Measure(t, size) / 2, y, size, alpha);
    private static float Lines(Overlay o, string[] lines, float x, float y, float u, float alpha = 0.45f) { o.Panel(0, y - u * 0.5f, lines.Max(t => o.Measure(t, u)) + 2 * x, u * (lines.Length * 1.25f + 0.95f), alpha); foreach (var t in lines) { o.Text(t, x, y, u); y += u * 1.25f; } return y; }

    public static void Framework(Overlay o, (int Width, int Height) s, float alpha) => o.Logo(s.Width / 2f, s.Height / 2f, s.Width * 0.5f, alpha);
    public static void Loading(Overlay o, (int Width, int Height) s) { Centre(o, "Earth Expeditions", s.Width / 2f, s.Height * 0.42f, Unit(s) * 2.4f); Centre(o, Texts.PlaceName, s.Width / 2f, s.Height * 0.50f, Unit(s) * 1.2f, 0.8f); }

    public static void Credits(Overlay o, (int Width, int Height) s)
    {
        var all = Texts.Credits; float u = Unit(s), widest = all.Max(l => o.Measure(l, u)); if (widest > s.Width * 0.92f) u *= s.Width * 0.92f / widest; float y = s.Height / 2f - all.Length * u * 0.85f; foreach (var line in all) { o.Text(line, s.Width * 0.04f, y, u); y += u * 1.7f; }
    }

    /// <summary>The marks of the telescope and what it is aimed at. The distance stops at the bare ground of the survey.</summary>
    public static void Glass(Overlay o, (int Width, int Height) s, View v, float limit, Scope.Sight seen, bool live)
    {
        float cx = s.Width / 2f, cy = s.Height / 2f, u = Unit(s), t = MathF.Max(1, s.Height / 700f), gap = u * 0.6f, arm = s.Height * 0.10f; var amber = new System.Numerics.Vector3(.85f, .59f, .32f); o.Tube(s.Width, s.Height);
        foreach (var (x, y, w, h) in new[] { (cx - gap - arm, cy - t / 2, arm, t), (cx + gap, cy - t / 2, arm, t), (cx - t / 2, cy - gap - arm, t, arm), (cx - t / 2, cy + gap, t, arm) }) o.Mark(x, y, w, h, amber, 0.8f);
        for (int i = 1; i <= 4; i++) { float d = gap + arm * i / 4, m = u * (i == 4 ? 0.35f : 0.2f); foreach (int k in new[] { -1, 1 }) { o.Mark(cx + k * d - t / 2, cy - m, t, 2 * m, amber, 0.8f); o.Mark(cx - m, cy + k * d - t / 2, 2 * m, t, amber, 0.8f); } }
        Lines(o, Texts.Glass(v.Lunette, Scope.North(v), v.El, seen.Metres, seen.Pitch, limit, live), u, u * 0.8f, u);
    }

    public static void Status(Overlay o, (int Width, int Height) s, View v, Lighting l, bool help, bool starter)
    {
        float u = Unit(s); var all = Texts.Status(l.When, l.When != v.When, l.SunHeight, l.Moonlit, l.MoonLit, starter); Lines(o, all, u, s.Height - u * (all.Length * 1.25f + 0.35f), u);
        if (help && v.Lunette <= 0) Lines(o, Texts.Keys, u, u * 0.6f, u);
    }

    /// <summary>One line in the middle, for a moment.</summary>
    public static void Note(Overlay o, (int Width, int Height) s, string text) { float u = Unit(s) * 1.2f, w = o.Measure(text, u); o.Panel((s.Width - w) / 2 - u, s.Height * 0.72f - u * 0.5f, w + 2 * u, u * 2.1f, 0.55f); Centre(o, text, s.Width / 2f, s.Height * 0.72f, u); }
}
