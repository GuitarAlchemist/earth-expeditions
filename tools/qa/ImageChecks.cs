using System.Security.Cryptography;
using System.Text.Json;

namespace EarthExpeditions.Qa;

/// <summary>What is kept of the reference pictures: never the pictures, which are large and drawn from survey data.</summary>
internal sealed record Baseline(string Made, string Renderer, string PackManifestSha256, View View, int Width, int Height, Baseline.Limits Chosen, Dictionary<string, int[]> Regions, Baseline.Season[] Seasons)
{
    /// <param name="Whole">least likeness of the whole picture; Region: of each region; Colour: most gap between two mean colours, of 255</param>
    public sealed record Limits(float Whole, float Region, float Colour, string Why);
    /// <param name="Colours">mean red, green and blue of each region</param>
    public sealed record Season(string Name, string Date, string Sha256, Dictionary<string, float[]> Colours);
    public static Baseline Read() => JsonSerializer.Deserialize<Baseline>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "baseline.json")), Receipt.Json) ?? throw new InvalidDataException("baseline.json is empty");
}

/// <summary>Gate 3: pictures against reference pictures, by SSIM (Wang et al., 2004) on luma, and by mean colour, which SSIM does not see.
/// It says that a picture has not changed. It never says that it looks like the place.</summary>
internal static partial class ImageChecks
{
    private sealed record Picture(byte[] Rgba, int Width, int Height, string Sha256);
    private static Picture Load(string path) { var raw = File.ReadAllBytes(path); var (rgba, w, h) = Png.Load(raw, Path.GetFileName(path)); return new(rgba, w, h, Convert.ToHexStringLower(SHA256.HashData(raw))); }

    public static void Run(Report r, string? images, string? baseline)
    {
        r.Part(3, "comparison", () => { Itself(r);PairContractTests(r); }); Baseline? b = null; r.Part(3, "baseline", () => { b = Baseline.Read(); r.Say(b.Seasons.Select(s => Moment.Parse(s.Date).Utc).ToHashSet().SetEquals(Season.Ready.Select(s => s.Utc)), "the reference pictures are the app's own four seasons, at their hours, by one camera"); }); if (b is null) return;
        foreach (var s in b.Seasons) r.Part(3, s.Name, () => One(r, b, s, images, baseline));
        r.Part(3, "pictures", () => { r.NotRun("no shimmer and no seam while the eye moves", "it needs pictures that follow each other"); });
    }

