using System.Numerics;

namespace EarthExpeditions;

/// <summary>The one shared state: an instant, kept in UTC, at the plateau. The sun, the moon and the season come from it.
/// French legal time is only a way to write it down.</summary>
internal readonly record struct Moment
{
    public const double Latitude = 42.70, Longitude = -0.012, GridTurn = 2.19; // degrees; the Lambert-93 grid's north is turned from true north here
    public const int FirstYear = 1996, LastYear = 2100; // the present summer time rule starts in 1996
    public DateTime Utc { get; }
    private Moment(DateTime utc) => Utc = DateTime.SpecifyKind(utc, DateTimeKind.Utc);

    private static DateTime LastSunday(int year, int month) { var d = new DateTime(year, month, 31); return d.AddDays(-(int)d.DayOfWeek); }
    /// <summary>Hours between French legal time and UTC. Both changes happen at 1:00 UTC.</summary>
    public int Offset => Utc >= LastSunday(Utc.Year, 3).AddHours(1) && Utc < LastSunday(Utc.Year, 10).AddHours(1) ? 2 : 1;
    public DateTime Local => DateTime.SpecifyKind(Utc.AddHours(Offset), DateTimeKind.Unspecified);

    /// <summary>The one bound, whatever way the instant was written: its year in French legal time.</summary>
    private static Moment Within(DateTime utc) { if (utc.Year is >= FirstYear - 1 and <= LastYear + 1 && new Moment(utc) is var m && m.Local.Year is >= FirstYear and <= LastYear) return m; throw new InvalidDataException($"The year must lie between {FirstYear} and {LastYear}, in French legal time"); }
    public static Moment FromUtc(DateTime utc) => Within(utc);
    /// <summary>For the live keys: at either end of the years kept, time stops.</summary>
    public Moment Later(double hours) { try { return AddHours(hours); } catch (InvalidDataException) { return this; } }
    public Moment AddHours(double hours) => FromUtc(Utc.AddHours(hours));

    /// <summary>From French legal time. The hour skipped in spring is refused; the hour lived twice in autumn needs its offset, 2 for summer time or 1 for winter time.</summary>
    public static Moment FromLegal(DateTime local, int? offset = null)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified); if (local.Year is < FirstYear or > LastYear) throw new InvalidDataException($"The year must lie between {FirstYear} and {LastYear}, in French legal time");
        var fits = new[] { 2, 1 }.Where(o => new Moment(local.AddHours(-o)).Offset == o).ToArray(); var text = local.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        if (fits.Length == 0) throw new InvalidDataException($"{text} does not exist in France: clocks go from 2:00 to 3:00 that night");
        if (offset is { } o) return fits.Contains(o) ? new(local.AddHours(-o)) : throw new InvalidDataException($"{text} is not at UTC+{o} in France");
        return fits.Length == 1 ? new(local.AddHours(-fits[0])) : throw new InvalidDataException($"{text} happens twice in France: add +02:00 for the first, +01:00 for the second");
    }

    /// <summary>Reads 2026-07-05T13:45, as French legal time, or the same with +02:00, +01:00 or Z.</summary>
    public static Moment Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new InvalidDataException("A date is empty. Write it as 2026-07-05T13:45");
        var plain = System.Globalization.CultureInfo.InvariantCulture; const System.Globalization.DateTimeStyles none = System.Globalization.DateTimeStyles.None; string[] shapes = ["yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss"];
        if (text.EndsWith('Z') && DateTime.TryParseExact(text[..^1], shapes, plain, none, out var utc)) return FromUtc(utc);
        foreach (var (mark, offset) in new[] { ("+02:00", 2), ("+01:00", 1) }) if (text.EndsWith(mark, StringComparison.Ordinal) && DateTime.TryParseExact(text[..^6], shapes, plain, none, out var at)) return FromLegal(at, offset);
        return DateTime.TryParseExact(text, shapes, plain, none, out var local) ? FromLegal(local) : throw new InvalidDataException($"Date not understood: {text}. Write it as 2026-07-05T13:45");
    }

    /// <summary>Same legal hour another month, for the live keys: a skipped hour becomes the next one, an hour lived twice the first.</summary>
    public Moment AddMonths(int months)
    {
        var to = Local.AddMonths(months); if (to.Year is < FirstYear or > LastYear) return this; var summer = new Moment(to.AddHours(-2)); if (summer.Local == to) return summer; var winter = new Moment(to.AddHours(-1)); return winter; // in the skipped hour, winter time read an hour later
    }

    private double Days => (Utc - new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc)).TotalDays;
    private static double Sin(double d) => Math.Sin(d * Math.PI / 180);
    private static double Cos(double d) => Math.Cos(d * Math.PI / 180);

    /// <summary>NOAA's short formulas, about 0.01 degree. Grid azimuth and height above the horizon, refraction included.</summary>
    public (double Azimuth, double Height) Sun()
    {
        double t = Days / 36525, l = 280.46646 + t * (36000.76983 + 0.0003032 * t), m = 357.52911 + t * (35999.05029 - 0.0001537 * t), c = Sin(m) * (1.914602 - t * 0.004817) + Sin(2 * m) * 0.019993 + Sin(3 * m) * 0.000289, om = 125.04 - 1934.136 * t;
        double lambda = l + c - 0.00569 - 0.00478 * Sin(om), e = 23 + (26 + (21.448 - 46.815 * t) / 60) / 60 + 0.00256 * Cos(om);
        return Seen(Math.Atan2(Cos(e) * Sin(lambda), Cos(lambda)), Math.Asin(Sin(e) * Sin(lambda)), 0);
    }

    /// <summary>The moon's largest terms (Meeus, chapter 47, cut short): about 0.3 degree. Enough for light and shadow, not for an eclipse.</summary>
    public (double Azimuth, double Height, double Lit) Moon()
    {
        double d = Days, l = 218.316 + 13.176396 * d, m = 134.963 + 13.064993 * d, f = 93.272 + 13.229350 * d, el = 297.850 + 12.190749 * d, ms = 357.529 + 0.98560028 * d;
        double lon = l + 6.289 * Sin(m) + 1.274 * Sin(2 * el - m) + 0.658 * Sin(2 * el) + 0.214 * Sin(2 * m) - 0.186 * Sin(ms) - 0.114 * Sin(2 * f), lat = 5.128 * Sin(f) + 0.281 * Sin(m + f) + 0.278 * Sin(m - f) + 0.173 * Sin(2 * el - f);
        const double e = 23.4393; double x = Cos(lat) * Cos(lon), y = Cos(e) * Cos(lat) * Sin(lon) - Sin(e) * Sin(lat), z = Sin(e) * Cos(lat) * Sin(lon) + Cos(e) * Sin(lat); var (az, h) = Seen(Math.Atan2(y, x), Math.Asin(z), 0.9507 + 0.0518 * Cos(m));
        double sunLon = 280.460 + 0.9856474 * d + 1.915 * Sin(ms) + 0.020 * Sin(2 * ms); return (az, h, (1 - Cos(lat) * Cos(lon - sunLon)) / 2);
    }

    private (double, double) Seen(double rightAscension, double declination, double parallax)
    {
        double sidereal = 280.46061837 + 360.98564736629 * Days, h = (sidereal + Longitude) * Math.PI / 180 - rightAscension, p = Latitude * Math.PI / 180;
        double height = Math.Asin(Math.Sin(p) * Math.Sin(declination) + Math.Cos(p) * Math.Cos(declination) * Math.Cos(h)), az = Math.Atan2(-Math.Sin(h), Math.Tan(declination) * Math.Cos(p) - Math.Sin(p) * Math.Cos(h)), deg = height * 180 / Math.PI - parallax * Math.Cos(height);
        if (deg > -1) deg += 1.02 / Math.Tan((deg + 10.3 / (deg + 5.11)) * Math.PI / 180) / 60 * 0.83; // air at 1500 m bends light a little less
        return ((az * 180 / Math.PI + GridTurn + 720) % 360, deg);
    }

    /// <summary>Angle between the first point of Aries and the south, in radians: what turns the stars.</summary>
    public float Sidereal => (float)((280.46061837 + 360.98564736629 * Days + Longitude) % 360 * Math.PI / 180);

    public static Vector3 Towards(double azimuth, double height) => new((float)(Cos(height) * Sin(azimuth)), (float)(Cos(height) * Cos(azimuth)), (float)Sin(height));
}

