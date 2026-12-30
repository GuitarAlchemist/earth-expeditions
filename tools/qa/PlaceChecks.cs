using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace EarthExpeditions.Qa;

/// <summary>Gate 1, and what gate 2 asks of the real relief. Data is measured and told, never mended.</summary>
internal static partial class PlaceChecks
{
    /// <summary>Altitudes and places as the English Wikipedia gives them, read in December 2026. Its pages name no source for the altitudes themselves.
    /// It puts the Casque and the Tour east of Greenwich; the relief has them as far to the west, where they are looked for here.</summary>
    private static readonly (string Name, double Longitude, double Latitude, float Altitude, bool Moved)[] Summits = [("Pic du Marboré", 0.01167, 42.69278, 3248, false), ("Épaule du Marboré", 0, 42.68528, 3073, false), ("Casque du Marboré", -0.02667, 42.68806, 3006, true), ("Tour du Marboré", -0.01722, 42.68556, 3009, true)];
    /// <summary>Chosen: 3 m between a published altitude, a whole number of metres of unknown age, and a laser survey; and 2400 m for the highest forest, where the far relief's own shader stops drawing it.</summary>
    private const float SummitGap = 3, TreeLine = 2400;
    private static readonly string[] OnPlace = ["the pack opens", "the pack is the one this version was made for", "every file has its SHA-256", "every height is a number a mountain can have", "no hole: no metre lies 10 m under all its neighbours", "the origin mask says IGN or Copernicus, nothing between", "IGN covers the share the README gives, 91.5 %", "the step along the seam is the one the tools' README gives", "the seam between IGN and Copernicus", "the join between the near relief and the far one",
        .. Summits.Select(s => $"{s.Name} against its published altitude"), "no forest spot above the tree line", "no forest spot on bare rock", "no forest spot outside the laser survey", "no forest painted above the tree line", "every modelled tree stands on the map, under the tree line", "the share of sky seen lies between 0 and 1"];
    private static readonly string[] OnGround = ["the eye stands above the ground in the app's first view and in the four seasons' view", "the four seasons light the real relief", "from Bellevue, the telescope meets the Grande Cascade", "from Bellevue to the Grande Cascade, one hit at every power", "above the cirque, a ray in the sky meets nothing"];

    public static string? Run(Report r, string? folder)
    {
        r.Part(1, "frame", () => Frame(r)); r.Part(1, "reductions", () => Smaller(r)); r.Part(1, "signed-pack", () => Signed(r)); r.Part(2, "snow", () => Snow(r));
        void Skip(string why, int from = 0) { r.Part(1, "place", () => { foreach (var t in OnPlace[from..]) r.NotRun(t, why); }); r.Part(2, "ground", () => { foreach (var t in OnGround) r.NotRun(t, why); }); }
        if (folder is null) { Skip("no place given"); return null; }
        Pack? pack = null; bool sound = false; r.Part(1, "place", () =>
        {
            try { pack = Pack.Open(folder, pinned: false); } catch (InvalidDataException e) { r.Say(false, OnPlace[0], e.Message); r.NotRun(OnPlace[1], "the pack does not open"); r.NotRun(OnPlace[2], "the pack does not open"); return; }
            r.Say(true, OnPlace[0]); r.Say(pack.ManifestSha is Pack.Pinned or Pack.PinnedStarter, OnPlace[1], pack.ManifestSha[..12]); try { pack.Verify(); sound = true; r.Say(true, OnPlace[2]); } catch (InvalidDataException e) { r.Say(false, OnPlace[2], e.Message); }
        });
        using (pack) { if (sound) { Ground? ground = null; r.Part(1, "place", () => ground = Relief(r, pack!)); r.Part(2, "ground", () => Standing(r, ground!, Falls.Middle(MemoryMarshal.Cast<byte, System.Numerics.Vector4>(pack!.Read("eaux.f32"))))); } else Skip("the pack is not sound: nothing in it is believed", 3); return pack?.ManifestSha; }
    }

