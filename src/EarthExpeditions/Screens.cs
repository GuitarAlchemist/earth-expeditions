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

    public static readonly string[] CreditLines =
    [
        "Earth Expeditions, essai : Cirque de Gavarnie", "",
        "Relief, photo aérienne et occupation du sol : IGN, LiDAR HD, BD ORTHO, CoSIA, Licence Ouverte 2.0",
        "Relief hors de France : produced using Copernicus WorldDEM-30 © DLR e.V. 2010-2014 and © Airbus Defence and Space GmbH 2014-2018",
        "provided under COPERNICUS by the European Union and ESA; all rights reserved",
        "Couleurs du 24 juin 2023 : contient des données Copernicus Sentinel modifiées", "",
        "BRUTAL game development framework is Copyright (c) 2024 Ahwoo Limited.",
        "Parties du moteur adaptées de GuitarAlchemist/ga-brutal, HallSlice (MIT). Lettres : DejaVu Sans.",
        "Licences complètes : dossier LICENSES, NOTICE.txt et THIRD_PARTY.md, à côté du programme.",
    ];
    public static void Credits(Overlay o, (int Width, int Height) s)
    {
        float u = Unit(s), widest = CreditLines.Max(l => o.Measure(l, u)); if (widest > s.Width * 0.92f) u *= s.Width * 0.92f / widest; float y = s.Height / 2f - CreditLines.Length * u * 0.85f; foreach (var line in CreditLines) { o.Text(line, s.Width * 0.04f, y, u); y += u * 1.7f; }
    }

    public static void Status(Overlay o, (int Width, int Height) s, View v, Lighting l, bool help)
    {
        float u = Unit(s), x = u, y = s.Height - u * 4.1f; string light = l.Moonlit ? $"lune éclairée à {l.MoonLit * 100:0} %" : l.SunHeight < -0.6 ? "avant ou après le soleil" : string.Create(French, $"soleil à {l.SunHeight:0.0}°");
        string[] lines = [l.When.Local.ToString("d MMMM yyyy, H 'h' mm", French) + (l.When.Offset == 2 ? " (été), " : " (hiver), ") + light + (l.When == v.When ? "" : " …"), "Mesuré : relief (IGN, 1 m), place des arbres et des sols. Calculé : soleil, ombres, ciel.", "Supposé : date de la neige, des feuilles et de l'eau, pierres et bancs fins."];
        o.Panel(0, y - u * 0.5f, lines.Max(t => o.Measure(t, u)) + 2 * u, u * 4.7f, 0.45f); foreach (var t in lines) { o.Text(t, x, y, u); y += u * 1.25f; }
        if (!help) return; string[] keys = ["W A S D Q E : voler (Maj : vite)   flèches : regarder", "+ et - : heure   Page haut et bas : mois   N : quatre saisons", "Tab : vue   B : briques   T : textes   F1 : crédits   H : cacher"];
        y = u * 0.6f; o.Panel(0, 0, keys.Max(t => o.Measure(t, u)) + 2 * u, u * 4.7f, 0.45f); foreach (var t in keys) { o.Text(t, x, y, u); y += u * 1.25f; }
    }
}