    // Independent same-run shader A/B comparator. The older fixed-reference check
    // intentionally stays separate: a fresh Windows GLSL render need not be the old Linux PNG.
    public static void ShaderPair(Report r,string images,string baseline,string slangPins,string glslPins,string place)
    {
        r.Part(3,"shader-pair comparator",()=>{Itself(r);PairContractTests(r);});
        r.Part(3,"shader-pair provenance",()=>{
            var a=ShaderCaptureReceipt.Read(baseline);var b=ShaderCaptureReceipt.Read(images);var limits=Baseline.Read();
            void Need(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
            using var pack=Pack.Open(place,pinned:true);pack.Verify();
            Need(a.PackSha==pack.ManifestSha&&b.PackSha==pack.ManifestSha,"capture pack differs from independently verified relief");
            var expectedZ=limits.View.On(new Ground(pack)).Z;
            ValidatePair(a,b,ShaderModuleReceipt.Read(glslPins),ShaderModuleReceipt.Read(slangPins),limits,expectedZ);
            r.Say(true,"paired actual capture receipts match app/pack/renderer/settings",a.PackSha);
            foreach(var old in a.Frames)
            {
                var now=b.Frames.Single(v=>v.Name==old.Name);
                Need(old.ViewSha==now.ViewSha&&old.Width==now.Width&&old.Height==now.Height&&old.Exposure==now.Exposure,"different resolved view or exposure: "+old.Name);
                Need(old.Width==limits.Width&&old.Height==limits.Height,"dimensions must match fixed regional boxes: "+old.Name);
                Picture Read(string dir,ShaderCaptureReceipt.Frame f){
                    var path=Path.Combine(View.PlainPath(dir),f.Name+".png");var info=new FileInfo(path);
                    Need(info.Exists&&!info.Attributes.HasFlag(FileAttributes.ReparsePoint)&&info.LinkTarget is null,"non-plain capture: "+f.Name);
                    var pi=Load(path);Need(pi.Sha256==f.PngSha&&pi.Width==f.Width&&pi.Height==f.Height,"capture SHA or extent differs: "+f.Name);return pi;
                }
                var glsl=Read(baseline,old);var slang=Read(images,now);var map=Likeness(Luma(glsl),Luma(slang),old.Width,old.Height);
                float whole=Over(map,old.Width,old.Height,[0,0,old.Width,old.Height]);
                r.Say(whole>=limits.Chosen.Whole,$"{old.Name}: same whole picture", $"SSIM {whole:0.0000}, equal file {glsl.Sha256==slang.Sha256}");
                foreach(var (region,box) in limits.Regions)
                {
                    float like=Over(map,old.Width,old.Height,box),colour=Gap(Mean(glsl,box),Mean(slang,box));
                    r.Say(like>=limits.Chosen.Region,$"{old.Name}: {region} likeness",$"SSIM {like:0.0000}");
                    r.Say(colour<=limits.Chosen.Colour,$"{old.Name}: {region} colour",$"{colour:0.0}/255");
                }
            }
        });
        r.Part(3,"shader-pair limitations",()=>r.NotRun("temporal shimmer, live card performance and physical appearance","four still images do not establish these"));
    }

    private static void ValidatePair(ShaderCaptureReceipt a,ShaderCaptureReceipt b,ShaderModuleReceipt p,ShaderModuleReceipt q,Baseline limits,float expectedZ)
    {
        void Need(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
        p.Guard();q.Guard();
        Need(a.Backend=="glsl"&&b.Backend=="slang"&&p.Backend=="glsl"&&q.Backend=="slang","expected GLSL oracle then Slang capture/pins");
        Need(a.AssemblySha==b.AssemblySha&&a.AssemblySha==p.AssemblySha&&b.AssemblySha==q.AssemblySha&&a.PackSha==b.PackSha&&a.Renderer==b.Renderer&&a.MachineSha==b.MachineSha&&a.Samples==b.Samples&&a.French==b.French,"shader pair app, pack, renderer, machine, samples or language differ");
        var adapter=a.Renderer.Split(':');
        Need(adapter.Length==5&&adapter.Take(4).All(x=>x.Length==8&&x.All(char.IsAsciiHexDigitLower))&&adapter[4].Length==32&&adapter[4].All(char.IsAsciiHexDigitLower)&&adapter[4].Any(c=>c!='0'),"exact Vulkan adapter identity required");
        Need(a.ShaderSha.SequenceEqual(p.ShaderSha)&&b.ShaderSha.SequenceEqual(q.ShaderSha)&&!p.ShaderSha.SequenceEqual(q.ShaderSha),"actual backend stage pins differ or identical backend relabelled");
        Need(a.Frames.Length==limits.Seasons.Length&&b.Frames.Length==limits.Seasons.Length&&a.Frames.Select(f=>f.Name).ToHashSet(StringComparer.Ordinal).SetEquals(limits.Seasons.Select(s=>s.Name))&&b.Frames.Select(f=>f.Name).ToHashSet(StringComparer.Ordinal).SetEquals(limits.Seasons.Select(s=>s.Name)),"shader pair needs exact four season names");
        foreach(var expected in limits.Seasons)
        {
            var old=a.Frames.Single(v=>v.Name==expected.Name);var now=b.Frames.Single(v=>v.Name==expected.Name);
            var pose=old.Resolved;
            Need(pose.Utc==Moment.Parse(expected.Date).Utc&&now.Resolved.Utc==pose.Utc,"wrong seasonal UTC: "+expected.Name);
            var baseline=ShaderCaptureReceipt.Pose.Of(limits.View with{Nom=expected.Name,When=Moment.Parse(expected.Date)});
            Need(old.Requested.Sha()==baseline.Sha()&&now.Requested.Sha()==baseline.Sha(),"wrong requested baseline camera/lighting/brick settings: "+expected.Name);
            // The pack and app are identical. The sole lawful View.On change is Z,
            // resolved from this measured tile; the two captures must agree exactly.
            Need(float.IsFinite(expectedZ)&&pose.Z==expectedZ&&now.Resolved.Z==expectedZ&&
                (pose with{Z=old.Requested.Z}).Sha()==old.Requested.Sha()&&
                (now.Resolved with{Z=now.Requested.Z}).Sha()==now.Requested.Sha(),"resolved camera changed settings: "+expected.Name);
            Need(old.ViewSha==pose.Sha()&&now.ViewSha==now.Resolved.Sha()&&old.ViewSha==now.ViewSha&&old.Width==now.Width&&old.Height==now.Height&&old.Exposure==now.Exposure,"different resolved view or exposure: "+old.Name);
            Need(old.Width==limits.Width&&old.Height==limits.Height,"dimensions must match fixed regional boxes: "+old.Name);
        }
    }
    public static int PairSelfCheck()
    {
        var r=new Report();r.Part(3,"shader pair contract",()=>PairContractTests(r));foreach(var c in r.All)Console.WriteLine(Report.Line(c));
        Console.WriteLine($"{r.Counts()}. Synthetic pair inputs only; no graphics card was tested.");
        return r.Count(Outcome.RED)==0?0:1;
    }
    private static void PairContractTests(Report r)
    {
        var limits=Baseline.Read();var h=new string('a',64);var other=new string('b',64);
        var aPins=new SortedDictionary<string,string>(SlangSet.Stages.ToDictionary(n=>n,n=>h),StringComparer.Ordinal);
        var bPins=new SortedDictionary<string,string>(SlangSet.Stages.ToDictionary(n=>n,n=>other),StringComparer.Ordinal);
        const float expectedZ=2000;var frames=limits.Seasons.Select(s=>{var p=ShaderCaptureReceipt.Pose.Of(limits.View with{Nom=s.Name,When=Moment.Parse(s.Date)});var actual=p with{Z=expectedZ};return new ShaderCaptureReceipt.Frame(s.Name,p,actual,actual.Sha(),limits.Width,limits.Height,h,1);}).ToArray();
        var a=new ShaderCaptureReceipt(2,"glsl",h,h,"11111111:22222222:33333333:44444444:55555555555555555555555555555555",h,4,true,aPins,frames);
        var b=a with{Backend="slang",ShaderSha=bPins};
        var p=new ShaderModuleReceipt(1,"glsl",h,aPins);var q=new ShaderModuleReceipt(1,"slang",h,bPins);
        ValidatePair(a,b,p,q,limits,expectedZ);r.Say(true,"paired distinct backend, dates, camera and module pins admitted");
        r.Refused(()=>ValidatePair(a,b with{ShaderSha=aPins},p,q,limits,expectedZ),"GLSL capture relabelled as Slang");
        r.Refused(()=>ValidatePair(a,b with{ShaderSha=aPins},p,q with{ShaderSha=aPins},limits,expectedZ),"both pin receipts carry identical backend");
        var wrong=frames.ToArray();var f0=wrong[0];var time=f0.Resolved with{Utc=wrong[1].Resolved.Utc};wrong[0]=f0 with{Resolved=time,ViewSha=time.Sha()};
        r.Refused(()=>ValidatePair(a with{Frames=wrong},b with{Frames=wrong},p,q,limits,expectedZ),"same incorrect date in both captures");
        wrong=frames.ToArray();var camera=f0.Resolved with{Az=f0.Resolved.Az+1};wrong[0]=f0 with{Requested=camera,Resolved=camera,ViewSha=camera.Sha()};
        r.Refused(()=>ValidatePair(a with{Frames=wrong},b with{Frames=wrong},p,q,limits,expectedZ),"same incorrect regional camera in both captures");
        foreach(var (bad,name) in new[]{(f0.Requested with{Oeil=300},"eye height"),(f0.Requested with{Z=100},"requested altitude"),(f0.Requested with{Trouble=3},"haze"),(f0.Requested with{Briques=[0]},"brick switch")})
        {
            wrong=frames.ToArray();wrong[0]=f0 with{Requested=bad,Resolved=bad,ViewSha=bad.Sha()};
            r.Refused(()=>ValidatePair(a with{Frames=wrong},b with{Frames=wrong},p,q,limits,expectedZ),"both captures have wrong baseline "+name);
        }
        wrong=frames.ToArray();var raised=f0.Resolved with{Z=300};wrong[0]=f0 with{Resolved=raised,ViewSha=raised.Sha()};
        r.Refused(()=>ValidatePair(a,b with{Frames=wrong},p,q,limits,expectedZ),"different resolved altitude");
        r.Refused(()=>ValidatePair(a with{Frames=wrong},b with{Frames=wrong},p,q,limits,expectedZ),"same wrong resolved altitude against verified ground");
        r.Refused(()=>ValidatePair(a,b with{Renderer="DiscreteGpu"},p,q,limits,expectedZ),"generic GPU class instead of exact adapter");
        var badIdentity="00000000:00000000:00000000:00000000:00000000000000000000000000000000";
        r.Refused(()=>ValidatePair(a with{Renderer=badIdentity},b with{Renderer=badIdentity},p,q,limits,expectedZ),"zero Vulkan UUID");
    }

    private static void One(Report r, Baseline b, Baseline.Season s, string? images, string? baseline)
    {
        string Colour(string region) => $"{region}: mean colour of the reference"; string Like(string region) => $"{region}: same drawing as the reference"; const string right = "the picture can be compared", own = "the reference is the picture recorded", whole = "whole picture: same drawing as the reference";
        void Undrawn(string why) { r.NotRun(whole, why); foreach (var k in b.Regions.Keys) r.NotRun(Like(k), why); } void Skip(string why) { foreach (var k in b.Regions.Keys) r.NotRun(Colour(k), why); r.NotRun(own, why); Undrawn(why); }
        Picture? Open(string folder, string text) { try { var p = Load(Path.Combine(folder, s.Name + ".png")); if ((p.Width, p.Height) == (b.Width, b.Height)) return p; r.Say(false, text, $"{p.Width} by {p.Height}, {b.Width} by {b.Height} expected"); } catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { r.Say(false, text, e is FileNotFoundException ? $"{s.Name}.png is missing" : e.Message); } return null; }
        if (images is null) { r.NotRun(right, "no picture given"); Skip("no picture given"); return; }
        if (Open(images, right) is not { } now) { Skip("there is no picture to compare"); return; } r.Say(true, right, $"SHA-256 {now.Sha256[..12]}; same view and same hour on the word of whoever took it");
        foreach (var (k, box) in b.Regions) { float gap = Gap(Mean(now, box), s.Colours[k]); r.Say(gap <= b.Chosen.Colour, Colour(k), $"{gap:0.0} of 255 apart at most, {b.Chosen.Colour:0} allowed"); }
        if (baseline is null) { r.NotRun(own, "no reference picture given"); Undrawn("no reference picture given"); return; } var then = Open(baseline, own); if (then is not null) r.Say(then.Sha256 == s.Sha256, own, then.Sha256[..12]); if (then?.Sha256 != s.Sha256) { Undrawn("the reference is not the one recorded"); return; }
        var map = Likeness(Luma(then), Luma(now), b.Width, b.Height); string same = now.Sha256 == then.Sha256 ? ": the two files are the same" : ""; float all = Over(map, b.Width, b.Height, [0, 0, b.Width, b.Height]);
        r.Say(all >= b.Chosen.Whole, whole, $"SSIM {all:0.0000}, {b.Chosen.Whole} asked{same}"); foreach (var (k, box) in b.Regions) { float v = Over(map, b.Width, b.Height, box); r.Say(v >= b.Chosen.Region, Like(k), $"SSIM {v:0.0000}, {b.Chosen.Region} asked{same}"); }
    }

    /// <summary>The comparison is tried on pictures made up here: it must see what it is there to see.</summary>
    private static void Itself(Report r)
    {
        const int w = 96, h = 64; var chance = new Random(3); var plain = new byte[w * h * 4]; for (int i = 0; i < plain.Length; i += 4) plain[i] = plain[i + 1] = plain[i + 2] = (byte)(100 + 60 * MathF.Sin(i / 4 % w / 5f) + chance.Next(20)); Picture P(byte[] a) => new(a, w, h, ""); float[] Map(byte[] a) => Likeness(Luma(P(plain)), Luma(P(a)), w, h); int[] left = [0, 0, 40, h], right = [56, 0, w, h];
        r.Say(Over(Map(plain), w, h, [0, 0, w, h]) > 0.99999f, "a picture is like itself"); var part = (byte[])plain.Clone(); for (int y = 0; y < h; y++) for (int x = 56; x < w; x++) part.AsSpan((y * w + x) * 4, 3).Fill(128); var m = Map(part); r.Say(Over(m, w, h, left) > 0.99999f && Over(m, w, h, right) < 0.5f, "a part wiped out is seen, there and nowhere else");
        var dim = plain.Select((v, i) => i % 4 == 3 ? v : (byte)(v * 0.9f)).ToArray(); r.Say(Over(Map(dim), w, h, left) > 0.97f && Gap(Mean(P(plain), left), Mean(P(dim), left)) > 8, "a picture a tenth darker passes for the same drawing, and its mean colour tells");
    }

    private static float[] Mean(Picture p, int[] box) { double r = 0, g = 0, b = 0; for (int y = box[1]; y < box[3]; y++) for (int x = box[0]; x < box[2]; x++) { int k = (y * p.Width + x) * 4; r += p.Rgba[k]; g += p.Rgba[k + 1]; b += p.Rgba[k + 2]; } double n = (box[2] - box[0]) * (box[3] - box[1]); return [(float)(r / n), (float)(g / n), (float)(b / n)]; }
    private static float Gap(float[] a, float[] b) => a.Zip(b, (x, y) => MathF.Abs(x - y)).Max();
    private static float[] Luma(Picture p) { var l = new float[p.Width * p.Height]; for (int i = 0; i < l.Length; i++) l[i] = 0.2126f * p.Rgba[i * 4] + 0.7152f * p.Rgba[i * 4 + 1] + 0.0722f * p.Rgba[i * 4 + 2]; return l; }

    private const int Reach = 5; // an 11 by 11 window, of 1.5 pixels
    private static float[] Likeness(float[] a, float[] b, int w, int h)
    {
        var k = new float[2 * Reach + 1]; for (int i = 0; i < k.Length; i++) k[i] = MathF.Exp(-(i - Reach) * (i - Reach) / 4.5f); float sum = k.Sum(); for (int i = 0; i < k.Length; i++) k[i] /= sum;
        float[] Blur(Func<int, float> of)
        {
            var side = new float[w * h]; var o = new float[w * h]; Parallel.For(0, h, y => { for (int x = Reach; x < w - Reach; x++) { float s = 0; for (int i = -Reach; i <= Reach; i++) s += k[i + Reach] * of(y * w + x + i); side[y * w + x] = s; } });
            Parallel.For(Reach, h - Reach, y => { for (int x = Reach; x < w - Reach; x++) { float s = 0; for (int i = -Reach; i <= Reach; i++) s += k[i + Reach] * side[(y + i) * w + x]; o[y * w + x] = s; } }); return o;
        }
        float[] ma = Blur(i => a[i]), mb = Blur(i => b[i]), aa = Blur(i => a[i] * a[i]), bb = Blur(i => b[i] * b[i]), ab = Blur(i => a[i] * b[i]), map = new float[w * h]; const float c1 = 6.5025f, c2 = 58.5225f; // (0.01 and 0.03 of 255), squared
        for (int i = 0; i < map.Length; i++) map[i] = (2 * ma[i] * mb[i] + c1) * (2 * (ab[i] - ma[i] * mb[i]) + c2) / ((ma[i] * ma[i] + mb[i] * mb[i] + c1) * (aa[i] - ma[i] * ma[i] + bb[i] - mb[i] * mb[i] + c2)); return map;
    }
    /// <summary>Mean likeness over a box, without the rim where the window would leave the picture.</summary>
    private static float Over(float[] map, int w, int h, int[] box) { double s = 0; int n = 0; for (int y = Math.Max(box[1], Reach); y < Math.Min(box[3], h - Reach); y++) for (int x = Math.Max(box[0], Reach); x < Math.Min(box[2], w - Reach); x++) { s += map[y * w + x]; n++; } return (float)(s / n); }

    public static string Describe(string folder) { var b = Baseline.Read(); return JsonSerializer.Serialize(b.Seasons.Select(s => { var p = Load(Path.Combine(folder, s.Name + ".png")); if ((p.Width, p.Height) != (b.Width, b.Height)) throw new InvalidDataException($"{s.Name}.png: {b.Width} by {b.Height} expected"); return s with { Sha256 = p.Sha256, Colours = b.Regions.ToDictionary(k => k.Key, k => Mean(p, k.Value).Select(v => MathF.Round(v, 1)).ToArray()) }; }), Receipt.Json); }
}
