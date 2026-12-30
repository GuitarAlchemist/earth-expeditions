using System.Text.Json;
using EarthExpeditions;
namespace EarthExpeditions.Qa;

// Deliberately distinct from GLSL/Slang migration parity. These are checks of
// independent native CAPTURE files, not a graphics card execution or depth readback.
internal static partial class ImageChecks
{
    private const int WeatherWidth=3840, WeatherHeight=2160, WeatherSamples=4;
    private static readonly float[] WeatherTimes=[0,1,4,12,30,0];
    private sealed record WeatherDiff(double Mean255,int Peak255,long Changed,long Pixels)
    {
        public string Text=>$"RGB mean {Mean255:0.000000}/255; peak {Peak255}/255; {Changed}/{Pixels} pixels changed";
    }
    private static void WeatherNeed(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
    private static float[] WeatherFlags(ShaderCaptureReceipt.Pose p) =>
        [.. Enumerable.Range(0,13).Select(i=>i<p.Briques.Length?p.Briques[i]:i==12?0f:1f)];
    private static bool SameWeatherPose(ShaderCaptureReceipt.Pose actual,ShaderCaptureReceipt.Pose expected) =>
        actual.Briques.Length<=13 && actual.Briques.All(x=>float.IsFinite(x)&&x>=0&&x<=1) &&
        WeatherFlags(actual).SequenceEqual(WeatherFlags(expected)) &&
        (actual with{Briques=[]}).Sha()==(expected with{Briques=[]}).Sha();
    private static bool ExactAdapter(string value)
    {
        var adapter=value.Split(':');
        return adapter.Length==5&&adapter.Take(4).All(x=>x.Length==8&&x.All(char.IsAsciiHexDigitLower))&&
            adapter[4].Length==32&&adapter[4].All(char.IsAsciiHexDigitLower)&&adapter[4].Any(c=>c!='0');
    }
    private static View[] WeatherPlan(View[] views)
    {
        WeatherNeed(views.Length==WeatherTimes.Length&&views.Select(v=>v.Temps).SequenceEqual(WeatherTimes),
            "weather plan needs clock 0,1,4,12,30,0, in that order");
        var first=ShaderCaptureReceipt.Pose.Of(views[0]);
        WeatherNeed(views.All(v=>v.Briques.Length<=12&&!v.Mots&&!v.Aide&&
            SameWeatherPose(ShaderCaptureReceipt.Pose.Of(v with{Temps=0}),first)),
            "one fixed camera/light/brick profile, weather OFF and no HUD");
        return views;
    }
    private static View WeatherView(View v,bool on,bool water)
    {
        if(!on)return v;
        var result=v.WithWeather();
        if(!water)
        {
            var flags=result.Briques.ToArray();flags[8]=0;result=result with{Briques=flags};
        }
        return result;
    }
    private static void WeatherCapture(ShaderCaptureReceipt receipt,ShaderModuleReceipt pins,ShaderCaptureReceipt common,
        string packSha,View[] planned,float[] z,bool french,bool weather,bool water)
    {
        pins.Guard();
        WeatherNeed(pins.Backend=="slang"&&receipt.Backend=="slang"&&receipt.AssemblySha==pins.AssemblySha&&
            receipt.ShaderSha.SequenceEqual(pins.ShaderSha),"Slang capture must match independently pinned executable and actual modules");
        WeatherNeed(receipt.PackSha==packSha&&receipt.PackSha==common.PackSha&&receipt.Renderer==common.Renderer&&ExactAdapter(receipt.Renderer)&&
            receipt.MachineSha==common.MachineSha&&receipt.Samples==WeatherSamples&&receipt.French==french&&receipt.French==common.French,
            "pack, renderer/driver, machine, 4x MSAA or language differs");
        WeatherNeed(receipt.Frames.Select(f=>f.Name).SequenceEqual(planned.Select(v=>v.Nom))&&
            receipt.Frames.Length==z.Length,"capture order and exact weather view names required");
        for(int i=0;i<planned.Length;i++)
        {
            var f=receipt.Frames[i];var v=WeatherView(planned[i],weather,water);
            var requested=ShaderCaptureReceipt.Pose.Of(v);
            var resolved=requested with{Z=z[i]};
            WeatherNeed(float.IsFinite(z[i])&&SameWeatherPose(f.Requested,requested)&&SameWeatherPose(f.Resolved,resolved)&&
                f.ViewSha==f.Resolved.Sha()&&f.Width==WeatherWidth&&f.Height==WeatherHeight&&
                float.IsFinite(f.Exposure)&&f.Exposure>0&&f.Exposure==common.Frames[i].Exposure,
                "wrong camera, resolved terrain height, UTC/clock/flags, 4K or exposure: "+f.Name);
        }
    }
    private static void WeatherPins(ShaderModuleReceipt old,ShaderModuleReceipt next)
    {
        old.Guard();next.Guard();
        WeatherNeed(old.Backend=="slang"&&next.Backend=="slang"&&old.AssemblySha!=next.AssemblySha&&
            !old.ShaderSha.SequenceEqual(next.ShaderSha),"old/candidate Slang assemblies and module sets must be distinct");
    }
    private static Picture ReadWeatherPicture(string folder,ShaderCaptureReceipt.Frame frame)
    {
        var path=View.PlainPath(Path.Combine(folder,frame.Name+".png"));var info=new FileInfo(path);
        WeatherNeed(info.Exists&&info.Length<=64L*1024*1024&&!info.Attributes.HasFlag(FileAttributes.ReparsePoint)&&info.LinkTarget is null,
            "non-plain or oversized capture: "+frame.Name);
        var p=Load(path);
        WeatherNeed(p.Sha256==frame.PngSha&&p.Width==frame.Width&&p.Height==frame.Height,"capture bytes/extent differ: "+frame.Name);
        return p;
    }
    private static WeatherDiff WeatherDifference(Picture a,Picture b,int[] box)
    {
        long sum=0,changed=0,pixels=0;int peak=0;
        for(int y=box[1];y<box[3];y++)for(int x=box[0];x<box[2];x++)
        {
            int off=(y*a.Width+x)*4,max=0;
            for(int c=0;c<3;c++){int d=Math.Abs(a.Rgba[off+c]-b.Rgba[off+c]);sum+=d;max=Math.Max(max,d);}
            peak=Math.Max(peak,max);if(max>0)changed++;pixels++;
        }
        return new((double)sum/(3*pixels),peak,changed,pixels);
    }
    private static Dictionary<string,int[]> WeatherRegions(string path)
    {
        path=View.PlainPath(path);var f=new FileInfo(path);
        WeatherNeed(f.Exists&&f.Length is >0 and <=65536&&!f.Attributes.HasFlag(FileAttributes.ReparsePoint)&&f.LinkTarget is null,"invalid region manifest");
        var regions=JsonSerializer.Deserialize<Dictionary<string,int[]>>(File.ReadAllBytes(path),ShaderCaptureReceipt.Json)
            ??throw new InvalidDataException("empty regions");
        WeatherNeed(regions.Count is >=2 and <=32,"2 to 32 independent region boxes required");
        foreach(var (name,b) in regions)
        {
            View.CheckName(name);
            WeatherNeed(b is {Length:4}&&b[0]>=0&&b[1]>=0&&b[2]<=WeatherWidth&&b[3]<=WeatherHeight&&
                b[2]-b[0]>=32&&b[3]-b[1]>=32,"invalid 4K box: "+name);
        }
        return regions;
    }
    // Hash the signed RGB effect of the weather ON versus OFF at a matched tick,
    // not just motion already present in the old water/leaf animation.
    private static string WeatherDeltaSignature(Picture a,Picture b)
    {
        using var hash=System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        byte[] row=new byte[a.Width*6];
        for(int y=0;y<a.Height;y++)
        {
            for(int x=0;x<a.Width;x++)for(int c=0;c<3;c++)
            {
                int i=(y*a.Width+x)*4+c,j=x*6+c*2;
                short difference=(short)(b.Rgba[i]-a.Rgba[i]);
                System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(row.AsSpan(j,2),difference);
            }
            hash.AppendData(row);
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
    private static void WeatherOffline(Report r,string[] dirs,ShaderCaptureReceipt[] receipts,Dictionary<string,int[]> regions)
    {
        int[] all=[0,0,WeatherWidth,WeatherHeight];var limits=Baseline.Read().Chosen;bool dynamic=false, temporal=false;string? effectAtZero=null;
        for(int i=0;i<receipts[0].Frames.Length;i++)
        {
            var a=ReadWeatherPicture(dirs[0],receipts[0].Frames[i]);
            var b=ReadWeatherPicture(dirs[1],receipts[1].Frames[i]);
            var c=ReadWeatherPicture(dirs[2],receipts[2].Frames[i]);
            var d=ReadWeatherPicture(dirs[3],receipts[3].Frames[i]);string name=receipts[0].Frames[i].Name;
            var diff=WeatherDifference(a,b,all);
            var map=Likeness(Luma(a),Luma(b),a.Width,a.Height);
            r.Say(Over(map,a.Width,a.Height,all)>=limits.Whole&&diff.Mean255<=1.0,name+": old/new weather OFF whole",diff.Text);
            foreach(var (region,box) in regions)
            {
                float likeness=Over(map,a.Width,a.Height,box),colour=Gap(Mean(a,box),Mean(b,box));
                r.Say(likeness>=limits.Region&&colour<=limits.Colour,$"{name}: OFF {region}",$"SSIM {likeness:0.0000}; colour {colour:0.00}/255; {WeatherDifference(a,b,box).Text}");
            }
            r.Say(b.Rgba.AsSpan().SequenceEqual(d.Rgba),name+": OFF A-B-A return exact decoded pixels");
            var on=WeatherDifference(b,c,all);dynamic|=on.Changed>0;
            string effect=WeatherDeltaSignature(b,c);
            if(i==0)effectAtZero=effect;else if(i<receipts[0].Frames.Length-1)temporal|=effect!=effectAtZero;
            r.Say(true,name+": weather ON/OFF measured",on.Text+"; signed RGB effect SHA-256 "+effect);
            if(i==receipts[0].Frames.Length-1)
            {
                for(int j=0;j<dirs.Length;j++)
                {
                    var first=ReadWeatherPicture(dirs[j],receipts[j].Frames[0]);
                    var last=j==0?a:j==1?b:j==2?c:d;
                    r.Say(first.Rgba.AsSpan().SequenceEqual(last.Rgba),$"capture {j}: same clock 0 after 30 exact decoded pixels");
                }
            }
        }
        r.Say(dynamic,"weather visual impact differs from OFF at one or more matching times");
        r.Say(temporal,"weather-specific visual effect changes across distinct clock ticks");
    }
    private static void WeatherWater(Report r,string[] dirs,ShaderCaptureReceipt[] receipts,Dictionary<string,int[]> regions)
    {
        WeatherNeed(regions.Keys.Any(n=>n.StartsWith("water-",StringComparison.Ordinal))&&regions.Keys.Any(n=>n.StartsWith("forbidden-",StringComparison.Ordinal)),
            "water crop needs independently selected water-* and forbidden-* terrain boxes");
        WeatherNeed(regions.Keys.All(n=>n.StartsWith("water-",StringComparison.Ordinal)||n.StartsWith("forbidden-",StringComparison.Ordinal)),"unknown crop role");
        for(int i=0;i<receipts[0].Frames.Length;i++)
        {
            var a=ReadWeatherPicture(dirs[0],receipts[0].Frames[i]);var b=ReadWeatherPicture(dirs[1],receipts[1].Frames[i]);
            bool visible=false;
            foreach(var (name,box) in regions)
            {
                var diff=WeatherDifference(a,b,box);
                if(name.StartsWith("forbidden-",StringComparison.Ordinal))
                    r.Say(diff.Peak255<=1,$"{receipts[0].Frames[i].Name}: no visible water-layer leakage in {name}",diff.Text);
                else {visible|=diff.Mean255>=0.1;r.Say(true,$"{receipts[0].Frames[i].Name}: measured {name}",diff.Text);}
            }
            r.Say(visible,$"{receipts[0].Frames[i].Name}: visible water-layer contribution in selected water crop");
        }
        r.NotRun("true water geometry depth and impact contact","crop checks only; existing Vulkan depth test and surveyed trajectory do not certify physical spray");
    }
    public static int WeatherCommand(string mode,string[] args)
    {
        try
        {
            bool water=mode=="--weather-water-crop";
            string[] names=water?["--views","--regions","--place","--on","--no-water","--new-pins","--lang","--receipt"]:
                ["--views","--regions","--place","--old-off","--new-off","--on","--return-off","--old-pins","--new-pins","--lang","--receipt"];
            var arg=new Dictionary<string,string>(StringComparer.Ordinal);
            WeatherNeed(args.Length==names.Length*2,"all exact weather arguments required; see WEATHER-PROTOTYPE.md");
            for(int i=0;i<args.Length;i+=2)WeatherNeed(names.Contains(args[i])&&arg.TryAdd(args[i],args[i+1]),"unknown or repeated weather argument: "+args[i]);
            WeatherNeed(arg["--lang"] is "fr" or "en","explicit fr or en required");
            bool french=arg["--lang"]=="fr";
            string[] dirKeys=water?["--on","--no-water"]:["--old-off","--new-off","--on","--return-off"];
            var dirs=dirKeys.Select(k=>Path.TrimEndingDirectorySeparator(View.PlainPath(arg[k]))).ToArray();
            WeatherNeed(dirs.Distinct(OperatingSystem.IsWindows()?StringComparer.OrdinalIgnoreCase:StringComparer.Ordinal).Count()==dirs.Length,"independent capture folders required");
            string path=View.PlainPath(arg["--receipt"]);WeatherNeed(!Path.Exists(path),"receipt already exists");
            var viewsPath=View.PlainPath(arg["--views"]);var regionPath=View.PlainPath(arg["--regions"]);
            var views=WeatherPlan(View.Load(viewsPath));var regions=WeatherRegions(regionPath);
            var r=new Report();string? manifest=null;
            var fingerprints=new Dictionary<string,string>{{"views",ShaderCaptureReceipt.HashFile(viewsPath)},{"regions",ShaderCaptureReceipt.HashFile(regionPath)}};
            r.Part(3,"weather-capture",()=>{
                using var pack=Pack.Open(arg["--place"],pinned:true);pack.Verify();manifest=pack.ManifestSha;
                var ground=new Ground(pack);float[] z=views.Select(v=>v.On(ground).Z).ToArray();
                var receipts=dirs.Select(ShaderCaptureReceipt.Read).ToArray();
                var next=ShaderModuleReceipt.Read(arg["--new-pins"]);
                fingerprints.Add("new-pins",ShaderCaptureReceipt.HashFile(arg["--new-pins"]));
                for(int i=0;i<dirs.Length;i++)fingerprints.Add(dirKeys[i],ShaderCaptureReceipt.HashFile(Path.Combine(dirs[i],ShaderCaptureReceipt.FileName)));
                if(water)
                {
                    WeatherNeed(views.All(v=>v.Brick(8)>0),"expected water brick must be on before isolation");
                    WeatherCapture(receipts[0],next,receipts[0],manifest,views,z,french,true,true);
                    WeatherCapture(receipts[1],next,receipts[0],manifest,views,z,french,true,false);
                    WeatherWater(r,dirs,receipts,regions);
                }
                else
                {
                    var old=ShaderModuleReceipt.Read(arg["--old-pins"]);WeatherPins(old,next);
                    fingerprints.Add("old-pins",ShaderCaptureReceipt.HashFile(arg["--old-pins"]));
                    WeatherCapture(receipts[0],old,receipts[0],manifest,views,z,french,false,true);
                    for(int i=1;i<receipts.Length;i++)WeatherCapture(receipts[i],next,receipts[0],manifest,views,z,french,i==2,true);
                    WeatherOffline(r,dirs,receipts,regions);
                }
            });
            r.Part(4,"weather-limitations",()=>r.NotRun("GPU execution, physical weather and frame pacing","verified capture files only; native visual and performance review required"));
            foreach(var c in r.All)Console.WriteLine(Report.Line(c));
            using var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            JsonSerializer.Serialize(f,new{Format=1,Mode=mode,PackSha=manifest,Fingerprints=fingerprints,GraphicsCardTested=false,Checks=r.All},Receipt.Json);
            return r.Count(Outcome.RED)==0?0:1;
        }
        catch(Exception e)when(e is InvalidDataException or IOException or UnauthorizedAccessException or JsonException)
        {Console.Error.WriteLine(e.Message);return 2;}
    }
    public static int WeatherSelfCheck()
    {
        var r=new Report();r.Part(3,"weather pair contract",()=>{
            var views=WeatherTimes.Select((t,i)=>new View{Nom="t"+i,Temps=t}).ToArray();WeatherPlan(views);
            var h=new string('a',64);var k=new string('b',64);
            var ap=new SortedDictionary<string,string>(SlangSet.Stages.ToDictionary(n=>n,n=>h),StringComparer.Ordinal);
            var bp=new SortedDictionary<string,string>(SlangSet.Stages.ToDictionary(n=>n,n=>k),StringComparer.Ordinal);
            var p=new ShaderModuleReceipt(1,"slang",h,ap);var q=new ShaderModuleReceipt(1,"slang",k,bp);
            const float zz=2000;var z=views.Select(_=>zz).ToArray();
            ShaderCaptureReceipt Capture(ShaderModuleReceipt pin,bool on,bool water)=>new(2,"slang",pin.AssemblySha,h,
                "11111111:22222222:33333333:44444444:55555555555555555555555555555555",h,4,true,pin.ShaderSha,
                views.Select(v=>{var a=ShaderCaptureReceipt.Pose.Of(WeatherView(v,on,water));var b=a with{Z=zz};return new ShaderCaptureReceipt.Frame(v.Nom,a,b,b.Sha(),WeatherWidth,WeatherHeight,h,1);}).ToArray());
            var a=Capture(p,false,true);var b=Capture(q,false,true);var on=Capture(q,true,true);var dry=Capture(q,true,false);
            WeatherPins(p,q);WeatherCapture(a,p,a,h,views,z,true,false,true);WeatherCapture(b,q,a,h,views,z,true,false,true);WeatherCapture(on,q,a,h,views,z,true,true,true);WeatherCapture(dry,q,on,h,views,z,true,true,false);
            r.Say(true,"distinct pinned Slang OFF pair, weather ON and water isolation admitted");
            r.Refused(()=>WeatherPins(p,p),"same executable and modules");
            r.Refused(()=>WeatherCapture(b,p,a,h,views,z,true,false,true),"candidate re-labelled with old pins");
            r.Refused(()=>WeatherCapture(on,q,a,h,views,z,true,false,true),"weather ON re-labelled OFF");
            r.Refused(()=>WeatherCapture(on,q,on,h,views,z,true,true,false),"water ON re-labelled dry");
            r.Refused(()=>WeatherCapture(b with{Samples=1},q,a,h,views,z,true,false,true),"MSAA fallback");
            r.Refused(()=>WeatherCapture(b with{Renderer="DiscreteGpu"},q,a,h,views,z,true,false,true),"non-exact adapter");
            r.Refused(()=>WeatherCapture(b with{French=false},q,a,h,views,z,true,false,true),"different language");
            r.Refused(()=>WeatherCapture(b with{PackSha=k},q,a,h,views,z,true,false,true),"different terrain pack");
            r.Refused(()=>WeatherCapture(b with{MachineSha=k},q,a,h,views,z,true,false,true),"different machine");
            r.Refused(()=>WeatherCapture(b with{Frames=b.Frames.Reverse().ToArray()},q,a,h,views,z,true,false,true),"incorrect actual capture order");
            r.Refused(()=>WeatherCapture(b with{Renderer="11111111:22222222:33333333:44444444:00000000000000000000000000000000"},q,a,h,views,z,true,false,true),"zero renderer UUID");
            var changed=views.ToArray();changed[3]=changed[3] with{X=2};r.Refused(()=>WeatherPlan(changed),"changed camera during motion");
            changed=views.ToArray();changed[5]=changed[5] with{Temps=31};r.Refused(()=>WeatherPlan(changed),"no clock return");
            var wrong=b.Frames.ToArray();var pos=wrong[0].Resolved with{Z=300};wrong[0]=wrong[0] with{Resolved=pos,ViewSha=pos.Sha()};
            r.Refused(()=>WeatherCapture(b with{Frames=wrong},q,a,h,views,z,true,false,true),"wrong independently resolved height");
            wrong=b.Frames.ToArray();wrong[0]=wrong[0] with{Width=1920};r.Refused(()=>WeatherCapture(b with{Frames=wrong},q,a,h,views,z,true,false,true),"not 4K");
            wrong=b.Frames.ToArray();wrong[0]=wrong[0] with{Exposure=2};r.Refused(()=>WeatherCapture(b with{Frames=wrong},q,a,h,views,z,true,false,true),"different exposure");
            var px=new byte[4*4*4];var copy=px.ToArray();copy[0]=2;
            var x=new Picture(px,4,4,h);var y=new Picture(copy,4,4,k);
            var delta=WeatherDifference(x,y,[0,0,4,4]);r.Say(delta.Peak255==2&&delta.Changed==1&&delta.Pixels==16,"normalized pixel metric sees forbidden leakage");
            r.Say(WeatherDifference(x,x,[0,0,4,4]).Peak255==0,"exact repeated pixels");
            r.Say(WeatherDeltaSignature(x,y)!=WeatherDeltaSignature(y,x)&&WeatherDeltaSignature(x,x)==WeatherDeltaSignature(y,y),"signed weather effect is distinct and zero independent of underlying frame");
        });
        foreach(var c in r.All)Console.WriteLine(Report.Line(c));Console.WriteLine(r.Counts()+"; synthetic inputs, GPU not run");
        return r.Count(Outcome.RED)==0?0:1;
    }
}