using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Brutal.GlfwApi;
using Brutal.Numerics;
using EarthExpeditions;

// EarthExpeditions [--pack DIR] [--views FILE.json --capture DIR] [--size W H] [--samples N] [--check]
string? capture = null, viewsPath = null; var home = AppContext.BaseDirectory; string pack = Path.Combine(home, "packs", "gavarnie"); var size = new int2(1600, 900); int samples = 4; bool check = false, start = false;
for (int i = 0; i < args.Length; i++)
    switch (args[i])
    {
        case "--pack" when i + 1 < args.Length: pack = args[++i]; break;
        case "--views" when i + 1 < args.Length: viewsPath = args[++i]; break;
        case "--capture" when i + 1 < args.Length: capture = args[++i]; break;
        case "--samples" when i + 1 < args.Length: samples = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
        case "--size" when i + 2 < args.Length: size = new(int.Parse(args[i + 1], CultureInfo.InvariantCulture), int.Parse(args[i + 2], CultureInfo.InvariantCulture)); i += 2; break;
        case "--check": check = true; break;
        case "--start-screens": start = true; break; // with --capture: saves the logo and credits screens
        default: Console.Error.WriteLine($"Unknown argument {args[i]}"); return 2;
    }
try
{
    if (check) return Checks.Run();
    View[] views = viewsPath is null ? [new() { Nom = "bellevue", X = 720, Y = 2060, Az = 178.7f, El = 8, Fov = 62, Mots = true }] : JsonSerializer.Deserialize<View[]>(File.ReadAllText(viewsPath), View.Json) ?? [];
    if (views.Length == 0) throw new InvalidDataException("No view");
    if (!Glfw.Init()) { Console.Error.WriteLine("No window system"); return 1; }
    try
    {
        Glfw.WindowHint(GlfwWindowHint.ClientApi, 0); if (capture is not null) Glfw.WindowHint(GlfwWindowHint.Visible, 0);
        using var window = Glfw.CreateWindow(new GlfwWindow.CreateInfo { Title = "Earth Expeditions", Size = size }); using var gpu = new Gpu(window, samples); using var words = new Overlay(gpu);
        if (capture is not null) Directory.CreateDirectory(capture);
        if (start && capture is not null)
        {
            void Shot(Action draw, string name) { words.Clear(); draw(); for (int k = 0; k < 3; k++) { Glfw.PollEvents(); if (gpu.Ready() && gpu.Draw(null, words.Draw, Path.Combine(capture!, name))) return; } throw new InvalidOperationException(name); }
            Shot(() => Screens.Framework(words, gpu.Size, 1), "logo.png"); Shot(() => Screens.Credits(words, gpu.Size), "credits.png"); return 0;
        }
        // the framework's logo comes first, whole and still long enough to be read, while the place loads
        if (capture is null) { var shown = Stopwatch.StartNew(); while (shown.Elapsed.TotalSeconds < 3 && !window.ShouldClose) { Glfw.PollEvents(); double s = shown.Elapsed.TotalSeconds; words.Clear(); Screens.Framework(words, gpu.Size, (float)Math.Clamp(Math.Min(s / 0.4, (3 - s) / 0.4), 0, 1)); if (gpu.Ready()) gpu.Draw(null, words.Draw, null); } if (window.ShouldClose) return 0; words.Clear(); Screens.Loading(words, gpu.Size); if (gpu.Ready()) gpu.Draw(null, words.Draw, null); }
        using var scene = new Scene(gpu, pack); Console.WriteLine($"GPU {gpu.Name}, {(int)gpu.Samples} samples; {scene.MapBytes / 1048576} MB of maps");
        View Stand(View v) => v with { Z = v.Z != 0 ? v.Z : scene.Ground.Height(v.X, v.Y) + v.Oeil };
        bool Draw(View v, string? file, bool help) { words.Clear(); if (v.Mots) Screens.Status(words, gpu.Size, v, scene.Light, help); return gpu.Ready() && gpu.Draw((cb, slot) => scene.Draw(cb, slot, v, Season.Of(new(v.Date))), (cb, slot) => { scene.Develop(cb, slot, 1); words.Draw(cb, slot); }, file); }
        if (capture is not null)
        {
            (DateTime, float)? lit = null;
            foreach (var raw in views)
            {
                var v = Stand(raw); var clock = Stopwatch.StartNew(); if (lit != (v.Date, v.Trouble)) { scene.Set(Lighting.Make(scene.Ground, new(v.Date), v.Trouble, 1)); lit = (v.Date, v.Trouble); }
                bool done = false; for (int k = 0; k < 3 && !done; k++) { Glfw.PollEvents(); done = Draw(v, Path.Combine(capture, v.Nom + ".png"), false); }
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"VIEW {v.Nom}: {(done ? "saved" : "FAILED")} {gpu.Size}; sun {scene.Light.SunHeight:0.0} deg; light {scene.Light.Milliseconds:0} ms; exposure {scene.Exposure:0.0}; {scene.Triangles} triangles, {scene.Draws} draws; {clock.ElapsedMilliseconds} ms in all")); if (!done) return 1;
            }
            return 0;
        }
        return Visit.Run(window, gpu, scene, words, views, Stand, Draw);
    }
    finally { Glfw.Terminate(); }
}
catch (Exception e) when (e is InvalidDataException or IOException or JsonException or NotSupportedException) { Console.Error.WriteLine(e.Message); return 2; }