/// <summary>Clear air of the Earth: Rayleigh, Mie and ozone, with light scattered many times (after Hillaire, 2020). Unit: sunlight above the air.</summary>
internal sealed class Air(float haze)
{
    private const float Ground = 6371e3f, Top = 6461e3f; private const int TW = 128, TH = 64, MS = 32; public const int SkyW = 256, SkyH = 192;
    // what the eye makes of the whole spectrum, in the screen's three colours: three lone wavelengths would give a sky, and a shade, too blue by a fifth
    private static readonly Vector3 Rayleigh = new(7.13e-6f, 13.8e-6f, 32.9e-6f), Ozone = new(0.65e-6f, 1.881e-6f, 0.085e-6f);
    public readonly float Mie = 5.0e-6f * haze; private readonly Vector3[] through = new Vector3[TW * TH], many = new Vector3[MS * MS]; private bool ready;
    private static Vector3 Exp(Vector3 v) => new(MathF.Exp(v.X), MathF.Exp(v.Y), MathF.Exp(v.Z));
    private static void Density(float h, out float r, out float m, out float o) { h = MathF.Max(h, 0); r = MathF.Exp(-h / 8000); m = MathF.Exp(-h / 1300); o = MathF.Max(0, 1 - MathF.Abs(h - 25000) / 15000); }
    private Vector3 Loss(float h) { Density(h, out var r, out var m, out var o); return Rayleigh * r + new Vector3(Mie * 1.1f * m) + Ozone * o; }
    private static float Exit(float r, float mu, out bool ground) { float d = r * r * (mu * mu - 1) + Ground * Ground; ground = mu < 0 && d >= 0; return ground ? -r * mu - MathF.Sqrt(d) : -r * mu + MathF.Sqrt(MathF.Max(0, r * r * (mu * mu - 1) + Top * Top)); }
    private static Vector3 Read(Vector3[] t, int w, int h, float a, float b) { a = Math.Clamp(a, 0, 1) * (w - 1); b = Math.Clamp(b, 0, 1) * (h - 1); int i = Math.Min((int)a, w - 2), j = Math.Min((int)b, h - 2); a -= i; b -= j; return Vector3.Lerp(Vector3.Lerp(t[j * w + i], t[j * w + i + 1], a), Vector3.Lerp(t[(j + 1) * w + i], t[(j + 1) * w + i + 1], a), b); }
    public Vector3 Through(float h, float mu) => Read(through, TW, TH, (mu + 0.25f) / 1.25f, MathF.Sqrt(Math.Clamp(h / 90e3f, 0, 1)));
    private Vector3 Again(float h, float mu) => Read(many, MS, MS, mu * 0.5f + 0.5f, MathF.Sqrt(Math.Clamp(h / 90e3f, 0, 1)));

