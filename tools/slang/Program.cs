using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using EarthExpeditions;

// slang-build --slangc PROGRAM --shaders src/EarthExpeditions/shaders
string? slangc = null, shaders = null;
for (int i = 0; i < args.Length; i++) switch (args[i]) { case "--slangc" when i + 1 < args.Length: slangc = args[++i]; break; case "--shaders" when i + 1 < args.Length: shaders = args[++i]; break; default: return Refuse($"Unknown argument {args[i]}"); }
if (slangc is null || shaders is null) return Refuse("slang-build --slangc PROGRAM --shaders src/EarthExpeditions/shaders"); string folder = Path.Combine(Path.GetFullPath(shaders), "slang"), last = Path.Combine(folder, SlangSet.Output), work = last + ".part-" + Guid.NewGuid().ToString("N");
try
{
    var (code, said) = Run(["-v"]); if (code != 0 || said.Trim().Length == 0) return Refuse($"slangc -v answered {code}: {said}"); var before = SlangSet.Sources(folder); var stages = new SortedDictionary<string, string>(StringComparer.Ordinal); int faults = 0;
    if (Path.Exists(work)) return Refuse("Unexpected staging output already exists"); Directory.CreateDirectory(work);
    foreach (var glsl in SlangSet.Stages)
    {
        var (file, entry, stage) = SlangSet.Where(glsl); string to = Path.Combine(work, glsl + ".spv"); (code, said) = Run([Path.Combine(folder, file), "-I", folder, .. SlangSet.Options, "-entry", entry, "-stage", stage, "-o", to]);
        if (code != 0 || !File.Exists(to)) { Console.Error.WriteLine($"RED  {glsl}\n{said}"); faults++; continue; } if (said.Trim().Length > 0) Console.WriteLine($"{glsl}\n{said}"); var bytes = File.ReadAllBytes(to);
        var shape=new SpirvShape(bytes);var abi=ShaderHostContract.Gaps(glsl,shape).ToArray();
        if (shape.Stage != stage || abi.Length != 0) { Console.Error.WriteLine($"RED  {glsl}: stage/host ABI mismatch {string.Join("; ",abi)}"); faults++; continue; } stages.Add(glsl, Convert.ToHexStringLower(SHA256.HashData(bytes))); Console.WriteLine($"OK   {glsl}, {bytes.Length} bytes");
    }
    if (faults > 0) { return Refuse($"{faults} shaders did not compile; the staging evidence is retained and prior set is untouched"); }
    if (!before.SequenceEqual(SlangSet.Sources(folder))) return Refuse("A source changed while it was compiled: run again");
    var version=Run(["-v"]); if(version.Code!=0||string.IsNullOrWhiteSpace(version.Said))return Refuse("Could not attest compiler version");
    File.WriteAllText(Path.Combine(work, SlangSet.Receipt), JsonSerializer.Serialize(new SlangSet.Built(1,version.Said.Trim(),SlangSet.Options,before,stages),SlangSet.Json));
    // Do not destroy the previous working set before new publication succeeds.
    var backup=last+".old-"+Guid.NewGuid().ToString("N");var rejected=last+".rejected-"+Guid.NewGuid().ToString("N");
    bool kept=false,moved=false;
    try
    {
        if(Directory.Exists(last)){if(new DirectoryInfo(last).Attributes.HasFlag(FileAttributes.ReparsePoint))throw new InvalidDataException("Prior output is a link");Directory.Move(last,backup);kept=true;}
        Directory.Move(work,last);moved=true;SlangSet.Check(folder,SlangSet.Stages);
    }
    catch
    {
        if(moved)Directory.Move(last,rejected);
        if(kept)Directory.Move(backup,last);
        throw;
    }
    // Backup is deliberately retained for one-command manual rollback; it is outside the published spv directory.
    Console.WriteLine($"{stages.Count} shaders in {last}"+(kept?$"; previous set kept at {backup}":"")); return 0;
}
catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { return Refuse(e.Message); }

(int Code, string Said) Run(string[] with)
{
    var start = new ProcessStartInfo(slangc!) { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false }; foreach (var a in with) start.ArgumentList.Add(a); using var p = Process.Start(start)!; var err = p.StandardError.ReadToEndAsync(); string said = p.StandardOutput.ReadToEnd(); p.WaitForExit(); return (p.ExitCode, said + err.Result);
}
static int Refuse(string why) { Console.Error.WriteLine(why); return 1; }
