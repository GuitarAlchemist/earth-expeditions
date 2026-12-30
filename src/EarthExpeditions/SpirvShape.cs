using System.Runtime.InteropServices;

namespace EarthExpeditions;

/// <summary>What a SPIR-V file asks of the app that draws with it: stage, resources and the place of every byte in them, what passes between stages.
/// Two shaders with the same shape can be swapped in one pipeline. It says nothing of the picture.</summary>
internal sealed class SpirvShape
{
    private const uint Magic = 0x07230203; private enum Op { EntryPoint = 15, ExecutionMode = 16, Capability = 17, TypeVoid = 19, TypeInt = 21, TypeFloat = 22, TypeVector = 23, TypeMatrix = 24, TypeImage = 25, TypeSampler = 26, TypeSampledImage = 27, TypeArray = 28, TypeRuntimeArray = 29, TypeStruct = 30, TypePointer = 32, Constant = 43, Variable = 59, Decorate = 71, MemberDecorate = 72 }
    private enum Mark { BufferBlock = 3, ArrayStride = 6, MatrixStride = 7, BuiltIn = 11, Flat = 14, Location = 30, Binding = 33, DescriptorSet = 34, Offset = 35 }
    private static readonly Dictionary<uint, string> Used = new() { [0] = "position", [42] = "vertex number", [43] = "copy number", [15] = "place on screen", [20] = "samples covered" };
    public string Stage { get; } public SortedDictionary<string, string> Resources { get; } = new(StringComparer.Ordinal); public SortedDictionary<string, string> Passed { get; } = new(StringComparer.Ordinal); public SortedSet<string> BuiltIns { get; } = new(StringComparer.Ordinal); public SortedSet<uint> Needs { get; } = [];

    private readonly Dictionary<uint, (Op Op, uint[] Of)> types = []; private readonly Dictionary<uint, uint> constants = []; private readonly Dictionary<(uint Id, int Member, Mark Mark), uint> marks = [];

    public SpirvShape(byte[] code)
    {
        if (code.Length < 20 || code.Length % 4 != 0) throw new InvalidDataException("not SPIR-V"); var w = MemoryMarshal.Cast<byte, uint>(code); if (w[0] != Magic) throw new InvalidDataException("not SPIR-V");
        var variables = new List<(uint Id, uint Type, uint Storage)>(); string? stage = null;
        for (int i = 5; i < w.Length;)
        {
            int n = (int)(w[i] >> 16); if (n == 0 || i + n > w.Length) throw new InvalidDataException("SPIR-V is cut short"); var op = (Op)(w[i] & 0xffff); var a = w.Slice(i + 1, n - 1).ToArray(); i += n;
            switch (op)
            {
                case Op.EntryPoint: if (a.Length < 4) throw new InvalidDataException("truncated entry point"); if (stage is not null) throw new InvalidDataException("two entry points"); stage = a[0] switch { 0 => "vertex", 4 => "fragment", _ => $"stage {a[0]}" }; if (a[2] != 0x6e69616d || a[3] != 0) throw new InvalidDataException("the entry point is not called main"); break;
                case Op.Capability: Needs.Add(a[0]); break;
                case Op.TypeInt or Op.TypeFloat or Op.TypeVector or Op.TypeMatrix or Op.TypeImage or Op.TypeSampler or Op.TypeSampledImage or Op.TypeArray or Op.TypeRuntimeArray or Op.TypeStruct or Op.TypePointer: types[a[0]] = (op, a[1..]); break;
                case Op.Constant: constants[a[1]] = a[2]; break;
                case Op.Variable: variables.Add((a[1], a[0], a[2])); break;
                case Op.Decorate: marks[(a[0], -1, (Mark)a[1])] = a.Length > 2 ? a[2] : 1; break;
                case Op.MemberDecorate: marks[(a[0], (int)a[1], (Mark)a[2])] = a.Length > 3 ? a[3] : 1; break;
            }
        }
        Stage = stage ?? throw new InvalidDataException("no entry point");
        foreach (var (id, pointer, storage) in variables)
        {
            uint type = types[pointer].Of[1]; uint? M(Mark m) => marks.TryGetValue((id, -1, m), out uint v) ? v : null;
            if (storage is 0 or 2 or 12) Resources.Add($"set {M(Mark.DescriptorSet)}, binding {M(Mark.Binding)}", (storage == 12 || marks.ContainsKey((type, -1, Mark.BufferBlock)) ? "storage: " : storage == 2 ? "uniform: " : "") + Laid(type, 0)); else if (storage == 9) Resources.Add("push constants", Laid(type, 0));
            else if (storage is 1 or 3)
            {
                if (M(Mark.BuiltIn) is { } b) { if (Used.TryGetValue(b, out var known)) BuiltIns.Add(known); } else if (M(Mark.Location) is { } place) Passed.Add($"{(storage == 1 ? "in" : "out")} {place}", Laid(type, 0) + (Stage == "fragment" && storage == 1 && M(Mark.Flat) is not null ? ", flat" : ""));
                else for (int k = 0; k < types[type].Of.Length; k++) if (marks.TryGetValue((type, k, Mark.BuiltIn), out uint inner) && inner == 0) BuiltIns.Add(Used[0]);
            }
        }
    }

