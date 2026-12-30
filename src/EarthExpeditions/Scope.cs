using System.Numerics;

namespace EarthExpeditions;

/// <summary>The telescope: a narrower field and a finer aim, from the very same place. Keys, steps and easing are those of planetary-expeditions.
/// It stops by itself where the relief has nothing more to show, and says so.</summary>
internal sealed class Scope
{
    public const float Least = 2, First = 12, Most = 1000;
    /// <summary>The narrowest useful picture: this many measured points from bottom to top. Chosen.</summary>
    public const int PointsAcross = 100;
    public const float FarSight = 20_000;
    private const double Step = 1.25, Easing = 12, RadiansPerPixel = 0.003;
    private View home = new(); private double shown = 1; private float wanted = First;

    public bool Active { get; private set; }
    public float Power => (float)shown;
    /// <summary>What the visitor asks for, before the useful limit.</summary>
    public float Wanted => wanted;
    /// <summary>True when the visitor asked to go past the useful limit.</summary>
    public bool Beyond { get; private set; }
    /// <summary>The last useful limit found, and the distance it comes from: none when the axis meets no ground.</summary>
    public float Limit { get; private set; } = Most;
    public Sight Seen { get; private set; }

    public readonly record struct Sight(float Metres, float Pitch) { public bool Hit => Metres > 0; }

    public void Open(View from) { if (Active) return; (home, Active, shown, wanted, Beyond, Limit) = (from, true, 1, First, false, Most); }
    /// <summary>The view left on opening, to the last bit. What does not belong to the telescope (hour, brightness, words) is kept as it is now.</summary>
    public View Close(View now) { Active = false; shown = 1; return now with { X = home.X, Y = home.Y, Z = home.Z, Az = home.Az, El = home.El, Roulis = home.Roulis, Fov = home.Fov, Lunette = 0 }; }
    public void Turn(float steps) { if (Active && float.IsFinite(steps)) wanted = (float)Math.Clamp(Math.Min(wanted, Roof) * Math.Pow(Step, Math.Clamp(steps, -64, 64)), Least, Roof); }
    public void Past() { if (Active) Beyond = !Beyond; }
    private float Roof => Beyond ? Most : Math.Max(Least, Limit);
    /// <summary>One more notch back closes the telescope. True as soon as nothing smaller can be asked for, even where the useful limit is itself the least.</summary>
    public bool AtLeast => Math.Min(wanted, Roof) <= Least;

    /// <summary>Azimuth of the axis from true north, 0 to 360.</summary>
    public static double North(View v) => ((v.Az - Moment.GridTurn) % 360 + 360) % 360;

    /// <summary>Aims the axis at a point of the place, from where the eye is.</summary>
    public static View Towards(View v, Vector3 point) { var d = point - v.Eye; double flat = Math.Sqrt((double)d.X * d.X + (double)d.Y * d.Y); return v with { Az = (float)(Math.Atan2(d.X, d.Y) * 180 / Math.PI), El = (float)(Math.Atan2(d.Z, flat) * 180 / Math.PI) }; }

    /// <summary>True when the bare relief leaves the way to the point open, to within a few metres of the point itself.</summary>
    public static bool Sees(Ground ground, View v, Vector3 point) { float far = (point - v.Eye).Length(); var seen = Range(ground, Towards(v, point)); return !seen.Hit || seen.Metres > far - 15; }

    /// <summary>The higher the power, the slower the aim: a target never jumps.</summary>
    public View Aim(View v, float right, float up)
    {
        if (!Active || !float.IsFinite(right) || !float.IsFinite(up)) return v; float k = (float)(RadiansPerPixel * Math.Min(1.5 / shown, 1) * 180 / Math.PI);
        return v with { Az = MathF.IEEERemainder(v.Az + right * k, 360), El = Math.Clamp(v.El + up * k, -89, 89) };
    }

    /// <summary>Eases the power and gives the view through the glass. The eye does not move.</summary>
    public View Look(View v, float seconds, Ground ground, float aspect)
    {
        if (!Active) return v; Seen = Range(ground, v); if (Seen.Hit) Limit = Useful(v.Fov, aspect, Seen); double goal = Math.Min(wanted, Roof), log = Math.Log(shown); shown = Math.Exp(log + (Math.Log(goal) - log) * (1 - Math.Exp(-Math.Clamp(seconds, 0, 0.25) * Easing)));
        if (Math.Abs(Math.Log(shown / goal)) < 0.002) shown = goal; return v with { Lunette = (float)shown };
    }

    /// <summary>Width of the field in degrees. A true optical zoom: the tangent of half the field is divided by the power, as View.Focal does.</summary>
    public static float Field(float wide, float power) => (float)(2 * Math.Atan(Math.Tan(wide * Math.PI / 360) / power) * 180 / Math.PI);

    /// <summary>The power at which the picture, bottom to top, covers a hundred measured points at that distance.</summary>
    public static float Useful(float wide, float aspect, Sight s) => (float)Math.Clamp(2 * Math.Tan(wide * Math.PI / 360) / aspect * s.Metres / (PointsAcross * s.Pitch), Least, Most);

    /// <summary>Distance along the axis to the bare ground of the survey: trees and water are not counted. Pitch: metres between two measured points there.</summary>
    public static Sight Range(Ground ground, View v)
    {
        var (_, _, ahead) = v.Axes(); float before = 0, flat = MathF.Max(0.05f, new Vector2(ahead.X, ahead.Y).Length()); var eye = v.Eye;
        while (before < FarSight)
        {
            var p = eye + ahead * before; bool near = MathF.Abs(p.X) < 2499 && MathF.Abs(p.Y) < 2499; float after = before + (near ? 0.7f : 8f) / flat; var q = eye + ahead * after; if (MathF.Abs(q.X) > 14_900 || MathF.Abs(q.Y) > 14_900) return default;
            if (q.Z <= ground.Height(q.X, q.Y)) { float lo = before, hi = after; for (int i = 0; i < 12; i++) { float mid = (lo + hi) / 2; var m = eye + ahead * mid; if (m.Z <= ground.Height(m.X, m.Y)) hi = mid; else lo = mid; } return new(hi, near ? 1 : 15); }
            before = after;
        }
        return default;
    }
}
