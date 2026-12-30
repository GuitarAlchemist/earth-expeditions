using System.Globalization;

namespace EarthExpeditions;

/// <summary>The app's few words: the framework's logo, the credits, the date and hour, and what is measured or supposed.</summary>
internal static class Screens
{
    private static readonly CultureInfo French = Make();
    private static CultureInfo Make() { var c = (CultureInfo)CultureInfo.InvariantCulture.Clone(); c.DateTimeFormat.MonthGenitiveNames = c.DateTimeFormat.MonthNames = ["janvier", "février", "mars", "avril", "mai", "juin", "juillet", "août", "septembre", "octobre", "novembre", "décembre", ""]; c.NumberFormat.NumberDecimalSeparator = ","; return c; }
    private static float Unit((int Width, int Height) s) => Math.Max(13, s.Height / 48f);
    private static void Centre(Overlay o, string t, float x, float y, float size, float alpha = 1) => o.Text(t, x - o.Measure(t, size) / 2, y, size, alpha);

    public static void Framework(Overlay o, (int Width, int Height) s, float alpha) => o.Logo(s.Width / 2f, s.Height / 2f, s.Width * 0.5f, alpha);
    public static void Loading(Overlay o, (int Width, int Height) s) { Centre(o, "Earth Expeditions", s.Width / 2f, s.Height * 0.42f, Unit(s) * 2.4f); Centre(o, "Cirque de Gavarnie", s.Width / 2f, s.Height * 0.50f, Unit(s) * 1.2f, 0.8f); }

    public static void Credits(Overlay o, (int Width, int Height) s)
    {
        float u = Unit(s), widest = Credit.Lines.Max(l => o.Measure(l, u)); if (widest > s.Width * 0.92f) u *= s.Width * 0.92f / widest; float y = s.Height / 2f - Credit.Lines.Length * u * 0.85f; foreach (var line in Credit.Lines) { o.Text(line, s.Width * 0.04f, y, u); y += u * 1.7f; }
    }

    /// <summary>The marks of the telescope and what it is aimed at. Azimuth from true north; the distance stops at the bare ground of the survey.</summary>
    public static void Glass(Overlay o, (int Width, int Height) s, View v, float limit, Scope.Sight seen, bool live)
    {
        float cx = s.Width / 2f, cy = s.Height / 2f, u = Unit(s), t = MathF.Max(1, s.Height / 700f), gap = u * 0.6f, arm = s.Height * 0.10f; var amber = new System.Numerics.Vector3(.85f, .59f, .32f); o.Tube(s.Width, s.Height);
        foreach (var (x, y, w, h) in new[] { (cx - gap - arm, cy - t / 2, arm, t), (cx + gap, cy - t / 2, arm, t), (cx - t / 2, cy - gap - arm, t, arm), (cx - t / 2, cy + gap, t, arm) }) o.Mark(x, y, w, h, amber, 0.8f);
        for (int i = 1; i <= 4; i++) { float d = gap + arm * i / 4, m = u * (i == 4 ? 0.35f : 0.2f); foreach (int k in new[] { -1, 1 }) { o.Mark(cx + k * d - t / 2, cy - m, t, 2 * m, amber, 0.8f); o.Mark(cx - m, cy + k * d - t / 2, 2 * m, t, amber, 0.8f); } }
        float north = (v.Az - (float)Moment.GridTurn + 720) % 360; string far = seen.Hit ? seen.Metres >= 1000 ? string.Create(French, $"{seen.Metres / 1000:0.00} km") : $"{seen.Metres:0} m" : "";
        string[] lines = [string.Create(French, $"Lunette × {v.Lunette:0.0}"), string.Create(French, $"Azimut {north:0.0}°, hauteur {v.El:+0.0;-0.0;0.0}°"), seen.Hit ? $"Sol à {far}, mesuré tous les {seen.Pitch:0} m" : "Ciel, ou hors du relief",
            !seen.Hit ? "" : v.Lunette > limit * 1.01f ? string.Create(French, $"Au-delà de × {limit:0} : rien de plus n'est mesuré") : string.Create(French, $"Limite utile ici : × {limit:0}"), live ? "Molette : zoom   bouton droit ou flèches : viser" : "", live ? "L : dépasser la limite   Échap : revenir" : ""];
        float x0 = u, y0 = u * 0.8f; o.Panel(0, 0, lines.Max(l => o.Measure(l, u)) + 2 * u, u * (lines.Count(l => l != "") * 1.25f + 1.4f), 0.45f); foreach (var l in lines.Where(l => l != "")) { o.Text(l, x0, y0, u); y0 += u * 1.25f; }
    }

    public static void Status(Overlay o, (int Width, int Height) s, View v, Lighting l, bool help)
    {
        float u = Unit(s), x = u, y = s.Height - u * 4.1f; string light = l.Moonlit ? $"lune éclairée à {l.MoonLit * 100:0} %" : l.SunHeight < -0.6 ? "avant ou après le soleil" : string.Create(French, $"soleil à {l.SunHeight:0.0}°");
        string[] lines = [l.When.Local.ToString("d MMMM yyyy, H 'h' mm", French) + (l.When.Offset == 2 ? " (été), " : " (hiver), ") + light + (l.When == v.When ? "" : " …"), "Mesuré : relief (IGN, 1 m), place des arbres et des sols. Calculé : soleil, ombres, ciel.", "Supposé : date de la neige, des feuilles et de l'eau, pierres et bancs fins."];
        o.Panel(0, y - u * 0.5f, lines.Max(t => o.Measure(t, u)) + 2 * u, u * 4.7f, 0.45f); foreach (var t in lines) { o.Text(t, x, y, u); y += u * 1.25f; }
        if (!help || v.Lunette > 0) return; string[] keys = ["W A S D Q E : voler (Maj : vite)   flèches : regarder", "+ et - : heure   Page haut et bas : mois   N : quatre saisons", "Tab : vue   B : briques   T : textes   O ou molette : lunette   F1 : crédits   H : cacher"];
        y = u * 0.6f; o.Panel(0, 0, keys.Max(t => o.Measure(t, u)) + 2 * u, u * 4.7f, 0.45f); foreach (var t in keys) { o.Text(t, x, y, u); y += u * 1.25f; }
    }
}