    private static Ground Relief(Report r, Pack pack)
    {
        const int n = Ground.Side; Ground ground = new(pack); var h = ground.Near; r.Say(h.Concat(ground.Far).All(float.IsFinite), OnPlace[3], $"{h.Length + ground.Far.Length} heights, from {h.Min():0.0} to {h.Max():0.0} m near, {ground.Far.Min():0.0} to {ground.Far.Max():0.0} m far"); // Read has refused anything out of range
        int holes = 0; float deepest = 0; for (int y = 1; y < n - 1; y++) for (int x = 1; x < n - 1; x++) { float low = float.MaxValue; for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) if (i != 0 || j != 0) low = MathF.Min(low, h[(y + j) * n + x + i]); float d = low - h[y * n + x]; deepest = MathF.Max(deepest, d); if (d > 10) holes++; } r.Say(holes == 0, OnPlace[4], $"{holes} found, the deepest dip is {deepest:0.0} m");

        var b = pack.Read("masque-b.rgba8"); bool Spain(int k) => b[k * 4 + 2] != 0; long ours = 0; bool clear = true; for (int k = 0; k < n * n; k++) { if (!Spain(k)) ours++; clear &= b[k * 4 + 2] is 0 or 255; } double share = 100.0 * ours / (n * n); r.Say(clear, OnPlace[5]); r.Say(Math.Abs(share - 91.5) < 0.05, OnPlace[6], $"{share:0.00} % IGN, {100 - share:0.00} % Copernicus");
        var steps = new List<float>(); for (int y = 0; y < n - 1; y++) for (int x = 0; x < n - 1; x++) { int k = y * n + x; if (Spain(k) != Spain(k + 1)) steps.Add(MathF.Abs(h[k] - h[k + 1])); if (Spain(k) != Spain(k + n)) steps.Add(MathF.Abs(h[k] - h[k + n])); }
        var seam = Spread(steps); r.Say(MathF.Abs(seam.Middle - 1.8f) < 0.05f && MathF.Abs(seam.Most - 40) < 1, OnPlace[7], "1.8 m in the middle, up to 40 m"); r.Hold(OnPlace[8], $"not blended and visible: {Told(seam)}, over {steps.Count} places where the two meet a metre apart; two altitude references, never brought together");
        var join = new List<float>(); for (int k = -2499; k <= 2499; k++) foreach (var (x, y) in new[] { (k, 2499), (k, -2499), (2499, k), (-2499, k) }) join.Add(MathF.Abs(ground.Height(x, y) - ground.Height(x + (Math.Abs(x) == 2499 ? Math.Sign(x) : 0), y + (Math.Abs(y) == 2499 ? Math.Sign(y) : 0)))); r.Hold(OnPlace[9], $"1 m against 15 m, not blended: {Told(Spread(join))}, along the edge of the map");

        for (int i = 0; i < Summits.Length; i++)
        {
            var s = Summits[i]; var (east, north) = Lambert.From(s.Longitude, s.Latitude); var (cx, cy) = Lambert.Centre; int col = (int)Math.Round(east - cx) + 2500, row = 2500 - (int)Math.Round(north - cy); float top = 0; bool ign = true;
            for (int y = row - 120; y <= row + 120; y++) for (int x = col - 120; x <= col + 120; x++) { top = MathF.Max(top, h[y * n + x]); ign &= !Spain(y * n + x); } var seen = $"{top:0.0} m measured within 120 m, {s.Altitude:0} published, {top - s.Altitude:+0.0;-0.0} m";
            if (MathF.Abs(top - s.Altitude) > SummitGap || !ign) r.Say(false, OnPlace[10 + i], seen + (ign ? "" : ", partly outside the IGN survey")); else if (s.Moved) r.Hold(OnPlace[10 + i], seen + "; but the page puts it east of Greenwich and it was looked for to the west: the place needs a better source"); else r.Say(true, OnPlace[10 + i], seen);
        }

