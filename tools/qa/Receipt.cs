using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EarthExpeditions.Qa;

/// <summary>What was played, on what, and what came of it. Written once, never over another.</summary>
internal static class Receipt
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, Converters = { new JsonStringEnumConverter() } };

    /// <summary>One word for a gate: the worst of its checks. A gate that was not played to its end never reads as PASS.</summary>
    public static Outcome Word(Report r, int gate) => new[] { Outcome.RED, Outcome.NOT_RUN, Outcome.HOLD }.FirstOrDefault(o => r.Count(o, gate) > 0, r.Count(Outcome.PASS, gate) > 0 ? Outcome.PASS : Outcome.NOT_RUN);

    public static void Write(string path, Report r, string? manifest, string? commit, string renderer)
    {
        using var self = File.OpenRead(typeof(Receipt).Assembly.Location);
        var all = new
        {
            Format = 1, Harness = "earth-qa", Utc = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"), Commit = commit, HarnessSha256 = Convert.ToHexStringLower(SHA256.HashData(self)), PackManifestSha256 = manifest,
            Os = $"{RuntimeInformation.OSDescription}, {RuntimeInformation.OSArchitecture}", Dotnet = RuntimeInformation.FrameworkDescription, Renderer = renderer, GraphicsCardTested = false,
            Gates = Report.Gates.Select((name, i) => new { Gate = i + 1, Name = name, Outcome = Word(r, i + 1), Pass = r.Count(Outcome.PASS, i + 1), Red = r.Count(Outcome.RED, i + 1), Hold = r.Count(Outcome.HOLD, i + 1), NotRun = r.Count(Outcome.NOT_RUN, i + 1) }), Checks = r.All,
        };
        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None); JsonSerializer.Serialize(file, all, Json);
    }
}
