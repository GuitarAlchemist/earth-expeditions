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
        foreach(var (slot,layout) in shape.Resources)
            if(!expected.TryGetValue(slot,out var wanted)||wanted!=layout)yield return $"{stage}: host {slot}: {layout} not {wanted??"admitted"}";
    }
}
