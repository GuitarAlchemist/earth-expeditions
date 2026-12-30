using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Brutal.GlfwApi;
using Brutal.Numerics;
using EarthExpeditions;
using Pack = EarthExpeditions.Pack;

// EarthExpeditions [--lang fr|en] [--shaders glsl|slang] [--pack DIR [--unpinned-pack] | --packs DIR] [--packs-key PUBLIC] [--reserve DIR] [--views FILE.json --capture DIR] [--size W H] [--samples N]
// EarthExpeditions --import DIR | --places | --back | --forget | --check     none of these opens a window
string? capture = null, viewsPath = null; var home = AppContext.BaseDirectory; string? packed = null, packKey = null; string reserve = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EarthExpeditions", "places"); string pack = Path.Combine(home, "packs", "gavarnie"); var size = new int2(1600, 900); int samples = 4; bool check = false, start = false, pinned = true, places = false, back = false, forget = false; bool weather = false; bool slang = true, shaderCheck = false, runtimeShaderCheck = false; string? asked = null, bring = null, chosen = null, moduleReceipt = null;
for (int i = 0; i < args.Length; i++)
    switch (args[i])
    {
        case "--pack" when i + 1 < args.Length: chosen = pack = args[++i]; break;
        case "--lang" when i + 1 < args.Length && args[i + 1] is "fr" or "en": asked = args[++i]; break;
        case "--shaders" when i + 1 < args.Length && args[i + 1] is "glsl" or "slang": slang = args[++i] == "slang"; break;
        case "--import" when i + 1 < args.Length: bring = args[++i]; break;
        case "--places": places = true; break;
        case "--back": back = true; break;
        case "--forget": forget = true; break;
        case "--packs" when i + 1 < args.Length: packed = args[++i]; break;
        case "--packs-key" when i + 1 < args.Length: packKey = args[++i]; break;
        case "--reserve" when i + 1 < args.Length: reserve = args[++i]; break;
        case "--views" when i + 1 < args.Length: viewsPath = args[++i]; break;
        case "--capture" when i + 1 < args.Length: capture = args[++i]; break;
        case "--samples" when i + 1 < args.Length: samples = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
        case "--size" when i + 2 < args.Length: size = new(int.Parse(args[i + 1], CultureInfo.InvariantCulture), int.Parse(args[i + 2], CultureInfo.InvariantCulture)); i += 2; break;
        case "--unpinned-pack": pinned = false; break;
        case "--weather": weather = true; break;
        case "--check": check = true; break;
        case "--shader-check": shaderCheck = true; break;
        case "--shader-runtime-check": runtimeShaderCheck = true; break;
        case "--shader-module-receipt" when i+1<args.Length: moduleReceipt=args[++i];break;
        case "--start-screens": start = true; break; // with --capture: saves the logo and credits screens
        default: Texts.French = Language.Now(asked, kept: capture is null); Console.Error.WriteLine(Texts.Of($"Argument inconnu : {args[i]}", $"Unknown argument: {args[i]}")); return 2;
    }