    private void Prepare()
    {
        for (int j = 0; j < TH; j++) for (int i = 0; i < TW; i++)
        {
            float b = (float)j / (TH - 1), h0 = b * b * 90e3f * 0.999f, mu = (float)i / (TW - 1) * 1.25f - 0.25f, r = Ground + h0, l = Exit(r, mu, out var ground); if (ground) continue; var o = Vector3.Zero;
            for (int k = 0; k < 48; k++) { float a = k / 48f, c = (k + 1) / 48f; a *= a; c *= c; float t = (a + c) / 2 * l; o += Loss(MathF.Sqrt(r * r + t * t + 2 * r * mu * t) - Ground) * ((c - a) * l); } through[j * TW + i] = Exp(-o);
        }
        Parallel.For(0, MS, j =>
        {
            for (int i = 0; i < MS; i++)
            {
                float b = j / (MS - 1f), h = b * b * 90e3f * 0.99f + 1, mu = i / (MS - 1f) * 2 - 1; var s = new Vector3(MathF.Sqrt(MathF.Max(0, 1 - mu * mu)), 0, mu); Vector3 second = default, share = default; const int rays = 64;
                for (int k = 0; k < rays; k++)
                {
                    float z = 1 - 2 * (k + 0.5f) / rays, ph = k * 2.39996f, q = MathF.Sqrt(1 - z * z), r = Ground + h; var d = new Vector3(q * MathF.Cos(ph), q * MathF.Sin(ph), z); float l = Exit(r, z, out var ground), dt = l / 20; var left = Vector3.One;
                    for (int m = 0; m < 20; m++) { var p = new Vector3(0, 0, r) + d * ((m + 0.5f) * dt); float R = p.Length(), hh = R - Ground; Density(hh, out var x, out var y, out _); var e = Loss(hh); var t = Exp(-e * dt); var sc = Rayleigh * x + new Vector3(Mie * y); var part = (Vector3.One - t) / e; second += left * sc * Through(hh, Vector3.Dot(p, s) / R) * part / (4 * MathF.PI) / rays; share += left * sc * part / rays; left *= t; }
                    if (ground) { var p = new Vector3(0, 0, r) + d * l; float g = Vector3.Dot(p, s) / p.Length(); if (g > 0) second += left * Through(0, g) * (0.15f * g / MathF.PI) / rays; }
                }
                many[j * MS + i] = second / (Vector3.One - share);
            }
        }); ready = true;
    }

