using System.Globalization;

namespace EarthExpeditions;

/// <summary>Every word a visitor can read, in French and in English side by side: neither can be written without the other.
/// Nothing here draws, so that a check can read it all.</summary>
internal static class Texts
{
    public static bool French { get; set; } = true;
    public static string Of(string french, string english) => French ? french : english;

    private static CultureInfo Make(string[] months, string comma) { var c = (CultureInfo)CultureInfo.InvariantCulture.Clone(); c.DateTimeFormat.MonthGenitiveNames = c.DateTimeFormat.MonthNames = [.. months, ""]; c.NumberFormat.NumberDecimalSeparator = comma; return c; }
    private static readonly CultureInfo Fr = Make(["janvier", "février", "mars", "avril", "mai", "juin", "juillet", "août", "septembre", "octobre", "novembre", "décembre"], ","), En = Make(["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"], ".");
    private static CultureInfo Now => French ? Fr : En;
    private static string Say(string french, string english, params object[] values) => string.Format(Now, Of(french, english), values);

    /// <summary>fr or en, from what was asked for, else what was kept, else the computer's own language. French when nothing says.</summary>
    public static bool Chosen(string? asked, string? kept, string? system) => (asked ?? kept ?? system) is not { Length: >= 2 } l || !l.StartsWith("en", StringComparison.OrdinalIgnoreCase) && (asked is not null || kept is not null || l.StartsWith("fr", StringComparison.OrdinalIgnoreCase) || l is "C" or "POSIX");

    /// <summary>Eight winds. West is O in French and W in English; the telescope's key O is another matter and never changes.</summary>
    public static string Wind(double degrees) { string[] all = French ? ["N", "NE", "E", "SE", "S", "SO", "O", "NO"] : ["N", "NE", "E", "SE", "S", "SW", "W", "NW"]; return all[(int)Math.Round((degrees % 360 + 360) % 360 / 45) % 8]; }

    public static string PlaceName => "Cirque de Gavarnie";
    public static string Season(int ready) => ready switch { 0 => Of("Hiver, matin", "Winter, morning"), 1 => Of("Printemps, aube", "Spring, dawn"), 2 => Of("Été, midi", "Summer, noon"), _ => Of("Automne, fin de journée", "Autumn, late afternoon") };
    public static string Date(Moment m) => m.Local.ToString(Of("d MMMM yyyy, H 'h' mm", "d MMMM yyyy, HH:mm"), Now) + (m.Offset == 2 ? Of(" (heure d'été)", " (summer time)") : Of(" (heure d'hiver)", " (winter time)"));

    public static string[] Status(Moment shown, bool settling, double sun, bool moonlit, double moon, bool starter)
    {
        string light = moonlit ? Say("lune éclairée à {0:0} %", "moon {0:0} % lit", moon * 100) : sun < -0.6 ? Of("avant ou après le soleil", "before or after the sun") : Say("soleil à {0:0.0}° de haut", "sun {0:0.0}° up", sun);
        List<string> all = [Date(shown) + ", " + light + (settling ? " …" : ""), Of("Mesuré : relief (IGN, 1 m), place des arbres et des sols. Calculé : soleil, ombres, ciel.", "Measured: relief (IGN, 1 m), where trees and soils are. Worked out: sun, shade, sky."), Of("Supposé : date de la neige, des feuilles et de l'eau, pierres et bancs fins.", "Assumed: dates of snow, leaves and water, stones and thin rock beds.")];
        if (starter) all.Add(Of("Version de départ : loin de Bellevue, un point de feuillage sur quatre ; sans le grain de la photo aérienne.", "Starter version: far from Bellevue, one leaf spot in four; without the grain of the aerial photograph.")); return [.. all];
    }

    public static string[] Keys => French
        ? ["W A S D Q E : voler (Maj : vite)   flèches : regarder   Tab : vue suivante", "+ et - : heure   Page haut et bas : mois   N : quatre saisons", "O ou molette : lunette   G : Grande Cascade   F2 : English", "B : briques   T : textes   F1 : crédits   H : cacher cette aide   Échap : quitter"]
        : ["W A S D Q E: fly (Shift: fast)   arrows: look   Tab: next view", "+ and -: hour   Page Up and Down: month   N: four seasons", "O or wheel: telescope   G: Grande Cascade   F2: français", "B: bricks   T: words   F1: credits   H: hide this help   Esc: leave"];

