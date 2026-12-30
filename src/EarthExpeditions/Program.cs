using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Brutal.GlfwApi;
using Brutal.Numerics;
using EarthExpeditions;
using Pack = EarthExpeditions.Pack;

// EarthExpeditions [--pack DIR | --packs DIR --packs-key PUBLIC [--reserve DIR]] [--unpinned-pack] [--views FILE.json --capture DIR] [--size W H] [--samples N] [--check]
string? capture = null, viewsPath = null; var home = AppContext.BaseDirectory; string? packed = null, packKey = null; string reserve = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EarthExpeditions", "places"); string pack = Path.Combine(home, "packs", "gavarnie"); var size = new int2(1600, 900); int samples = 4; bool check = false, start = false, pinned = true;
for (int i = 0; i < args.Length; i++)
    switch (args[i])
    {
        case "--pack" when i + 1 < args.Length: pack = args[++i]; break;
        case "--packs" when i + 1 < args.Length: packed = args[++i]; break;
        case "--packs-key" when i + 1 < args.Length: packKey = args[++i]; break;
        case "--reserve" when i + 1 < args.Length: reserve = args[++i]; break;
        case "--views" when i + 1 < args.Length: viewsPath = args[++i]; break;
        case "--capture" when i + 1 < args.Length: capture = args[++i]; break;
        case "--samples" when i + 1 < args.Length: samples = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
        case "--size" when i + 2 < args.Length: size = new(int.Parse(args[i + 1], CultureInfo.InvariantCulture), int.Parse(args[i + 2], CultureInfo.InvariantCulture)); i += 2; break;
        case "--unpinned-pack": pinned = false; break;
        case "--check": check = true; break;
        case "--start-screens": start = true; break; // with --capture: saves the logo and credits screens
        default: Console.Error.WriteLine($"Unknown argument {args[i]}"); return 2;
    }
try
{
    if (check) return EngineChecks.Run();
    View[] views = viewsPath is null ? [View.First] : View.Load(viewsPath);
    if (capture is not null) capture = View.CaptureFolder(capture, start ? ["logo", "credits"] : views.Select(v => v.Nom));
    if (packed is not null && !start)
    {
        // signed packs are laid out once, whole or not at all, then read like any other place
        var work = new AssetPacks.PackReserve(View.PlainPath(reserve), new AssetPacks.PackFolder(View.LocalPath(packed)), 1L << 30, [], packKey ?? throw new InvalidDataException("--packs needs --packs-key")).Make("gavarnie", []);
        Console.WriteLine($"PACKS: {work.FilesWritten} files, {work.BytesWritten / 1048576} MB written, {work.TotalMs:0} ms"); pack = Path.Combine(reserve, "gavarnie");
    }
    using var files = start ? null : Pack.Open(pack, pinned); files?.Verify(); // all of it checked before any window or graphics memory
    if (!Glfw.Init()) { Console.Error.WriteLine("No window system"); return 1; }
    try
    {
        Glfw.WindowHint(GlfwWindowHint.ClientApi, 0); if (capture is not null && Splash.MayHide) Glfw.WindowHint(GlfwWindowHint.Visible, 0);
        using var window = Glfw.CreateWindow(new GlfwWindow.CreateInfo { Title = "Earth Expeditions", Size = size }); using var gpu = new Gpu(window, samples); using var words = new Overlay(gpu);
        if (start && capture is not null)
        {
            void Shot(Action draw, string name) { words.Clear(); draw(); for (int k = 0; k < 3; k++) { Glfw.PollEvents(); if (gpu.Ready() && gpu.Draw(null, words.Draw, Path.Combine(capture!, name))) return; } throw new InvalidOperationException(name); }
            Shot(() => Screens.Framework(words, gpu.Size, 1), "logo.png"); Shot(() => Screens.Credits(words, gpu.Size), "credits.png"); return 0;
        }
        // the framework's logo comes first, whole and still long enough to be read, before the place loads
        if (!Splash.Show(window, gpu, words, hidden: capture is not null && Splash.MayHide)) return 0;
        using var scene = new Scene(gpu, files!); Console.WriteLine($"GPU {gpu.Name}, {(int)gpu.Samples} samples; {scene.MapBytes / 1048576} MB of maps");
        View Stand(View v) => v.On(scene.Ground);
        bool Draw(View v, string? file, bool help, bool live) { words.Clear(); if (v.Lunette > 0) { var seen = Scope.Range(scene.Ground, v); Screens.Glass(words, gpu.Size, v, seen.Hit ? Scope.Useful(v.Fov, (float)gpu.Size.Width / gpu.Size.Height, seen) : Scope.Most, seen, live); } if (v.Mots) Screens.Status(words, gpu.Size, v, scene.Light, help); return gpu.Ready() && gpu.Draw((cb, slot) => scene.Draw(cb, slot, v), (cb, slot) => { scene.Develop(cb, slot, 1); words.Draw(cb, slot); }, file); }
        if (capture is not null)
        {
            (Moment, float)? lit = null;
            foreach (var raw in views)
            {
                var v = Stand(raw); var clock = Stopwatch.StartNew(); if (lit != (v.When, v.Trouble)) { scene.Set(Lighting.Make(scene.Ground, v.When, v.Trouble, 1)); lit = (v.When, v.Trouble); }
                bool done = false; for (int k = 0; k < 3 && !done; k++) { Glfw.PollEvents(); done = Draw(v, Path.Combine(capture, v.Nom + ".png"), false, false); }
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"VIEW {v.Nom}: {(done ? "saved" : "FAILED")} {gpu.Size}; sun {scene.Light.SunHeight:0.0} deg; light {scene.Light.Milliseconds:0} ms; exposure {scene.Exposure:0.0}; {scene.Triangles} triangles, {scene.Spots} spots, {scene.Draws} draws; {clock.ElapsedMilliseconds} ms in all")); if (!done) return 1;
            }
            return 0;
        }
        return Visit.Run(window, gpu, scene, words, views, Stand, Draw);
    }
    finally { Glfw.Terminate(); }
}
catch (Exception e) when (e is InvalidDataException or IOException or JsonException or NotSupportedException or UnauthorizedAccessException) { Console.Error.WriteLine(e.Message); return 2; }
