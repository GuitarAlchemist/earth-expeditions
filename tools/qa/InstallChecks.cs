using System.Text.RegularExpressions;

namespace EarthExpeditions.Qa;

/// <summary>Gate 5: what the sources alone can tell of a clean install. The install itself is not played yet.</summary>
internal static partial class InstallChecks
{
    /// <summary>Each source of the place's data, and the words of the credits screen that name it.</summary>
    private static readonly Dictionary<string, string> Named = new() { ["ign-lidar-hd"] = "IGN, LiDAR HD", ["ign-bd-ortho"] = "BD ORTHO", ["ign-cosia"] = "CoSIA", ["copernicus-dem"] = "Copernicus WorldDEM-30", ["sentinel-2"] = "données Copernicus Sentinel modifiées", ["photo-gavarnie"] = "Wikimedia Commons, CC BY-SA 4.0", ["brutal"] = "BRUTAL game development framework is Copyright (c) 2024 Ahwoo Limited.", ["ga-brutal"] = "GuitarAlchemist/ga-brutal", ["letters"] = "DejaVu Sans", ["stars"] = "Hipparcos" };
    [GeneratedRegex(@"System\.Net\b|HttpClient|WebRequest|TcpClient|UdpClient|Socket|\bDns\b|Process\.Start|DllImport|LibraryImport")] private static partial Regex Network();
    [GeneratedRegex(@"^    ""([\w-]+)"": """, RegexOptions.Multiline)] private static partial Regex PackSource();
    [GeneratedRegex(@"\((LICENSES/[^)]+|NOTICE\.txt)\)")] private static partial Regex Link();

    public static void Run(Report r)
    {
        r.Part(5, "sources", () =>
        {
            bool was = Texts.French; Texts.French = false; var english = string.Join('\n', Texts.Credits); Texts.French = true; var french = Texts.Credits; Texts.French = was; var words = string.Join('\n', french); r.Say(Named.Where(n => n.Key != "sentinel-2").All(n => english.Contains(n.Value, StringComparison.Ordinal)) && english.Contains("modified Copernicus Sentinel data", StringComparison.Ordinal), "the English credits name every source too"); var unnamed = Named.Where(n => !words.Contains(n.Value, StringComparison.Ordinal)).Select(n => n.Key).ToArray(); r.Say(unnamed.Length == 0, "the credits screen names every source", unnamed.Length == 0 ? null : string.Join(", ", unnamed));
            var ign = french.First(l => l.Contains("IGN", StringComparison.Ordinal)); const string dated = "the IGN credit gives the date of its data"; if (Regex.IsMatch(ign, @"\b20\d\d\b")) r.Say(true, dated); else r.Hold(dated, "the Licence Ouverte asks for the source and its date; the screen gives no date");
            var linked = typeof(InstallChecks).Assembly.GetReferencedAssemblies().Select(a => a.Name!).Where(a => a.StartsWith("System.Net", StringComparison.Ordinal)).ToArray(); r.Say(linked.Length == 0, "the sources shared with the app, once compiled, are tied to no network library");
            string[] ofSources = ["no source of the app names a network type, starts a program or calls a system library by itself", "every licence the notices point to is there", "the build puts notices and licences beside the program", "every source the place tools write is one the credits know"];
            var root = new DirectoryInfo(AppContext.BaseDirectory); while (root is not null && !File.Exists(Path.Combine(root.FullName, "src", "EarthExpeditions", "EarthExpeditions.csproj"))) root = root.Parent; if (root is null) { foreach (var t in ofSources) r.NotRun(t, "the sources are not around this program"); return; }
            string Text(params string[] at) => File.ReadAllText(Path.Combine([root.FullName, .. at])); var app = Path.Combine(root.FullName, "src", "EarthExpeditions"); var files = Directory.GetFiles(app, "*.cs", SearchOption.AllDirectories).Where(f => !Path.GetRelativePath(app, f).Split(Path.DirectorySeparatorChar).Any(d => d is "obj" or "bin")).ToArray();
            var talks = files.Where(f => Network().IsMatch(File.ReadAllText(f))).Select(Path.GetFileName).ToArray(); r.Say(talks.Length == 0, ofSources[0], $"{files.Length} files read as text; what the BRUTAL packages do inside is not checked{(talks.Length == 0 ? "" : ": " + string.Join(", ", talks))}");
            var third = Text("THIRD_PARTY.md"); var points = Link().Matches(third).Select(m => m.Groups[1].Value).Distinct().ToArray(); var gone = points.Where(p => Path.Combine(root.FullName, p) is var at && !(Directory.Exists(at) ? Directory.EnumerateFiles(at).Any() : File.Exists(at) && new FileInfo(at).Length > 0)).ToArray(); r.Say(points.Length >= 5 && gone.Length == 0, ofSources[1], gone.Length == 0 ? $"{points.Length} links" : string.Join(", ", gone));
            var project = Text("src", "EarthExpeditions", "EarthExpeditions.csproj"); r.Say(project.Contains(@"..\..\NOTICE.txt;..\..\THIRD_PARTY.md"" CopyToOutputDirectory", StringComparison.Ordinal) && project.Contains(@"..\..\LICENSES\**\*.txt"" LinkBase=""LICENSES"" CopyToOutputDirectory", StringComparison.Ordinal), ofSources[2]);
            var keys = PackSource().Matches(Text("tools", "gavarnie", "manifeste.py")).Select(m => m.Groups[1].Value).Where(k => !k.Contains('.')).ToArray(); r.Say(keys.Length > 0 && keys.All(Named.ContainsKey), ofSources[3], string.Join(", ", keys));
        });
        r.Part(5, "places", () => ShelfChecks.Run(r)); r.Part(5, "install", () => { foreach (var what in new[] { "Windows: starts from a new folder, with no SDK and no repository", "Linux: starts from a new folder, with no SDK and no repository", "the package's SHA-256 is the one published", "removing it leaves nothing behind" }) r.NotRun(what, "no package is made yet"); });
    }
}