Texts.French = capture is not null ? asked != "en" : Language.Now(asked, kept: true); // a capture never depends on this computer's own language
try
{
    if (runtimeShaderCheck || shaderCheck || check || moduleReceipt is not null)
    {
        Shaders.Choose(slang);
        if(moduleReceipt is not null)
        {
            new ShaderModuleReceipt(1,slang?"slang":"glsl",ShaderCaptureReceipt.HashFile(typeof(Shaders).Assembly.Location),Shaders.LoadedHashes()).Write(moduleReceipt);
            return 0;
        }
        if (runtimeShaderCheck) return EngineChecks.RuntimeShaders();
        if (shaderCheck) return EngineChecks.ShaderChecks(slang);
        return EngineChecks.Run(slang);
    }
    // what came with the app: a signed, light place that needs no network, and the public key whose signature is believed
    string supplied = Path.Combine(home, "packs", "start"), keyFile = Path.Combine(home, "packs", "public-key.txt"); if (packKey is null && File.Exists(keyFile)) packKey = File.ReadAllText(keyFile).Trim(); bool comes = File.Exists(Path.Combine(supplied, AssetPacks.PackManifest.FileName));
    void Sound(string folder) { using var p = Pack.Open(folder, pinned); p.Verify(); } string Key() => packKey ?? throw new InvalidDataException(Texts.Of("il manque la clé publique : --packs-key", "the public key is missing: --packs-key")); static string Mb(long b) => $"{b / 1e6:0} " + Texts.Of("Mo", "MB");
    Shelf Places() => new(reserve, Sound);
    void Bring(Shelf shelf, string from)
    {
        var sources = comes && Path.GetFullPath(from) != supplied ? new PackFolders(View.LocalPath(from), supplied) : new PackFolders(View.LocalPath(from)); var signed = sources.Manifest(); var m = signed.Open(Key()); var g = Shelf.Best(m, sources); var cost = shelf.Cost(m, Shelf.Id(signed), g, comes ? new PackFolders(supplied) : null);
        Console.WriteLine(Texts.Of($"Lieu {g.Name}, version {m.Release} : {Mb(cost.Download)} à apporter, {Mb(cost.Installed)} une fois en place, {Mb(cost.Peak)} au plus pendant le changement, {Mb(cost.After)} ensuite avec le lieu précédent", $"Place {g.Name}, release {m.Release}: {Mb(cost.Download)} to bring, {Mb(cost.Installed)} once laid out, {Mb(cost.Peak)} at most during the change, {Mb(cost.After)} afterwards with the place before"));
        var clock = Stopwatch.StartNew(); bool changed = shelf.Import(sources, Key()); Console.WriteLine((changed ? Texts.Of("En place et contrôlé", "In place and checked") : Texts.Of("Déjà en place, contrôlé", "Already in place, checked")) + $", {clock.Elapsed.TotalSeconds:0.0} s");
    }
    if (places || back || forget || bring is not null)
    {
        var shelf = Places(); if (back) Console.WriteLine(Texts.Of("Retour au lieu précédent : ", "Back to the place before: ") + shelf.Back()); if (bring is not null) Bring(shelf, bring); if (forget) shelf.Forget(); var s = shelf.Read();
        Console.WriteLine(s is null ? Texts.Of("Aucun lieu gardé", "No place kept") : Texts.Of($"Montré : {s.Now}\nGardé pour revenir : {s.Before?.ToString() ?? "rien"}\nPlace prise : {Mb(shelf.Used())}", $"Shown: {s.Now}\nKept to go back to: {s.Before?.ToString() ?? "nothing"}\nRoom taken: {Mb(shelf.Used())}")); return 0;
    }
    if (weather && !slang) throw new InvalidDataException("Experimental weather requires the Slang backend");
    Shaders.Choose(slang); // Entire Slang set admitted before a window or a Vulkan allocation.
    Shaders.Freeze(); // one exact immutable set for overlay and every scene pipeline until restart
    View[] views = viewsPath is null ? View.Start : View.Load(viewsPath);
    if (weather) views = views.Select(v => v.WithWeather()).ToArray();
    if (!slang && views.Any(v => v.Briques.Length > 12 && v.Briques[12] > 0))
        throw new InvalidDataException("Experimental weather requires the Slang backend");
    if (capture is not null)
    {
        capture = View.CaptureFolder(capture, start ? ["logo", "credits"] : views.Select(v => v.Nom));
        if(!start&&Path.Exists(Path.Combine(capture,ShaderCaptureReceipt.FileName)))throw new InvalidDataException("Capture receipt already exists: nothing is overwritten.");
    }
    bool seen = false; if (!start && (chosen is null || packed is not null))
    {
        // signed packs are laid out once, whole or not at all, then read like any other place
        var shelf = Places(); if (packed is not null) Bring(shelf, packed); else if (comes && shelf.Read() is null) Bring(shelf, supplied);
        if (shelf.Open() is { } kept) { (pack, seen) = (kept.Folder, true); if (kept.Told is { } why) Console.WriteLine(Texts.Of("Le dernier lieu est abîmé, le précédent est montré : ", "The newest place is damaged, the one before is shown: ") + why); }
    }
    using var files = start ? null : Pack.Open(pack, pinned); if (!seen) files?.Verify(); // all of it checked before any window or graphics memory
    if (!Glfw.Init()) { Console.Error.WriteLine(Texts.Of("Aucun système de fenêtres", "No window system")); return 1; }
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
        using var scene = new Scene(gpu, files!); Console.WriteLine($"GPU {gpu.Name}, {(int)gpu.Samples} samples; {scene.MapBytes / 1048576} MB of maps; {Shaders.Told}");
        View Stand(View v) => v.On(scene.Ground);
        bool Draw(View v, string? file, bool help, bool live, string? note = null) { words.Clear(); if (v.Lunette > 0) { var seen = Scope.Range(scene.Ground, v); Screens.Glass(words, gpu.Size, v, seen.Hit ? Scope.Useful(v.Fov, (float)gpu.Size.Width / gpu.Size.Height, seen) : Scope.Most, seen, live); } if (v.Mots) Screens.Status(words, gpu.Size, v, scene.Light, help, files!.Starter); if (note is not null) Screens.Note(words, gpu.Size, note); return gpu.Ready() && gpu.Draw((cb, slot) => scene.Draw(cb, slot, v), (cb, slot) => { scene.Develop(cb, slot, 1); words.Draw(cb, slot); }, file); }
        if (capture is not null)
        {
            (Moment, float)? lit = null;var shaderFrames=new List<ShaderCaptureReceipt.Frame>();
            foreach (var raw in views)
            {
                var v = Stand(raw); var clock = Stopwatch.StartNew(); if (lit != (v.When, v.Trouble)) { scene.Set(Lighting.Make(scene.Ground, v.When, v.Trouble, 1)); lit = (v.When, v.Trouble); }
                bool done = false; for (int k = 0; k < 3 && !done; k++) { Glfw.PollEvents(); done = Draw(v, Path.Combine(capture, v.Nom + ".png"), v.Aide, v.Aide); }
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"VIEW {v.Nom}: {(done ? "saved" : "FAILED")} {gpu.Size}; sun {scene.Light.SunHeight:0.0} deg; light {scene.Light.Milliseconds:0} ms; exposure {scene.Exposure:0.0}; {scene.Triangles} triangles, {scene.Spots} spots, {scene.Draws} draws; {clock.ElapsedMilliseconds} ms in all")); if (!done) return 1;
                shaderFrames.Add(ShaderCaptureReceipt.Record(capture,raw,v,gpu.Size.Width,gpu.Size.Height,scene.Exposure));
            }
            var shaderPins=Shaders.LoadedHashes();
            new ShaderCaptureReceipt(2,slang?"slang":"glsl",ShaderCaptureReceipt.HashFile(typeof(Shaders).Assembly.Location),files!.ManifestSha,gpu.AdapterIdentity,
                ShaderCaptureReceipt.Sha(System.Text.Encoding.UTF8.GetBytes(Environment.MachineName)),(int)gpu.Samples,Texts.French,shaderPins,[..shaderFrames]).Write(capture);
            return 0;
        }
        return Visit.Run(window, gpu, scene, words, views, Stand, (v, help, live, note) => Draw(v, null, help, live, note));
    }
    finally { Glfw.Terminate(); }
}
catch (Exception e) when (e is InvalidDataException or IOException or JsonException or NotSupportedException or UnauthorizedAccessException) { Console.Error.WriteLine(Texts.Of("Arrêt : ", "Stopped: ") + e.Message); return 2; }
