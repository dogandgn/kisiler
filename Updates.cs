using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Kisiler;

sealed record UpdatePrefs(bool Startup=true,bool Notify=true,bool Auto=false,bool Beta=false,string Skip="")
{
    internal static UpdatePrefs Load(string root)
    {
        try {return JsonSerializer.Deserialize<UpdatePrefs>(File.ReadAllBytes(Path.Combine(root,"updates.json")))??new();}
        catch{return new();}
    }
    internal bool Save(string root)
    {
        try {
            Directory.CreateDirectory(root);
            string file=Path.Combine(root,"updates.json");
            File.WriteAllBytes(file+".tmp",JsonSerializer.SerializeToUtf8Bytes(this));
            File.Move(file+".tmp",file,true);return true;
        } catch{return false;}
    }
    internal bool Prompt(string tag)=>Startup&&Skip!=tag&&(Notify||Auto);
}

sealed record Package(string Tag,long Size,string ZipHash,string ExeHash,string English,string Turkish)
{
    public string Name=>"KISILER-"+Tag[1..]+"-win-x64.zip";
    public string Page=>Updates.Site+"/releases/tag/"+Tag;
    public string Notes=>Ui.English?English:Turkish;
}
sealed record Offer(Package Package,byte[] Manifest);
static class Updates
{
    internal const string Site="https://github.com/dogandgn/kisiler";
    internal const string Current="v1.8";
#if DEBUG
    internal static string DisplayVersion=>Current[1..]+" · TEST";
#else
    internal static string DisplayVersion=>Current[1..];
#endif
    const string Api="https://api.github.com/repos/dogandgn/kisiler/releases?per_page=30";
    const string Key="MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEe1b2O1k+AX+3EUueidCVF6cYgaMxyn1jzoY0qRDeRmcWO93I0AGZpomruP01rUcQpkA1aZImMjNb9NqoTd2NCg==";
    internal const long Limit=192*1024*1024;
    static readonly HttpClient http=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,AutomaticDecompression=DecompressionMethods.All})
        {Timeout=TimeSpan.FromSeconds(25)};
    // Parse only the publisher's tag syntax. A final build supersedes all betas of that version.
    internal static (int Major,int Minor,int Patch,int Build)? Rank(string? tag)
    {
        var m=Regex.Match(tag??"",@"\Av(0|[1-9][0-9]{0,5})\.(0|[1-9][0-9]{0,5})(?:\.(0|[1-9][0-9]{0,5}))?(?:-beta\.([1-9][0-9]{0,5}))?\z");
        if(!m.Success)return null;
        int N(int i,int fallback=0)=>m.Groups[i].Success?int.Parse(m.Groups[i].Value):fallback;
        return (N(1),N(2),N(3),N(4,int.MaxValue));
    }
    internal static bool Newer(string tag,string current)=>Rank(tag) is {} r&&Rank(current) is {} c&&r.CompareTo(c)>0;
    internal static string? Select(JsonElement releases,bool beta,string current)
    {
        string? best=null;
        foreach(var r in releases.EnumerateArray()){
            var tag=r.GetProperty("tag_name").GetString();
            if(tag==null||r.GetProperty("draft").GetBoolean()||!Newer(tag,best??current))continue;
            bool preview=tag.Contains("-beta.");
            if(preview!=r.GetProperty("prerelease").GetBoolean()||preview&&!beta)continue;
            best=tag;
        }
        return best;
    }
    sealed record Signed(byte[] Payload,byte[] Signature);
    internal static Package Verify(byte[] raw,string tag)
    {
        if(raw.Length>24000||Rank(tag)==null)throw new InvalidDataException();
        var env=JsonSerializer.Deserialize<Signed>(raw)??throw new InvalidDataException();
        using var key=ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(Key),out _);
        if(!key.VerifyData(env.Payload,env.Signature,HashAlgorithmName.SHA256))throw new CryptographicException();
        var p=JsonSerializer.Deserialize<Package>(env.Payload)??throw new InvalidDataException();
        if(p.Tag!=tag||p.Size is <=0 or >Limit||p.English.Length>1500||p.Turkish.Length>1500||
           !Regex.IsMatch(p.ZipHash,@"\A[A-F0-9]{64}\z")||!Regex.IsMatch(p.ExeHash,@"\A[A-F0-9]{64}\z"))throw new InvalidDataException();
        return p;
    }
    static async Task Fetch(string url,Stream output,long max,CancellationToken ct,IProgress<int>? progress=null)
    {
        var uri=new Uri(url);
        for(int hop=0;hop<4;hop++){
            if(uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo!=""||
               uri.Host is not ("github.com" or "api.github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com"))
                throw new InvalidDataException();
            using var req=new HttpRequestMessage(HttpMethod.Get,uri);
            req.Headers.UserAgent.ParseAdd("Kisiler/"+Current[1..]);
            using var res=await http.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,ct).ConfigureAwait(false);
            if((int)res.StatusCode is >=300 and <400&&res.Headers.Location is {} next){uri=new(uri,next);continue;}
            res.EnsureSuccessStatusCode();
            if(res.Content.Headers.ContentLength>max)throw new InvalidDataException();
            await using var stream=await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            var chunk=new byte[81920];int n,prior=-1;long bytes=0;
            while((n=await stream.ReadAsync(chunk,ct).ConfigureAwait(false))>0){
                bytes+=n;if(bytes>max)throw new InvalidDataException();
                await output.WriteAsync(chunk.AsMemory(0,n),ct).ConfigureAwait(false);
                int percent=(int)(100*bytes/max);
                if(percent!=prior){progress?.Report(percent);prior=percent;}
            }
            return;
        }
        throw new InvalidDataException();
    }
    internal static async Task<Offer?> Check(bool beta,CancellationToken ct,string current=Current)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(18));
        using var body=new MemoryStream();
        await Fetch(Api,body,4*1024*1024,timeout.Token);
        using var doc=JsonDocument.Parse(body.ToArray());
        var tag=Select(doc.RootElement,beta,current);
        if(tag==null)return null;
        using var data=new MemoryStream();
        await Fetch($"{Site}/releases/download/{tag}/KISILER-update.json",data,24000,timeout.Token);
        byte[] raw=data.ToArray();
        return new(Verify(raw,tag),raw);
    }
    internal static async Task Download(Package p,string path,CancellationToken ct,IProgress<int> progress)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(5));
        await using var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true);
        await Fetch($"{Site}/releases/download/{p.Tag}/{p.Name}",output,p.Size,timeout.Token,progress);
        if(output.Length!=p.Size)throw new InvalidDataException();
    }
}
