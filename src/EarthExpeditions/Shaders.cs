using Brutal.ShaderCApi;
using Brutal.Strings;

namespace EarthExpeditions;

/// <summary>The GLSL files that ship next to the app, compiled before anything is drawn; an error names its file and line. Or, when asked by name, the same shaders written in Slang.</summary>
internal static unsafe class Shaders
{
    public static string Folder => Path.Combine(AppContext.BaseDirectory, "shaders");

    public static string SlangFolder => Path.Combine(Folder, "slang");
    private static SlangSet.Built? slang;

    /// <summary>GLSL is the reference and the default. Slang is taken whole or not at all, and only on request: a missing or older set stops the app here.</summary>
    public static void Choose(bool asSlang) => slang = asSlang ? SlangSet.Check(SlangFolder, All) : null;
    /// <summary>After a change made while the app runs: the set is checked again before it is read.</summary>
    public static void Again() => Choose(slang is not null);
    public static string Told => slang is null ? "GLSL shaders" : $"Slang shaders, slangc {slang.Compiler}";

    public static byte[] Compile(string name) => slang is null ? Glsl(name) : SlangSet.Read(SlangFolder, slang, name);

    public static byte[] Glsl(string name)
    {
        var path = Path.GetFullPath(Path.Combine(Folder, name)); byte[] source;
        try { source = File.ReadAllBytes(path); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new InvalidDataException($"{path}: {e.Message}", e); }
        var kind = Path.GetExtension(name) switch { ".vert" => ShaderKind.VertexShader, ".frag" => ShaderKind.FragmentShader, _ => throw new InvalidDataException(name) };
        var compiler = ShaderC.CreateCompiler(); var options = ShaderC.CreateCompilerOptions();
        try
        {
            options.SetDefaultIncludeCallbacks(); CompilationResult result;
            try { result = compiler.Compile(source, kind, Utf8.GetBytes(path + "\0"), Utf8.GetBytes("main\0"), options); } catch (ShaderException e) { throw new InvalidDataException(e.Message.TrimEnd(), e); }
            try { return new ReadOnlySpan<byte>((void*)result.GetBytes(), checked((int)result.GetLength())).ToArray(); } finally { result.Dispose(); }
        }
        finally { options.Dispose(); compiler.Dispose(); }
    }

    public static IEnumerable<string> All => Directory.EnumerateFiles(Folder).Select(Path.GetFileName).OfType<string>().Where(f => f.EndsWith(".vert", StringComparison.Ordinal) || f.EndsWith(".frag", StringComparison.Ordinal)).Order(StringComparer.Ordinal);
}