        // false greens: a laser point on a cliff face can be classed as a plant
        var a = pack.Read("masque-a.rgba8"); var spots = MemoryMarshal.Cast<byte, uint>(pack.Read("foret.bin")); int high = 0, bare = 0, outside = 0; float highest = 0;
        for (int i = 0; i < spots.Length; i += 3)
        {
            int k = (int)MathF.Round((spots[i] >> 16) / 65535f * 5000) * n + (int)MathF.Round((spots[i] & 65535) / 65535f * 5000); highest = MathF.Max(highest, h[k]); if (h[k] > TreeLine) high++; if (Spain(k)) outside++;
            if (a[k * 4] > 127 && a[k * 4 + 1] == 0 && a[k * 4 + 2] == 0 && b[k * 4 + 3] == 0) bare++; // mostly rock, and no tree nor bush mapped in the 6 m square around
        }
        int all = spots.Length / 3; r.Say(high == 0, OnPlace[14], $"{high} of {all} stand over {TreeLine:0} m, the highest at {highest:0} m"); r.Say(bare == 0, OnPlace[15], $"{bare} of {all}, {100.0 * bare / all:0.00} %, where the map says rock and no tree near; some may be true trees on ledges"); r.Say(outside == 0, OnPlace[16], $"{outside} found");
        int painted = 0, foreign = 0; for (int k = 0; k < n * n; k++) if (h[k] > TreeLine && Math.Max(a[k * 4 + 1], a[k * 4 + 2]) > 25) { painted++; if (Spain(k)) foreign++; } r.Say(painted == 0, OnPlace[17], $"{painted} m² over {TreeLine:0} m carry a tenth of forest or more, {foreign} of them in Spain, where the map is guessed from dark satellite pixels");
        var trees = MemoryMarshal.Cast<byte, float>(pack.Read("arbres.f32")); bool rooted = true; float tallest = 0; for (int i = 0; i < trees.Length; i += 4) { rooted &= MathF.Abs(trees[i]) <= 2500 && MathF.Abs(trees[i + 1]) <= 2500 && trees[i + 2] is > 2 and < 45 && ground.Height(trees[i], trees[i + 1]) < TreeLine; tallest = MathF.Max(tallest, trees[i + 2]); } r.Say(rooted, OnPlace[18], $"{trees.Length / 4} trees, the tallest {tallest:0.0} m");
        var sky = MemoryMarshal.Cast<byte, Half>(pack.Read("ciel-vu.rgba16f")); bool part = true; for (int i = 0; i < sky.Length; i += 4) part &= (float)sky[i] is >= 0 and <= 1; r.Say(part, OnPlace[19]); return ground;
    }

    private static void Standing(Report r, Ground ground, System.Numerics.Vector3 cascade)
    {
        var plateau = View.First.On(ground); float far = (cascade - plateau.Eye).Length(); var axis = Scope.Towards(plateau, cascade); var hit = Scope.Range(ground, axis); r.Say(Scope.Sees(ground, plateau, cascade) && hit.Hit && MathF.Abs(hit.Metres - far) < 15 && hit.Pitch == 1, OnGround[2], $"azimuth {Scope.North(axis):0.0}, elevation {axis.El:+0.0;-0.0}, {hit.Metres:0} m to the rock, {far:0} m to the middle of the fall; useful limit x {Scope.Useful(62, 16f / 9, hit):0}");
        var glass = new Scope(); glass.Open(plateau); var seen = new HashSet<(double, float, Scope.Sight)>(); for (int i = 0; i < 400; i++) { if (i == 60) glass.Past(); if (i % 9 == 0) glass.Turn(i < 200 ? 2 : -2); var v = glass.Look(axis, 1 / 60f, ground, 16f / 9); seen.Add((Scope.North(v), v.El, glass.Seen)); } r.Say(seen.Count == 1 && glass.Close(axis) == plateau, OnGround[3], "from 2 to 1000 and back, then the very same camera"); r.Say(!Scope.Range(ground, plateau with { El = 45 }).Hit, OnGround[4]);
        View[] views = [.. View.Start, Baseline.Read().View]; r.Say(views.All(v => v.On(ground).Z - ground.Height(v.X, v.Y) is > 1.69f and < 1.71f), OnGround[0], string.Join(", ", views.Select(v => $"{v.On(ground).Z:0.0} m")));
        var lights = Season.Ready.Select(s => Lighting.Make(ground, s, 1, 5)).ToArray(); r.Say(lights.All(l => l is { Moonlit: false, SunHeight: > 0 } && l.Shade.All(Half.IsFinite) && l.Bounce.All(Half.IsFinite) && l.White.X > 0 && float.IsFinite(l.White.X + l.White.Y + l.White.Z)), OnGround[1], string.Join(", ", lights.Select((l, i) => $"{Texts.Season(i)}: {l.Lit * 100:0} % of the ground in the sun")));
    }

    private static (float Middle, float Upper, float Most) Spread(List<float> v) { v.Sort(); return (v[v.Count / 2], v[(int)(v.Count * 0.95)], v[^1]); }
    private static string Told((float Middle, float Upper, float Most) s) => $"{s.Middle:0.0} m in the middle, {s.Upper:0.0} m for one in twenty, {s.Most:0.0} m at most";

    /// <summary>The frame the pack names, against the place the sun is worked out for.</summary>
    private static void Frame(Report r)
    {
        var (x0, y0) = Lambert.From(3, 46.5); r.Say(Math.Abs(x0 - 700_000) < 0.001 && Math.Abs(y0 - 6_600_000) < 0.001, "Lambert-93 has its origin where it is defined");
        var (cx, cy) = Lambert.Centre; var (x, y) = Lambert.From(Moment.Longitude, Moment.Latitude); double away = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)); r.Say(away < 1000, "the sun is worked out for the map's own centre", $"{away:0} m away: under a hundredth of a degree");
        var (xn, yn) = Lambert.From(Moment.Longitude, Moment.Latitude + 0.01); double turn = Math.Atan2(xn - x, yn - y) * 180 / Math.PI; r.Say(Math.Abs(turn - Moment.GridTurn) < 0.01, "the grid's north is turned from true north by what the sun is given", $"{turn:0.00} degrees");
    }

    private static void Smaller(Report r)
    {
        const int n = 16; var slope = new float[n * n]; for (int k = 0; k < slope.Length; k++) slope[k] = k % n; var s = Reductions.Slopes(slope, n); int middle = (8 * n + 8) * 2; r.Say(Math.Abs(s[middle] + 32767 / Math.Sqrt(2)) < 1 && s[middle + 1] == 0, "a slope of one in one, rising to the east, leans to the west by 45 degrees");
        var one = new byte[n * n * 4]; Array.Fill(one, (byte)200); var chain = Reductions.Bytes(one, n); r.Say(chain.Length == (256 + 64 + 16 + 4 + 1) * 4 && chain.All(v => v == 200), "smaller copies of an even map stay even, down to one point");
    }

    private static void Signed(Report r)
    {
        var room = Directory.CreateTempSubdirectory("earth-qa-");
        try
        {
            using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256); using var stranger = ECDsa.Create(ECCurve.NamedCurves.nistP256); string At(string name) => Path.Combine(room.FullName, name); string Public(ECDsa k) => Convert.ToBase64String(k.ExportSubjectPublicKeyInfo()); Directory.CreateDirectory(Path.Combine(At("from"), "gavarnie")); var bytes = new byte[70_000]; new Random(5).NextBytes(bytes); File.WriteAllBytes(Path.Combine(At("from"), "gavarnie", "a.r32f"), bytes);
            var made = AssetPacks.PackWriter.Write(At("from"), At("packs"), "qa", 3, key, []); void Lay(string to, ECDsa by) => new AssetPacks.PackReserve(At(to), new AssetPacks.PackFolder(At("packs")), 1 << 20, [], Public(by)).Make("gavarnie", []);
            Lay("laid", key); r.Say(File.ReadAllBytes(Path.Combine(At("laid"), "gavarnie", "a.r32f")).AsSpan().SequenceEqual(bytes), "a signed pack is laid out byte for byte"); r.Refused(() => Lay("other", stranger), "a pack signed by another key");
            var file = Path.Combine(At("packs"), made.Packs[0].File); var spoiled = File.ReadAllBytes(file); spoiled[^9] ^= 1; File.WriteAllBytes(file, spoiled); r.Refused(() => Lay("again", key), "a signed pack changed by one bit"); r.Say(!Directory.Exists(Path.Combine(At("again"), "gavarnie")), "of a spoiled pack, nothing is left in place");
        }
        finally { room.Delete(true); }
    }

    [GeneratedRegex(@"debut = mix\(([\d.]+), ([\d.]+), smoothstep\(([\d.]+), ([\d.]+), z\)\)")] private static partial Regex First();
    [GeneratedRegex(@"fin = mix\(([\d.]+), ([\d.]+), smoothstep\(([\d.]+), ([\d.]+), z\)\)")] private static partial Regex Last();

    /// <summary>The snow's calendar is written in a shader: its numbers are read there, so that this check cannot drift from what is drawn.</summary>
    private static void Snow(Report r)
    {
        var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "saison.glsl")); float[] Of(Regex e) => e.Match(text) is { Success: true } m ? [.. m.Groups.Values.Skip(1).Select(g => float.Parse(g.Value))] : throw new InvalidDataException("the snow's calendar is no longer written the way this check reads it");
        float[] first = Of(First()), last = Of(Last()); static float Day(float[] c, float z) { float t = Math.Clamp((z - c[2]) / (c[3] - c[2]), 0, 1); return c[0] + (c[1] - c[0]) * t * t * (3 - 2 * t); }
        float Line(int i) { float day = Season.Of(Season.Ready[i]).SnowDay; for (float z = 1300; z < 3300; z += 10) if (day >= Day(first, z) && day <= Day(last, z)) return z; return float.PositiveInfinity; }
        float w = Line(0), p = Line(1), s = Line(2), a = Line(3); r.Say(w < p && p < s && s < 3300, "on flat ground the snow line climbs from winter to spring to summer", $"{w:0}, {p:0} and {s:0} m; assumed dates, not measured"); r.Say(a > w, "in October the snow line is above that of winter", float.IsFinite(a) ? $"{a:0} m" : "none on flat ground; the old snow of the maps stays");
    }
}

