using Brutal.ShaderCApi;
using Brutal.Strings;

namespace EarthExpeditions;

/// <summary>Slang SPIR-V is the normal renderer. GLSL is an explicitly requested, temporary development oracle.</summary>
internal static unsafe class Shaders
{
    public static string Folder => Path.Combine(AppContext.BaseDirectory, "shaders");

    public static string SlangFolder => Path.Combine(Folder, "slang");
    private static SlangSet.Built? slang;
    private static bool? selected;
    private static Dictionary<string,byte[]>? modules;
    private static bool frozen;

    /// <summary>Slang is the default. Missing, stale or malformed modules stop before any window. Never silently choose GLSL.</summary>
    public static void Choose(bool asSlang)
    {
        if(frozen)throw new InvalidOperationException("Capture shader set is frozen.");
        var built=asSlang?SlangSet.Check(SlangFolder,All):null;
        var next=new Dictionary<string,byte[]>(StringComparer.Ordinal);
        foreach(var name in All)
        {
            var code=built is null?Glsl(name):SlangSet.Read(SlangFolder,built,name);
            var shape=new SpirvShape(code);var gaps=ShaderHostContract.Gaps(name,shape).ToArray();
            if(shape.Stage!=SlangSet.Where(name).Stage||gaps.Length!=0)throw new InvalidDataException($"{name}: shader host ABI refused: {string.Join("; ",gaps)}");
            next.Add(name,code);
        }
        modules=next;slang=built;selected=asSlang;
    }
    public static void Freeze(){if(modules is null)throw new InvalidOperationException("Select the shader set first.");frozen=true;}
    public static SortedDictionary<string,string> LoadedHashes()=>new(All.ToDictionary(n=>n,n=>Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Compile(n)))),StringComparer.Ordinal);
    /// <summary>After a change made while the app runs: the set is checked again before it is read.</summary>
    public static void Again() { if(!frozen)Choose(selected ?? throw new InvalidOperationException("Shader backend was not selected")); }
    public static string Told => selected switch { true => $"Slang shaders, slangc {slang!.Compiler}", false => "GLSL oracle shaders (explicit)", _ => throw new InvalidOperationException("Shader backend was not selected") };

    public static byte[] Compile(string name) => modules is not null && modules.TryGetValue(name,out var code) ? (byte[])code.Clone() : throw new InvalidOperationException("Shader stage not admitted: "+name);

    public static byte[] Glsl(string name)
    {
        _ = SlangSet.Where(name);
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

    public static IEnumerable<string> All => SlangSet.Stages;
}
