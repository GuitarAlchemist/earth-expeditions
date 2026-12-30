using System.Globalization;
using EarthExpeditions;
using EarthExpeditions.Qa;

// earth-qa [--place DIR] [--images DIR [--baseline DIR] [--renderer software|simulated]] [--commit SHA] --receipt FILE
// earth-qa --describe DIR     the "seasons" part of baseline.json, for pictures that become the new baseline
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if(args is ["--weather-pair-self-check"])return ImageChecks.WeatherSelfCheck();
if(args.Length>0&&(args[0] is "--weather-pair" or "--weather-water-crop"))return ImageChecks.WeatherCommand(args[0],args[1..]);
if(args is ["--shader-pair-self-check"])return ImageChecks.PairSelfCheck(); string? place = null, images = null, baseline = null, renderer = null, commit = null, receipt = null, describe = null;bool shaderPair=false;string? slangPins=null,glslPins=null;
for (int i = 0; i < args.Length; i++)
    switch (args[i])
    {
        case "--place" when i + 1 < args.Length: place = args[++i]; break;
        case "--images" when i + 1 < args.Length: images = args[++i]; break;
        case "--baseline" when i + 1 < args.Length: baseline = args[++i]; break;
        case "--renderer" when i + 1 < args.Length: renderer = args[++i]; break;
        case "--commit" when i + 1 < args.Length: commit = args[++i]; break;
        case "--receipt" when i + 1 < args.Length: receipt = args[++i]; break;
        case "--describe" when i + 1 < args.Length: describe = args[++i]; break;
        case "--shader-pair": shaderPair=true;break;
        case "--slang-pins" when i+1<args.Length:slangPins=args[++i];break;
        case "--glsl-pins" when i+1<args.Length:glslPins=args[++i];break;
        default: return Refuse($"Unknown argument {args[i]}");
    }
try
{
    if (describe is not null) { Console.WriteLine(ImageChecks.Describe(View.LocalPath(describe))); return 0; }
    if (receipt is null) return Refuse("--receipt FILE is needed: a run that leaves nothing behind proves nothing"); receipt = View.LocalPath(receipt); if (Path.Exists(receipt)) return Refuse("That receipt is already there: nothing is overwritten");
    if (commit is not null && (commit.Length is < 7 or > 40 || !commit.All(char.IsAsciiHexDigitLower))) return Refuse("--commit takes 7 to 40 hexadecimal digits");
    if (images is not null && baseline is not null && Path.TrimEndingDirectorySeparator(View.LocalPath(images)) == Path.TrimEndingDirectorySeparator(View.LocalPath(baseline))) return Refuse("--images and --baseline are one folder: a picture compared with itself proves nothing");
    if(shaderPair&&(images is null||baseline is null||slangPins is null||glslPins is null||place is null))return Refuse("--shader-pair requires --images SLANG --baseline GLSL --slang-pins FILE --glsl-pins FILE --place FOLDER");
    if (images is null && (baseline ?? renderer) is not null) return Refuse("--baseline and --renderer go with --images"); if (renderer is not (null or "software" or "simulated")) return Refuse("--renderer is software or simulated: this program sees no graphics card and vouches for none");
}
catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException) { return Refuse(e.Message); }

var r = new Report(); Checks.Run(r); var manifest = PlaceChecks.Run(r, place); if(shaderPair)ImageChecks.ShaderPair(r,images!,baseline!,slangPins!,glslPins!,place!);else ImageChecks.Run(r, images, baseline);
r.Part(4, "card", () => { foreach (var what in new[] { "frame times: p50, p95, p99", "peak graphics memory", "levels of detail stay steady, and a place loads without a stall", "graphics memory is given back, and a failure halfway leaves the old light", "captures of the card itself, with their provenance", "a plain message where there is no graphics card" }) r.NotRun(what, "no graphics card was tested; a software renderer does not count as one"); });
InstallChecks.Run(r);

foreach (var c in r.All.Where(c => c.Outcome is Outcome.RED or Outcome.HOLD)) Console.WriteLine(Report.Line(c));
for (int g = 1; g <= Report.Gates.Length; g++) Console.WriteLine($"Gate {g}, {Report.Gates[g - 1]}: {Receipt.Word(r, g)} ({r.Counts(g)})");
Console.WriteLine($"No graphics card was tested. {(images is null ? "No picture was compared. " : "")}{(place is null ? "No place data was read." : "")}".TrimEnd());
try { Receipt.Write(receipt, r, manifest, commit, images is null ? "none" : renderer ?? "not stated"); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return Refuse($"The receipt could not be written: {e.Message}"); }
return r.Count(Outcome.RED) == 0 ? 0 : 1;

static int Refuse(string why) { Console.Error.WriteLine(why); return 2; }