    /// <summary>A type as bytes: each number with its place. Names, and how a structure is cut up, do not count.</summary>
    private string Laid(uint id, uint at)
    {
        var (op, of) = types[id]; uint Stride(Mark m) => marks.TryGetValue((id, -1, m), out uint v) ? v : 0;
        return op switch
        {
            Op.TypeFloat => of[0] == 32 ? $"float@{at}" : $"float{of[0]}@{at}", Op.TypeInt => $"{(of[1] == 1 ? "int" : "uint")}{(of[0] == 32 ? "" : of[0].ToString())}@{at}", Op.TypeVector => string.Join(' ', Enumerable.Range(0, (int)of[1]).Select(k => Laid(of[0], at + (uint)k * (types[of[0]].Of[0] / 8)))),
            Op.TypeMatrix => $"matrix columns {of[1]} of {Laid(of[0], at)}", Op.TypeArray => string.Join(' ', Enumerable.Range(0, (int)constants[of[1]]).Select(k => Laid(of[0], at + (uint)k * Stride(Mark.ArrayStride)))), Op.TypeRuntimeArray => $"every {Stride(Mark.ArrayStride)}: [{Laid(of[0], at)}]",
            Op.TypeStruct => string.Join(' ', of.Select((t, k) => Laid(t, at + marks.GetValueOrDefault((id, k, Mark.Offset))))), Op.TypeSampledImage => Image(types[of[0]].Of), _ => $"{op}"
        };
    }

    // "depth unknown" (2) and "not a depth image" (0) are one and the same for a map that is only read
    private string Image(uint[] of) => $"image and sampler (dimension {of[1]}{(of[2] == 1 ? ", depth" : "")}{(of[3] == 1 ? ", layers" : "")}{(of[4] == 1 ? ", samples" : "")}, use {of[5]}, {Laid(of[0],0)})";

    /// <summary>What would break if the second took the first one's place. A resource it does not read may be left out; nothing may be added or laid out another way.</summary>
    public static IEnumerable<string> Gaps(SpirvShape first, SpirvShape second)
    {
        if (first.Stage != second.Stage) yield return $"{second.Stage} in place of {first.Stage}";
        foreach (var (k, v) in second.Resources) if (!first.Resources.TryGetValue(k, out var then)) yield return $"{k} is new"; else if (then != v) yield return $"{k} is laid out another way";
        foreach (var k in first.Passed.Keys.Union(second.Passed.Keys)) if (first.Passed.GetValueOrDefault(k) != second.Passed.GetValueOrDefault(k)) yield return $"{k}: {second.Passed.GetValueOrDefault(k) ?? "nothing"} in place of {first.Passed.GetValueOrDefault(k) ?? "nothing"}";
        foreach (var b in second.BuiltIns.Except(first.BuiltIns)) yield return $"{b} is new"; if (first.Stage == "vertex" && !second.BuiltIns.Contains(Used[0])) yield return "no position is given"; if (first.BuiltIns.Contains(Used[20]) != second.BuiltIns.Contains(Used[20])) yield return "samples covered: not the same";
        foreach (var n in second.Needs.Except(first.Needs)) yield return $"capability {n} is new";
    }
}
