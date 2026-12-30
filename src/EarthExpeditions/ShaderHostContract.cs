namespace EarthExpeditions;

// Vulkan host layout independent of GLSL and Slang. Scene.cs: 76 floats, 32-byte push,
// samplers 1..12, storage 13..15; Overlay.cs: 64-byte instance, 16-byte push.
// The renderer can omit unused descriptors in an optimized stage, but no unknown binding,
// descriptor type, scalar width, element stride or offset is compatible.
internal static class ShaderHostContract
{
    public const int UniformFloats=76, ScenePushBytes=32, OverlayPushBytes=16, OverlayStride=64;
    private static string Floats(int count,int offset=0)=>string.Join(' ',Enumerable.Range(0,count).Select(n=>$"float@{offset+n*4}"));
    private static string Ints(int count)=>string.Join(' ',Enumerable.Range(0,count).Select(n=>$"int@{n*4}"));
    private const string Sampler="image and sampler (dimension 1, use 1, float@0)";
    private static string Storage(int stride,string contents)=>$"storage: every {stride}: [{contents}]";
    // Reviewed stage interface from the current renderer's GLSL declarations; no file
    // discovery at runtime. Flat fragment inputs and actual Vulkan built-ins are part of ABI.
    private static readonly Dictionary<string,KeyValuePair<string,string>[]> Interfaces=new(StringComparer.Ordinal){
        ["arbre.frag"]=[new("in 0","float@0 float@4 float@8"),new("in 1","float@0 float@4 float@8"),new("in 2","float@0"),new("out 0","float@0 float@4 float@8 float@12")],
        ["arbre.vert"]=[new("out 0","float@0 float@4 float@8"),new("out 1","float@0 float@4 float@8"),new("out 2","float@0")],
        ["branche.vert"]=[new("out 0","float@0 float@4 float@8")],
        ["ciel.frag"]=[new("in 0","float@0 float@4 float@8"),new("out 0","float@0 float@4 float@8 float@12")],
        ["ciel.vert"]=[new("out 0","float@0 float@4 float@8")],
        ["developper.frag"]=[new("in 0","float@0 float@4"),new("out 0","float@0 float@4 float@8 float@12")],
        ["eau.frag"]=[new("in 0","float@0 float@4"),new("in 1","float@0 float@4 float@8"),new("in 2","float@0 float@4 float@8 float@12, flat"),new("out 0","float@0 float@4 float@8 float@12")],
        ["eau.vert"]=[new("out 0","float@0 float@4"),new("out 1","float@0 float@4 float@8"),new("out 2","float@0 float@4 float@8 float@12")],
        ["ecran.vert"]=[new("out 0","float@0 float@4")],
        ["feuille.frag"]=[new("in 0","float@0 float@4 float@8"),new("in 1","float@0 float@4"),new("in 2","float@0 float@4 float@8 float@12, flat"),new("out 0","float@0 float@4 float@8 float@12")],
        ["feuille.vert"]=[new("out 0","float@0 float@4 float@8"),new("out 1","float@0 float@4"),new("out 2","float@0 float@4 float@8 float@12")],
        ["herbe.frag"]=[new("in 0","float@0 float@4 float@8"),new("out 0","float@0 float@4 float@8 float@12")],
        ["herbe.vert"]=[new("out 0","float@0 float@4 float@8")],
        ["panneau.frag"]=[new("in 0","float@0 float@4"),new("in 1","float@0 float@4 float@8 float@12"),new("in 2","int@0, flat"),new("out 0","float@0 float@4 float@8 float@12")],
        ["panneau.vert"]=[new("out 0","float@0 float@4"),new("out 1","float@0 float@4 float@8 float@12"),new("out 2","int@0")],
        ["pierre.frag"]=[new("in 0","float@0 float@4 float@8"),new("in 1","float@0 float@4 float@8"),new("in 2","float@0 float@4 float@8, flat"),new("in 3","float@0 float@4 float@8 float@12"),new("in 4","float@0 float@4 float@8 float@12, flat"),new("out 0","float@0 float@4 float@8 float@12")],
        ["pierre.vert"]=[new("out 0","float@0 float@4 float@8"),new("out 1","float@0 float@4 float@8"),new("out 2","float@0 float@4 float@8"),new("out 3","float@0 float@4 float@8 float@12"),new("out 4","float@0 float@4 float@8 float@12")],
        ["relief.frag"]=[new("in 0","float@0 float@4 float@8"),new("out 0","float@0 float@4 float@8 float@12")],
        ["relief.vert"]=[new("out 0","float@0 float@4 float@8")],
        ["tache.frag"]=[new("in 0","float@0 float@4"),new("in 1","float@0 float@4 float@8"),new("in 2","float@0 float@4 float@8 float@12, flat"),new("out 0","float@0 float@4 float@8 float@12")],
        ["tache.vert"]=[new("out 0","float@0 float@4"),new("out 1","float@0 float@4 float@8"),new("out 2","float@0 float@4 float@8 float@12")],
    };
    private static readonly Dictionary<string,string[]> BuiltIns=new(StringComparer.Ordinal){
        ["arbre.frag"]=[],
        ["arbre.vert"]=["position" ,"vertex number" ,"copy number" ],
        ["branche.vert"]=["position" ,"vertex number" ,"copy number" ],
        ["ciel.frag"]=[],
        ["ciel.vert"]=["position" ,"vertex number" ],
        ["developper.frag"]=[],
        ["eau.frag"]=[],
        ["eau.vert"]=["position" ,"vertex number" ],
        ["ecran.vert"]=["position" ,"vertex number" ],
        ["feuille.frag"]=["place on screen" ,"samples covered" ],
        ["feuille.vert"]=["position" ,"vertex number" ],
        ["herbe.frag"]=[],
        ["herbe.vert"]=["position" ,"vertex number" ],
        ["panneau.frag"]=[],
        ["panneau.vert"]=["position" ,"vertex number" ,"copy number" ],
        ["pierre.frag"]=[],
        ["pierre.vert"]=["position" ,"vertex number" ],
        ["relief.frag"]=["place on screen" ],
        ["relief.vert"]=["position" ,"vertex number" ],
        ["tache.frag"]=["place on screen" ,"samples covered" ],
        ["tache.vert"]=["position" ,"vertex number" ],
    };
    // Required actual uses: compiler may remove other declared-but-unused shared resources.
    // Host rejects every added/changed resource, and the independent GLSL comparison checks the full declared ABI.
    private static readonly Dictionary<string,int[]> Required=new(StringComparer.Ordinal){
        ["arbre.frag"]=[0],["arbre.vert"]=[0,14],["branche.vert"]=[0,13,14],
        ["ciel.frag"]=[0,12],["ciel.vert"]=[0],["developper.frag"]=[0],
        ["eau.frag"]=[],["eau.vert"]=[0,15],["ecran.vert"]=[],
        ["feuille.frag"]=[],["feuille.vert"]=[0,13],["herbe.frag"]=[],["herbe.vert"]=[0,1],
        ["panneau.frag"]=[1,2],["panneau.vert"]=[0],["pierre.frag"]=[0],["pierre.vert"]=[0,1],
        ["relief.frag"]=[0,2],["relief.vert"]=[0,1,2],["tache.frag"]=[],["tache.vert"]=[0,13]
    };
    private static readonly HashSet<string> PushRequired=new(StringComparer.Ordinal){
        "arbre.vert","branche.vert","developper.frag","eau.vert","feuille.vert","herbe.vert","panneau.vert","pierre.vert","relief.frag","relief.vert","tache.vert"};
    private static readonly HashSet<uint> Capabilities=[1,35,50,51];
    public static IEnumerable<string> Gaps(string stage,SpirvShape shape)
    {
        var expected=new Dictionary<string,string>(StringComparer.Ordinal);
        void Binding(int n,string type)=>expected.Add($"set 0, binding {n}",type);
        if(stage.StartsWith("panneau.",StringComparison.Ordinal))
        { Binding(0,Storage(OverlayStride,Floats(OverlayStride/4)));Binding(1,Sampler);Binding(2,Sampler);expected.Add("push constants",Floats(OverlayPushBytes/4)); }
        else if(stage is "developper.frag" or "ecran.vert")
        { Binding(0,Sampler);expected.Add("push constants",Floats(ScenePushBytes/4)); }
        else
        { Binding(0,"uniform: "+Floats(UniformFloats));for(int n=1;n<=12;n++)Binding(n,Sampler);Binding(13,Storage(4,"uint@0"));Binding(14,Storage(16,Floats(4)));Binding(15,Storage(16,Floats(4)));expected.Add("push constants",Ints(4)+" "+Floats(4,16)); }
        if(!Interfaces.TryGetValue(stage,out var iface)||!BuiltIns.TryGetValue(stage,out var built)||!Required.TryGetValue(stage,out var required)){yield return "unknown host module "+stage;yield break;}
        if(!shape.Passed.SequenceEqual(iface.OrderBy(x=>x.Key,StringComparer.Ordinal)))yield return $"{stage}: exact stage interface mismatch";
        if(!shape.BuiltIns.SetEquals(built))yield return $"{stage}: exact built-in interface mismatch";
        if(!shape.Needs.Contains(1)||shape.Needs.Any(n=>!Capabilities.Contains(n)))yield return $"{stage}: unsupported SPIR-V capabilities";
        foreach(var slot in required)if(!shape.Resources.ContainsKey($"set 0, binding {slot}"))yield return $"{stage}: required binding {slot} absent";
        if(PushRequired.Contains(stage)&&!shape.Resources.ContainsKey("push constants"))yield return $"{stage}: required push constants absent";
        foreach(var (slot,layout) in shape.Resources)
            if(!expected.TryGetValue(slot,out var wanted)||wanted!=layout)yield return $"{stage}: host {slot}: {layout} not {wanted??"admitted"}";
    }
}
