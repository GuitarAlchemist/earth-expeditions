using System.Security.Cryptography;
using System.Text.Json;
namespace EarthExpeditions;

// Render evidence only. No private filesystem paths, no physical or performance certification.
internal sealed record ShaderCaptureReceipt(int Format,string Backend,string AssemblySha,string PackSha,string Renderer,string MachineSha,int Samples,bool French,
    SortedDictionary<string,string> ShaderSha,ShaderCaptureReceipt.Frame[] Frames)
{
    public const string FileName="shader-capture.json";
    public sealed record Pose(float X,float Y,float Z,float Oeil,float Az,float El,float Roulis,float Fov,float Trouble,float Exposition,float Clarte,
        float Temps,float Essai,float ErreurPixels,float Degage,float TachePixels,float[] Briques,bool Mots,bool Aide,float Lunette,DateTime Utc)
    {
        public static Pose Of(View v)=>new(v.X,v.Y,v.Z,v.Oeil,v.Az,v.El,v.Roulis,v.Fov,v.Trouble,v.Exposition,v.Clarte,v.Temps,v.Essai,v.ErreurPixels,v.Degage,v.TachePixels,v.Briques,v.Mots,v.Aide,v.Lunette,v.When.Utc);
        public string Sha()=>ShaderCaptureReceipt.Sha(JsonSerializer.SerializeToUtf8Bytes(this));
    }
    public sealed record Frame(string Name,Pose Requested,Pose Resolved,string ViewSha,int Width,int Height,string PngSha,float Exposure);
    public static readonly JsonSerializerOptions Json=new(){WriteIndented=true,AllowDuplicateProperties=false,RespectNullableAnnotations=true,RespectRequiredConstructorParameters=true,UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow};
    public static string Sha(byte[] bytes)=>Convert.ToHexStringLower(SHA256.HashData(bytes));
    public static string HashFile(string path){using var f=File.OpenRead(path);return Convert.ToHexStringLower(SHA256.HashData(f));}
    public static Frame Record(string dir,View requested,View view,int width,int height,float exposure)
    {
        var pose=Pose.Of(view);return new(view.Nom,Pose.Of(requested),pose,pose.Sha(),width,height,HashFile(Path.Combine(dir,view.Nom+".png")),exposure);
    }
    public void Write(string dir)
    {
        using var file=new FileStream(Path.Combine(dir,FileName),FileMode.CreateNew,FileAccess.Write,FileShare.None);JsonSerializer.Serialize(file,this,Json);file.Flush(true);
    }
    public static ShaderCaptureReceipt Read(string dir)
    {
        var path=Path.Combine(View.PlainPath(dir),FileName);
        var info=new FileInfo(path);if(!info.Exists||info.Length>1<<20||info.Attributes.HasFlag(FileAttributes.ReparsePoint)||info.LinkTarget is not null)throw new InvalidDataException("Missing or invalid shader capture receipt");
        var r=JsonSerializer.Deserialize<ShaderCaptureReceipt>(File.ReadAllBytes(path),Json)??throw new InvalidDataException("Empty shader capture receipt");
        if(r.Format!=2||r.Backend is not ("slang" or "glsl")||r.Frames.Length==0||r.Frames.Select(f=>f.Name).Distinct(StringComparer.Ordinal).Count()!=r.Frames.Length)
            throw new InvalidDataException("Invalid shader capture receipt");
        static bool Hash(string h)=>h is {Length:64}&&h.All(char.IsAsciiHexDigitLower);
        if(!Hash(r.AssemblySha)||!Hash(r.PackSha)||!Hash(r.MachineSha)||!r.ShaderSha.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(SlangSet.Stages)||r.ShaderSha.Values.Any(h=>!Hash(h)))throw new InvalidDataException("Invalid shader capture provenance");
        foreach(var f in r.Frames){View.CheckName(f.Name);if(!float.IsFinite(f.Exposure)||!Hash(f.PngSha)||!Hash(f.ViewSha)||f.Width<=0||f.Height<=0||f.Requested.Utc.Kind!=DateTimeKind.Utc||f.Resolved.Utc.Kind!=DateTimeKind.Utc||f.Resolved.Sha()!=f.ViewSha)throw new InvalidDataException("Invalid capture frame");}
        return r;
    }
}

// Separately emitted by the exact executable loading the backend, outside any capture.
internal sealed record ShaderModuleReceipt(int Format,string Backend,string AssemblySha,SortedDictionary<string,string> ShaderSha)
{
    public void Guard()
    {
        static bool Hash(string h)=>h is {Length:64}&&h.All(char.IsAsciiHexDigitLower);
        if(Format!=1||Backend is not ("glsl" or "slang")||!Hash(AssemblySha)||
            !ShaderSha.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(SlangSet.Stages)||ShaderSha.Values.Any(h=>!Hash(h)))
            throw new InvalidDataException("Invalid independent shader module receipt");
    }
    public void Write(string path)
    {
        Guard();path=View.LocalPath(path);Pack.PlainPath(new FileInfo(path).Directory!);
        using var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        JsonSerializer.Serialize(file,this,ShaderCaptureReceipt.Json);file.Flush(true);
    }
    public static ShaderModuleReceipt Read(string path)
    {
        path=View.LocalPath(path);var info=new FileInfo(path);Pack.PlainPath(info.Directory!);
        if(!info.Exists||info.Length>1<<20||info.Attributes.HasFlag(FileAttributes.ReparsePoint)||info.LinkTarget is not null)throw new InvalidDataException("Invalid independent module receipt file");
        var r=JsonSerializer.Deserialize<ShaderModuleReceipt>(File.ReadAllBytes(path),ShaderCaptureReceipt.Json)??throw new InvalidDataException("Empty independent shader module receipt");r.Guard();return r;
    }
}
