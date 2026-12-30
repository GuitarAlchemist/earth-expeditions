using System.Security.Cryptography;
using System.Text.Json;
namespace EarthExpeditions;

// Render evidence only. No private filesystem paths, no physical or performance certification.
internal sealed record ShaderCaptureReceipt(int Format,string Backend,string AssemblySha,string PackSha,string Renderer,string MachineSha,int Samples,bool French,
    SortedDictionary<string,string> ShaderSha,ShaderCaptureReceipt.Frame[] Frames)
{
    public const string FileName="shader-capture.json";
    public sealed record Frame(string Name,string ViewSha,int Width,int Height,string PngSha,float Exposure);
    public static readonly JsonSerializerOptions Json=new(){WriteIndented=true,AllowDuplicateProperties=false,RespectNullableAnnotations=true,RespectRequiredConstructorParameters=true,UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow};
    public static string Sha(byte[] bytes)=>Convert.ToHexStringLower(SHA256.HashData(bytes));
    public static string HashFile(string path){using var f=File.OpenRead(path);return Convert.ToHexStringLower(SHA256.HashData(f));}
    public static Frame Record(string dir,View view,int width,int height,float exposure)=>new(view.Nom,
        Sha(JsonSerializer.SerializeToUtf8Bytes(new{View=view,Utc=view.When.Utc})),width,height,HashFile(Path.Combine(dir,view.Nom+".png")),exposure);
    public void Write(string dir)
    {
        using var file=new FileStream(Path.Combine(dir,FileName),FileMode.CreateNew,FileAccess.Write,FileShare.None);JsonSerializer.Serialize(file,this,Json);file.Flush(true);
    }
    public static ShaderCaptureReceipt Read(string dir)
    {
        var path=Path.Combine(View.PlainPath(dir),FileName);
        var info=new FileInfo(path);if(!info.Exists||info.Length>1<<20||info.Attributes.HasFlag(FileAttributes.ReparsePoint)||info.LinkTarget is not null)throw new InvalidDataException("Missing or invalid shader capture receipt");
        var r=JsonSerializer.Deserialize<ShaderCaptureReceipt>(File.ReadAllBytes(path),Json)??throw new InvalidDataException("Empty shader capture receipt");
        if(r.Format!=1||r.Backend is not ("slang" or "glsl")||r.Frames.Length==0||r.Frames.Select(f=>f.Name).Distinct(StringComparer.Ordinal).Count()!=r.Frames.Length)
            throw new InvalidDataException("Invalid shader capture receipt");
        static bool Hash(string h)=>h is {Length:64}&&h.All(char.IsAsciiHexDigitLower);
        if(!Hash(r.AssemblySha)||!Hash(r.PackSha)||!Hash(r.MachineSha)||!r.ShaderSha.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(SlangSet.Stages)||r.ShaderSha.Values.Any(h=>!Hash(h)))throw new InvalidDataException("Invalid shader capture provenance");
        foreach(var f in r.Frames){View.CheckName(f.Name);if(!float.IsFinite(f.Exposure)||!Hash(f.PngSha)||!Hash(f.ViewSha)||f.Width<=0||f.Height<=0)throw new InvalidDataException("Invalid capture frame");}
        return r;
    }
}