    /// <summary>What the telescope is aimed at. Azimuth from true north. One and the same ray gives all three numbers, whatever the power.</summary>
    public static string[] Glass(float power, double north, double height, float metres, float pitch, float limit, bool live)
    {
        bool hit = metres > 0; string far = metres >= 1000 ? string.Format(Now, "{0:0.00} km", metres / 1000) : string.Format(Now, "{0:0} m", metres);
        List<string> all = [Say("Lunette × {0:0.0}", "Telescope × {0:0.0}", power), Say("Azimut {0:0.0}° {1}   hauteur {2:+0.0;-0.0;0.0}°", "Azimuth {0:0.0}° {1}   elevation {2:+0.0;-0.0;0.0}°", north, Wind(north), height), hit ? Say("Sol à {0}, mesuré tous les {1:0} m", "Ground at {0}, measured every {1:0} m", far, pitch) : Of("Ciel, ou hors du relief : aucune distance", "Sky, or beyond the relief: no distance")];
        if (hit) all.Add(power > limit * 1.01f ? Say("Au-delà de × {0:0} : rien de plus n'est mesuré", "Past × {0:0}: nothing more is measured", limit) : Say("Limite utile ici : × {0:0}", "Useful limit here: × {0:0}", limit));
        if (live) all.AddRange([Of("Molette ou + et - : zoom   bouton droit ou flèches : viser", "Wheel or + and -: zoom   right button or arrows: aim"), Of("Un cran de plus en arrière, O ou Échap : revenir   L : dépasser la limite", "One more notch back, O or Esc: return   L: go past the limit")]); return [.. all];
    }

    public static string Hidden => Of("La Grande Cascade est cachée par le relief depuis cet endroit", "The Grande Cascade is hidden by the relief from this place");

    public static string[] Credits => French
        ? [
            "Earth Expeditions, essai : Cirque de Gavarnie", "",
            "Relief, photo aérienne et occupation du sol : IGN, LiDAR HD (vols de 2021), BD ORTHO (lue en 2026), CoSIA (2021-2023), Licence Ouverte 2.0",
            "Relief hors de France : produced using Copernicus WorldDEM-30 © DLR e.V. 2010-2014 and © Airbus Defence and Space GmbH 2014-2018",
            "provided under COPERNICUS by the European Union and ESA; all rights reserved",
            "Couleurs du 24 juin 2023 : contient des données Copernicus Sentinel modifiées",
            "Tracé des chutes d'eau lu sur une photo d'A. Komarov, Wikimedia Commons, CC BY-SA 4.0 ; aucune image n'en est reprise",
            "Étoiles brillantes : catalogue Hipparcos (ESA, 1997), par la bibliothèque PyEphem de Brandon Rhodes et Elwood Downey (MIT)", "",
            "BRUTAL game development framework is Copyright (c) 2024 Ahwoo Limited.",
            "Parties du moteur adaptées de GuitarAlchemist/ga-brutal, HallSlice (MIT). Lettres : DejaVu Sans.",
            "Licences complètes : dossier LICENSES, NOTICE.txt et THIRD_PARTY.md, à côté du programme.",
        ]
        : [
            "Earth Expeditions, trial: Cirque de Gavarnie", "",
            "Relief, aerial photograph and land cover: IGN, LiDAR HD (flights of 2021), BD ORTHO (read in 2026), CoSIA (2021-2023), Licence Ouverte 2.0",
            "Relief outside France: produced using Copernicus WorldDEM-30 © DLR e.V. 2010-2014 and © Airbus Defence and Space GmbH 2014-2018",
            "provided under COPERNICUS by the European Union and ESA; all rights reserved",
            "Colours of 24 June 2023: contains modified Copernicus Sentinel data",
            "Course of the waterfalls read on a photograph by A. Komarov, Wikimedia Commons, CC BY-SA 4.0; no picture is taken from it",
            "Bright stars: Hipparcos catalogue (ESA, 1997), through the PyEphem library by Brandon Rhodes and Elwood Downey (MIT)", "",
            "BRUTAL game development framework is Copyright (c) 2024 Ahwoo Limited.",
            "Parts of the engine adapted from GuitarAlchemist/ga-brutal, HallSlice (MIT). Letters: DejaVu Sans.",
            "Full licences: the LICENSES folder, NOTICE.txt and THIRD_PARTY.md, beside the program.",
        ];
}
