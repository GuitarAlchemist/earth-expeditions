using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace EarthExpeditions;

/// <summary>The shaders written in Slang, compiled beforehand by tools/slang. The app reads SPIR-V and loads no Slang library.
/// built.json says which sources and which compiler gave each file: SPIR-V left over from other sources is refused, never replaced by GLSL without a word.</summary>
internal static class SlangSet
{
    /// <param name="Compiler">what slangc says of itself</param>
    /// <param name="Sources">SHA-256 of each .slang file, line ends set aside</param>
    /// <param name="Stages">SHA-256 of each SPIR-V file</param>
    public sealed record Built(int Format, string Compiler, string[] Options, SortedDictionary<string, string> Sources, SortedDictionary<string, string> Stages);
    public const string Receipt = "built.json"; public const string Output = "spv"; private const int Limit = 4 << 20;
    public static readonly string[] Options = ["-target", "spirv", "-profile", "spirv_1_5", "-matrix-layout-column-major", "-O2"];
    public static readonly JsonSerializerOptions Json = new() { AllowDuplicateProperties = false, MaxDepth = 4, UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow, RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true, WriteIndented = true };

    /// <summary>Which file and which entry point stand for a GLSL stage. The full-screen triangle lives with the last pass.</summary>
    public static (string File, string Entry, string Stage) Where(string glsl)
    {
        bool vertex = Path.GetExtension(glsl) switch { ".vert" => true, ".frag" => false, _ => throw new InvalidDataException(glsl) }; string name = Path.GetFileNameWithoutExtension(glsl); if (name == "ecran") name = "developper";
        return (name + ".slang", vertex ? "montre" : "peint", vertex ? "vertex" : "fragment");
    }

    public static SortedDictionary<string, string> Sources(string folder)
    {
        var all = new SortedDictionary<string, string>(StringComparer.Ordinal); foreach (var f in Directory.EnumerateFiles(folder, "*.slang")) all.Add(Path.GetFileName(f), Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(File.ReadAllText(f).ReplaceLineEndings("\n"))))); return all;
    }

    /// <summary>Everything is checked before one byte is used: same sources, same stages as the GLSL set, same SPIR-V as when it was built.</summary>
    public static Built Check(string folder, IEnumerable<string> stages)
    {
        string output = Path.Combine(folder, Output), receipt = Path.Combine(output, Receipt); if (!File.Exists(receipt)) throw new InvalidDataException($"The Slang shaders are not built: {receipt} is missing. Run tools/slang, or start with --shaders glsl");
        Built b; try { b = JsonSerializer.Deserialize<Built>(File.ReadAllText(receipt), Json) ?? throw new InvalidDataException($"{Receipt} is empty"); } catch (JsonException e) { throw new InvalidDataException($"{Receipt}: {e.Message}", e); }
        if (b.Format != 1) throw new InvalidDataException($"{Receipt}: format {b.Format} is not known"); if (!b.Options.SequenceEqual(Options)) throw new InvalidDataException($"{Receipt}: other compiler options");
        var now = Sources(folder); if (now.Keys.Union(b.Sources.Keys).FirstOrDefault(k => now.GetValueOrDefault(k) != b.Sources.GetValueOrDefault(k)) is { } other) throw new InvalidDataException($"{other} has changed since the Slang shaders were built: run tools/slang again");
        var asked = stages.ToHashSet(); if (!asked.SetEquals(b.Stages.Keys)) throw new InvalidDataException($"{Receipt}: not the same stages as the GLSL set"); foreach (var s in asked) Read(folder, b, s); return b;
    }

    public static byte[] Read(string folder, Built b, string stage)
    {
        var file = new FileInfo(Path.Combine(folder, Output, stage + ".spv")); if (!file.Exists || file.Length > Limit) throw new InvalidDataException($"{file.Name} is missing or too large"); var bytes = File.ReadAllBytes(file.FullName);
        if (!b.Stages.TryGetValue(stage, out var sha) || Convert.ToHexStringLower(SHA256.HashData(bytes)) != sha) throw new InvalidDataException($"{file.Name} is not the file that was built"); return bytes;
    }
}