/// <summary>Longitude and latitude to Lambert-93, on the GRS80 ellipsoid.</summary>
internal static class Lambert
{
    /// <summary>The map's centre, read from the frame the app accepts.</summary>
    public static (double X, double Y) Centre { get { var p = Pack.Frame[(Pack.Frame.LastIndexOf("centre ", StringComparison.Ordinal) + 7)..].Split(", "); return (double.Parse(p[0]), double.Parse(p[1])); } }
    private const double Axis = 6378137, F = 1 / 298.257222101, Deg = Math.PI / 180; private static readonly double E = Math.Sqrt(2 * F - F * F);
    private static double T(double p) => Math.Tan(Math.PI / 4 - p / 2) / Math.Pow((1 - E * Math.Sin(p)) / (1 + E * Math.Sin(p)), E / 2);
    private static double M(double p) => Math.Cos(p) / Math.Sqrt(1 - E * E * Math.Sin(p) * Math.Sin(p));
    public static (double X, double Y) From(double longitude, double latitude)
    {
        double n = Math.Log(M(44 * Deg) / M(49 * Deg)) / Math.Log(T(44 * Deg) / T(49 * Deg)), c = Axis * M(44 * Deg) / (n * Math.Pow(T(44 * Deg), n)); double Radius(double p) => c * Math.Pow(T(p), n);
        double turn = n * (longitude - 3) * Deg, r = Radius(latitude * Deg); return (700_000 + r * Math.Sin(turn), 6_600_000 + Radius(46.5 * Deg) - r * Math.Cos(turn));
    }
}
