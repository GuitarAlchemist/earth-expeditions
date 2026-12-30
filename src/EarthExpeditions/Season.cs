namespace EarthExpeditions;

/// <summary>What the date does to snow, leaves, grass and water. Assumed from general mountain calendars, not measured at Gavarnie;
/// the places come from the maps. The relief never changes.</summary>
internal sealed record Season(float SnowDay, float Leaves, float Autumn, float Grass, float Flow, float Ice, float Dust, float Mist)
{
    private static float Curve(double day, params (double Day, double Value)[] p)
    {
        for (int i = 0; i < p.Length; i++) { var a = p[i]; var b = i + 1 < p.Length ? p[i + 1] : (p[0].Day + 365.25, p[0].Value); double d = day < p[0].Day ? day + 365.25 : day; if (d >= a.Day && d <= b.Item1) { double t = (d - a.Day) / (b.Item1 - a.Day); t = t * t * (3 - 2 * t); return (float)(a.Value + (b.Item2 - a.Value) * t); } }
        return (float)p[^1].Value;
    }

    public static Season Of(Moment when)
    {
        double y = when.Local.DayOfYear, h = when.Local.TimeOfDay.TotalHours;
        return new(
            SnowDay: (float)((y - 274 + 365.25) % 365.25),                                             // days since 1 October, when winter's snow starts to count
            Leaves: Curve(y, (120, 0), (150, 1), (285, 1), (312, 0)),                                    // beech: out in May, down by early November
            Autumn: Curve(y, (250, 0), (287, 1), (318, 1), (330, 0)),
            Grass: Curve(y, (45, 0.05), (110, 0.25), (155, 1), (205, 0.9), (250, 0.5), (300, 0.15)),
            Flow: Curve(y, (30, 0.12), (100, 0.35), (160, 1), (225, 0.38), (270, 0.25), (310, 0.35)),    // share of the June flood
            Ice: Curve(y, (20, 1), (60, 0.9), (95, 0), (335, 0)),
            Dust: 0,
            Mist: (float)(0.25 + 0.75 * Math.Exp(-Math.Pow((h - 6.5) / 2.2, 2))) * Curve(y, (15, 0.6), (120, 0.8), (200, 0.35), (290, 1)));
    }

    public static readonly (string Name, Moment When)[] Ready =
    [
        ("Hiver, matin", Moment.FromLegal(new(2026, 1, 28, 9, 45, 0))), ("Printemps, aube", Moment.FromLegal(new(2026, 5, 12, 7, 0, 0))), ("Été, midi", Moment.FromLegal(new(2026, 7, 5, 13, 45, 0))), ("Automne, fin de journée", Moment.FromLegal(new(2026, 10, 18, 16, 45, 0))),
    ];
}