    private static float PhaseR(float c) => 3 / (16 * MathF.PI) * (1 + c * c);
    private static float PhaseM(float c) { const float g = 0.78f; return 3 / (8 * MathF.PI) * (1 - g * g) * (1 + c * c) / ((2 + g * g) * MathF.Pow(1 + g * g - 2 * g * c, 1.5f)); }

    /// <summary>The whole sky seen from a height, for one light. Rows run from straight down to straight up, denser at the horizon.</summary>
    public Vector3[] Dome(float height, Vector3 light)
    {
        if (!ready) Prepare(); var sky = new Vector3[SkyW * SkyH];
        Parallel.For(0, SkyH, j =>
        {
            float v = j / (SkyH - 1f) * 2 - 1, el = (v < 0 ? -v * v : v * v) * MathF.PI / 2, r0 = Ground + height;
            for (int i = 0; i < SkyW; i++)
            {
                float az = i * 2 * MathF.PI / SkyW; var d = new Vector3(MathF.Cos(el) * MathF.Sin(az), MathF.Cos(el) * MathF.Cos(az), MathF.Sin(el)); float l = Exit(r0, d.Z, out var ground), c = Vector3.Dot(d, light), pr = PhaseR(c), pm = PhaseM(c); Vector3 left = Vector3.One, sum = default; const int n = 32;
                for (int k = 0; k < n; k++) { float a = (float)k / n, b = (k + 1f) / n; a *= a; b *= b; float dt = (b - a) * l; var q = new Vector3(0, 0, r0) + d * ((a + b) / 2 * l); float R = q.Length(), h = R - Ground, mu = Vector3.Dot(q, light) / R; Density(h, out var x, out var y, out _); var e = Loss(h); var t = Exp(-e * dt); var sc = (Rayleigh * (x * pr) + new Vector3(Mie * y * pm)) * Through(h, mu) + (Rayleigh * x + new Vector3(Mie * y)) * Again(h, mu); sum += left * sc * (Vector3.One - t) / e; left *= t; }
                if (ground) { var q = new Vector3(0, 0, r0) + d * l; float mu = Vector3.Dot(q, light) / q.Length(); if (mu > 0) sum += left * Through(0, mu) * (0.15f * mu / MathF.PI); }
                sky[j * SkyW + i] = sum;
            }
        }); return sky;
    }
    public static (float Elevation, float Azimuth, float Solid) Cell(int i, int j) { float v = j / (SkyH - 1f) * 2 - 1, el = (v < 0 ? -v * v : v * v) * MathF.PI / 2; return (el, i * 2 * MathF.PI / SkyW, MathF.Abs(v) * MathF.PI * (2f / (SkyH - 1)) * MathF.Cos(el) * (2 * MathF.PI / SkyW)); }
}
