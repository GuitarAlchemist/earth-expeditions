using System.Numerics;
using System.Text.Json;

namespace EarthExpeditions;

/// <summary>Where the eye stands, when, and what is switched on. Angles in degrees, azimuth from the grid's north; metres from the centre of the map.</summary>
internal sealed record View
{
    public static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, AllowDuplicateProperties = false, ReadCommentHandling = JsonCommentHandling.Skip };
    public string Nom { get; init; } = "vue";
    public float X { get; init; }
    public float Y { get; init; }
    public float Z { get; init; }
    public float Oeil { get; init; } = 1.7f;
    public float Az { get; init; }
    public float El { get; init; }
    public float Roulis { get; init; }
    public float Fov { get; init; } = 60;
    /// <summary>French legal time, summer time included.</summary>
    public string? Date { init => When = Moment.Parse(value); }
    [System.Text.Json.Serialization.JsonIgnore] public Moment When { get; init; } = Season.Ready[2];
    public float Trouble { get; init; } = 1;
    /// <summary>0: chosen from the light. Clarte then moves it, in stops.</summary>
    public float Exposition { get; init; }
    public float Clarte { get; init; }
    public float Temps { get; init; }
    public float Essai { get; init; }
    public float ErreurPixels { get; init; } = 0.7f;
    /// <summary>Metres kept free of leaves around the eye.</summary>
    public float Degage { get; init; } = 3;
    /// <summary>Smallest useful width of a forest spot, in pixels.</summary>
    public float TachePixels { get; init; } = 1.0f;
    /// <summary>A share from 0 to 1 per brick; the thirteenth weather brick defaults off, older bricks default on.</summary>
    public float[] Briques { get; init; } = [];
    // Weather is the thirteenth brick, unlike older bricks absent means OFF.
    public float Brick(int i) => i < Briques.Length ? Briques[i] : i == 12 ? 0 : 1;
    public View WithWeather() => this with { Briques = [.. Enumerable.Range(0,12).Select(Brick), 1f] };
    public View ToggleBricks(ref float[]? weatherBricks)
    {
        if (weatherBricks is not null)
        {
            var saved = weatherBricks; weatherBricks = null;
            return this with { Briques = saved };
        }
        if (Brick(12) > 0)
        {
            weatherBricks = [.. Briques]; return this with { Briques = new float[13] };
        }
        return this with { Briques = Briques.Length == 0 ? new float[16] : [] };
    }
    public void GuardWeatherBackend(bool slang)
    {
        if (!slang && Brick(12) > 0) throw new InvalidDataException("Experimental weather requires the Slang backend");
    }
    public bool Mots { get; init; }
    /// <summary>In a capture: shows the keys too, as a live visit does.</summary>
    public bool Aide { get; init; }
    /// <summary>Power of the telescope for this picture; 0: no telescope. In a view file it may go past the useful limit, and the words say so.</summary>
    public float Lunette { get; init; }
    private const long FileLimit = 1 << 20; private const int Most = 256;

    /// <summary>Views from a file: plain names that can only become files of the capture folder, and numbers that are numbers.</summary>
    public static View[] Load(string path)
    {
        var file = new FileInfo(LocalPath(path)); if (!file.Exists) throw new InvalidDataException($"{path} is missing"); if (file.Length > FileLimit) throw new InvalidDataException($"{path}: over 1 MB");
        var views = JsonSerializer.Deserialize<View[]>(File.ReadAllText(file.FullName), Json) ?? []; if (views.Length is 0 or > Most) throw new InvalidDataException($"{path}: 1 to {Most} views expected"); var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var v in views)
        {
            if (v is null) throw new InvalidDataException($"{path}: an empty view"); CheckName(v.Nom); if (!names.Add(v.Nom)) throw new InvalidDataException($"Two views are named {v.Nom}");
            float[] all = [v.X, v.Y, v.Z, v.Oeil, v.Az, v.El, v.Roulis, v.Fov, v.Trouble, v.Exposition, v.Clarte, v.Temps, v.Essai, v.ErreurPixels, v.TachePixels, v.Degage, v.Lunette, .. v.Briques ?? throw new InvalidDataException($"{v.Nom}: briques")];
            if (!all.All(float.IsFinite) || MathF.Abs(v.X) > 2490 || MathF.Abs(v.Y) > 2490 || v.Z is < -500 or > 9000 || v.Oeil is < 0 or > 3000 || MathF.Abs(v.Az) > 720 || MathF.Abs(v.El) > 90 || MathF.Abs(v.Roulis) > 180 || v.Exposition is < 0 or > 10_000 || MathF.Abs(v.Clarte) > 10 || v.Temps is < 0 or > 1e6f || MathF.Abs(v.Essai) > 100 || v.Degage is < 0 or > 200 || v.Briques.Any(b => b is < 0 or > 1) || v.Fov is < 1 or > 150 || v.Lunette is not (0 or (>= 1 and <= Scope.Most)) || v.Trouble is < 0.1f or > 20 || v.ErreurPixels is < 0.05f or > 50 || v.TachePixels is < 0.05f or > 50 || v.Briques.Length > 13) throw new InvalidDataException($"{v.Nom}: a value is out of range");
        }
        return views;
    }

    public static void CheckName(string? name)
    {
        bool plain = name is { Length: > 0 and <= 64 } && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') && char.IsAsciiLetterOrDigit(name[0]); string upper = name?.ToUpperInvariant() ?? "";
        if (!plain || upper is "CON" or "PRN" or "AUX" or "NUL" || (upper.Length == 4 && (upper.StartsWith("COM", StringComparison.Ordinal) || upper.StartsWith("LPT", StringComparison.Ordinal)) && char.IsAsciiDigit(upper[3]))) throw new InvalidDataException($"View name refused: {name}. Letters without accents, digits, - and _ only");
    }

    /// <summary>A full path on this machine: no network share, no device.</summary>
    public static string LocalPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.StartsWith(@"\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal)) throw new InvalidDataException($"Not a local path: {path}");
        var full = Path.GetFullPath(path); if (full.StartsWith(@"\\", StringComparison.Ordinal)) throw new InvalidDataException($"Not a local path: {path}");
        if (OperatingSystem.IsWindows() && Path.GetPathRoot(full) is { Length: > 0 } root && new DriveInfo(root).DriveType == DriveType.Network) throw new InvalidDataException($"Not a local path: {path}"); return full;
    }

    /// <summary>A folder about to be made or written to: a local path with no link in it, looked at before anything is written.</summary>
    public static string PlainPath(string path) { var full = LocalPath(path); Pack.PlainPath(new(full)); return full; }

    /// <summary>Makes the capture folder and refuses it if a link stands there or if any picture already does.</summary>
    public static string CaptureFolder(string path, IEnumerable<string> names)
    {
        var folder = new DirectoryInfo(PlainPath(path)); folder.Create(); Pack.PlainPath(folder);
        foreach (var n in names) { CheckName(n); if (Path.Exists(Path.Combine(folder.FullName, n + ".png"))) throw new InvalidDataException($"{n}.png is already in {path}: nothing is overwritten"); } return folder.FullName;
    }

    /// <summary>Where the app starts: the plateau de Bellevue, facing the cirque. Then the place of a known photograph, lower in the valley.</summary>
    public static readonly View First = new() { Nom = "bellevue", X = -281, Y = 1824, Az = 160, El = 6, Fov = 62, Mots = true };
    public static readonly View[] Start = [First, new() { Nom = "vallee", X = 720, Y = 2060, Az = 178.7f, El = 8, Fov = 62, Mots = true }];
    /// <summary>On the ground, at the height of its eye, unless it gives a height of its own.</summary>
    public View On(Ground ground) => this with { Z = Z != 0 ? MathF.Max(Z, ground.Height(X, Y) + 0.3f) : ground.Height(X, Y) + Oeil };
    /// <summary>What turns sideways and upward over forward into half pictures. Fov is the whole width.</summary>
    public (float X, float Y) Focal(int width, int height) { float x = MathF.Max(Lunette, 1) / MathF.Tan(Fov * MathF.PI / 360f); return (x, x * width / height); }
    public Vector3 Eye => new(X, Y, Z);
    public (Vector3 Right, Vector3 Up, Vector3 Ahead) Axes()
    {
        const float r = MathF.PI / 180; float a = Az * r, e = El * r, t = Roulis * r;
        var ahead = new Vector3(MathF.Cos(e) * MathF.Sin(a), MathF.Cos(e) * MathF.Cos(a), MathF.Sin(e)); var right = new Vector3(MathF.Cos(a), -MathF.Sin(a), 0); var up = Vector3.Cross(right, ahead);
        return (right * MathF.Cos(t) + up * MathF.Sin(t), up * MathF.Cos(t) - right * MathF.Sin(t), ahead);
    }
}
