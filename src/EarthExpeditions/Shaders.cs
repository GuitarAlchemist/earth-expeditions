using Brutal.ShaderCApi;
using Brutal.Strings;

namespace EarthExpeditions;

/// <summary>Compiles the GLSL files that ship next to the app, before anything is drawn. An error names its file and line.</summary>
internal static unsafe class Shaders
{
    public static string Folder => Path.Combine(AppContext.BaseDirectory, "shaders");

    public static byte[] Compile(string name)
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
