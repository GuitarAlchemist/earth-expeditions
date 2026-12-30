namespace EarthExpeditions;

/// <summary>--check: everything in Checks, and what only the app itself can play, with the BRUTAL packages and the official logo beside it.</summary>
internal static class EngineChecks
{
    public static int Run(bool asSlang)
    {
        var r = new Report(); Checks.Run(r); r.Part(3, "shaders", () => { foreach (var name in Shaders.All) try { r.Say(Shaders.Compile(name).Length > 0, $"shader {name}"); } catch (InvalidDataException e) { r.Say(false, $"shader {name}", e.Message); } }); r.Part(3, "Slang", () => Slang(r,asSlang));
        var room = Directory.CreateTempSubdirectory("earth-check-"); try { r.Part(5, "logo", () => Logo(r, room)); } finally { room.Delete(true); }
        foreach (var c in r.All) Console.WriteLine(Report.Line(c)); Console.WriteLine($"{r.Counts()}. No graphics card was tested."); return r.Count(Outcome.RED) == 0 ? 0 : 1;
    }

    /// <summary>The same shaders in Slang, when they are built: each must fit where the GLSL one stands. The comparison is first tried on faults made on purpose.</summary>
    private static void Slang(Report r,bool required)
    {
        var glsl = Shaders.All.ToDictionary(n => n, n => new SpirvShape(Shaders.Glsl(n))); foreach (var (n, at, to, what) in new[] { ("relief.frag", (71u, 33u), 60u, "a map read at another place"), ("relief.vert", (72u, 35u), 8u, "a number moved in the push constants"), ("tache.frag", (71u, 30u), 5u, "a value passed at another place") })
        {
            var words = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(Shaders.Glsl(n)).ToArray(); for (int i = 5; i < words.Length; i += (int)(words[i] >> 16)) if ((words[i] & 0xffff) == at.Item1 && words[i + (at.Item1 == 71 ? 2 : 3)] == at.Item2 && words[i + (int)(words[i] >> 16) - 1] != 0) { words[i + (int)(words[i] >> 16) - 1] += to; break; }
            r.Say(SpirvShape.Gaps(glsl[n], new(System.Runtime.InteropServices.MemoryMarshal.AsBytes(words.AsSpan()).ToArray())).Any(), $"seen: {what}");
        }
        r.Say(SpirvShape.Gaps(glsl["relief.vert"], glsl["panneau.vert"]).Any() && SpirvShape.Gaps(glsl["relief.vert"], glsl["relief.frag"]).Any(), "seen: one shader in place of another");
        if (!File.Exists(Path.Combine(Shaders.SlangFolder, SlangSet.Output, SlangSet.Receipt))) { if(required)r.Say(false,"required Slang set is missing");else r.NotRun("each Slang shader fits where the GLSL one stands", "explicit oracle without built Slang"); return; }
        var built = SlangSet.Check(Shaders.SlangFolder, Shaders.All); r.Say(true, "the Slang shaders come from these very sources", $"slangc {built.Compiler}");
        foreach (var n in Shaders.All)
        {
            var shape=new SpirvShape(SlangSet.Read(Shaders.SlangFolder,built,n));
            var gaps=SpirvShape.Gaps(glsl[n],shape).Concat(ShaderHostContract.Gaps(n,shape)).ToArray();
            r.Say(gaps.Length==0,$"{n} fits GLSL and Vulkan host ABI",gaps.Length==0?null:string.Join("; ",gaps));
        }
        uint[] minimal=[0x07230203,0x00010500,0,4,0,(2u<<16)|17,1,(5u<<16)|15,0,1,0x6e69616d,0];
        var empty=new SpirvShape(System.Runtime.InteropServices.MemoryMarshal.AsBytes(minimal.AsSpan()).ToArray());
        r.Say(ShaderHostContract.Gaps("relief.vert",empty).Count()>=3,"same-stage SPIR-V with a self-consistent hash but missing required interfaces/resources refused");
        Rotation(r);

    }

    public static int RuntimeShaders()
    {
        var r=new Report();r.Part(3,"runtime modules",()=>{
            foreach(var n in Shaders.All)
            {
                byte[] code=Shaders.Compile(n);var shape=new SpirvShape(code);
                var gaps=ShaderHostContract.Gaps(n,shape).ToArray();
                r.Say(shape.Stage==SlangSet.Where(n).Stage&&gaps.Length==0,$"{n}: {Shaders.Told}",
                    $"SHA-256 {Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(code))}"+(gaps.Length==0?"":"; "+string.Join("; ",gaps)));
            }
        });
        foreach(var c in r.All)Console.WriteLine(Report.Line(c));Console.WriteLine($"{r.Counts()}. No Vulkan window or GPU was tested.");
        return r.Count(Outcome.RED)==0&&r.Count(Outcome.PASS)==SlangSet.Stages.Count?0:1;
    }
    public static int ShaderChecks(bool asSlang)
    {
        var r=new Report();r.Part(3,"shader ABI",()=>Slang(r,true));foreach(var c in r.All)Console.WriteLine(Report.Line(c));
        Console.WriteLine($"{r.Counts()}. No image or GPU was tested.");
        return r.Count(Outcome.RED)==0&&r.Count(Outcome.NOT_RUN)==0?0:1;
    }
    // These shaders have NO matrix in the host ABI. Two local GLSL mat2 rotations are
    // translated to explicit scalar algebra. The asymmetric vectors reject a transpose.
    // This independently checks the translation convention, NOT actual GPU arithmetic.
    private static void Rotation(Report r)
    {
        var helper=File.ReadAllText(Path.Combine(Shaders.SlangFolder,"bruit.slang"));
        var rock=File.ReadAllText(Path.Combine(Shaders.SlangFolder,"pierre.slang"));
        var spots=File.ReadAllText(Path.Combine(Shaders.SlangFolder,"tache.slang"));
        r.Say(helper.Contains("float2 tourne(float2 t, float2 v) { return float2(t.x * v.x - t.y * v.y, t.y * v.x + t.x * v.y); }",StringComparison.Ordinal)
            &&rock.Contains("tourne(",StringComparison.Ordinal)&&spots.Split("tourne(",StringSplitOptions.None).Length==3,"the two local matrix uses are explicit rotation algebra in Slang");
        foreach(var (c,s,x,y) in new[]{(0.6f,0.8f,2f,-3f),(0.8f,-0.6f,-5f,2f)})
        {
            var glsl=new System.Numerics.Vector2(c,s)*x+new System.Numerics.Vector2(-s,c)*y;
            var slang=new System.Numerics.Vector2(c*x-s*y,s*x+c*y);
            var transposed=new System.Numerics.Vector2(c*x+s*y,-s*x+c*y);
            r.Say(System.Numerics.Vector2.Distance(glsl,slang)<1e-6f&&System.Numerics.Vector2.Distance(glsl,transposed)>1f,$"asymmetric rotation {x},{y}: GLSL column constructor vs Slang scalar algebra");
        }
    }

    private static void Logo(Report r, DirectoryInfo room)
    {
        r.Say(Splash.CheckedLogo().Length > 0, "the official BRUTAL logo is the expected file"); var other = room.CreateSubdirectory("logo").FullName; r.Refused(() => Splash.CheckedLogo(other), "no logo"); var bytes = Splash.CheckedLogo(); bytes[^20] ^= 1; File.WriteAllBytes(Path.Combine(other, Splash.LogoFile), bytes); r.Refused(() => Splash.CheckedLogo(other), "a logo changed by one bit");
    }
}
