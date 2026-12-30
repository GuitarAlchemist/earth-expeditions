using System.Numerics;

namespace EarthExpeditions;

/// <summary>What can be checked with no GPU and no place pack: the calendar, the sky, the shaders.</summary>
internal static class Checks
{
    public static int Run()
    {
        int bad = 0; void Say(bool ok, string what) { Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}"); if (!ok) bad++; }
        Say(Moment.Summer(new(2026, 7, 1)) && !Moment.Summer(new(2026, 1, 1)) && !Moment.Summer(new(2026, 3, 29, 1, 59, 0)) && Moment.Summer(new(2026, 3, 29, 2, 0, 0)) && !Moment.Summer(new(2026, 10, 25, 3, 0, 0)), "French summer time, 29 March to 25 October 2026");
        // noon heights follow from latitude and declination alone: 90 - 42.70 +/- 23.44
        double Highest(int m, int d) { double top = -90; for (int i = 0; i < 24 * 12; i++) top = Math.Max(top, new Moment(new DateTime(2026, m, d).AddMinutes(i * 5)).Sun().Height); return top; }
        Say(Math.Abs(Highest(6, 21) - 70.74) < 0.1, $"sun at its highest on 21 June: {Highest(6, 21):0.00}"); Say(Math.Abs(Highest(12, 21) - 23.90) < 0.1, $"sun at its highest on 21 December: {Highest(12, 21):0.00}");
        foreach (var (name, when) in Season.Ready) { var s = Season.Of(new(when)); Say(s is { Leaves: >= 0 and <= 1, Grass: >= 0 and <= 1, Flow: > 0 and <= 1, Ice: >= 0 and <= 1 }, $"season in range: {name}"); }
        var air = new Air(1); var day = air.Dome(1600, Moment.Towards(180, 50)); var up = day[(Air.SkyH - 1) * Air.SkyW]; Say(up.Z > up.X * 2 && up.Z < 1 && day.All(c => float.IsFinite(c.X) && c.X >= 0), $"clear sky is blue overhead: {up:0.000}");
        foreach (var name in Shaders.All) try { Say(Shaders.Compile(name).Length > 0, $"shader {name}"); } catch (InvalidDataException e) { Say(false, e.Message); }
        Console.WriteLine(bad == 0 ? "All checks pass" : $"{bad} failed"); return bad == 0 ? 0 : 1;
    }
}
