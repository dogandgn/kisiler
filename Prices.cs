using System.Text.Json;
using System.Net;
using System.Net.Http.Headers;
using System.Globalization;

namespace HoverPrice;
record Quote(string Name, double Value, string? Market=null);
enum UnitMode { Auto, Chaos, Exalted, Divine }
record Book(string League, DateTimeOffset AsOf, double Ex, double Chaos, Dictionary<string,Quote> Items)
{
    internal static readonly Book Seed=JsonSerializer.Deserialize<Book>(Vision.Resource("seed.json"))!;
    public static Book Empty(string league)=>new(league,DateTimeOffset.MinValue,0,0,[]);
    internal static string Num(double d)=>d.ToString(d>=1000?"N0":d>=1?"0.##":d>=.01?"0.###":"0.######",Ui.Culture);
    internal static UnitMode Mode {get;set;}=UnitMode.Auto;
    public UnitMode Preferred(Quote q)=>Mode!=UnitMode.Auto?Mode:q.Market switch {
        "chaos"=>UnitMode.Chaos,"divine"=>UnitMode.Divine,"exalted"=>UnitMode.Exalted,
        _=>q.Value>=1?UnitMode.Divine:UnitMode.Exalted
    };
    public double In(Quote q,UnitMode m)=>q.Value*(m==UnitMode.Chaos?Chaos:m==UnitMode.Exalted?Ex:1);
    public string Price(Quote q,int count=1,UnitMode? unit=null)
    {
        var m=unit??Preferred(q);
        var amount=In(q,m)*count;
        return (amount is >0 and <.000001?"<"+Num(.000001):Num(amount))+(m==UnitMode.Chaos?" Chaos":m==UnitMode.Exalted?" Ex":" Div");
    }
    public string Alternate(Quote q,int count=1)=>string.Join("    ·    ",new[]{UnitMode.Chaos,UnitMode.Exalted,UnitMode.Divine}
        .Where(u=>u!=Preferred(q)).Select(m=>Price(q,count,m)));
    public string At=>AsOf==DateTimeOffset.MinValue?Ui.NoData:AsOf.LocalDateTime.ToString("dd MMM HH:mm",Ui.Culture);
    public bool Old=>DateTimeOffset.UtcNow-AsOf>TimeSpan.FromMinutes(90);
    internal static readonly string[] Groups=Seed.Items.Keys.Select(k=>k.Split('/')[0]).Distinct().ToArray();
}

sealed class Prices
{
    internal static readonly string[] Leagues=[Book.Seed.League,"HC Conquerors of Wraeclast","Standard","Hardcore","Early Access","HC Early Access"];
    static readonly HttpClient http=new(new HttpClientHandler{AutomaticDecompression=DecompressionMethods.All,AllowAutoRedirect=false})
        {Timeout=TimeSpan.FromSeconds(10),MaxResponseContentBufferSize=3*1024*1024};
    internal static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HoverPrice");
    static readonly JsonSerializerOptions json=new(){MaxDepth=32};
    readonly string root;
    internal string Folder=>root;
    public Prices(string? folder=null){root=folder??Root;}
    string FileFor(string league)=>Path.Combine(root,"exchange-v3-"+Array.IndexOf(Leagues,league)+".json");
    public bool LoadEnglish()
    {
        try{return File.ReadAllText(Path.Combine(root,"language.txt")).Trim()=="en";}catch{return false;}
    }
    public void SaveEnglish(bool english)
    {
        try{Directory.CreateDirectory(root);File.WriteAllText(Path.Combine(root,"language.txt"),english?"en":"tr");}catch{}
    }
    public UnitMode LoadMode()
    {
        try{if(Enum.TryParse<UnitMode>(File.ReadAllText(Path.Combine(root,"display.txt")),out var m)&&Enum.IsDefined(m))return m;}catch{}
        return UnitMode.Auto;
    }
    public void SaveMode(UnitMode mode)
    {
        try{Directory.CreateDirectory(root);File.WriteAllText(Path.Combine(root,"display.txt"),mode.ToString());}catch{}
    }
    public string Current()
    {
        try{var s=File.ReadAllText(Path.Combine(root,"league.txt")).Trim();if(Leagues.Contains(s))return s;}catch{}
        return Leagues[0];
    }
    public void Select(string league)
    {
        try{Directory.CreateDirectory(root);File.WriteAllText(Path.Combine(root,"league.txt"),league);}catch{}
    }
    public Book Load(string league)
    {
        try{
            var b=JsonSerializer.Deserialize<Book>(File.ReadAllBytes(FileFor(league)),json);
            if(b is not null && b.League==league && b.Items is {Count:>0} && b.Chaos>0 && b.Ex>0 && b.AsOf<=DateTimeOffset.UtcNow.AddMinutes(5))return b;
        }catch{}
        return league==Book.Seed.League?Book.Seed:Book.Empty(league);
    }
    public static (double ex,double chaos) Add(string group,JsonElement doc,Dictionary<string,Quote> items)
    {
        var core=doc.GetProperty("core");
        var rates=core.GetProperty("rates");
        string primary=core.GetProperty("primary").GetString()!;
        double Rate(string key)=>primary==key?1:rates.GetProperty(key).GetDouble();
        var factor=Rate("divine");
        if(factor<=0||Rate("exalted")<=0||Rate("chaos")<=0)throw new InvalidDataException();
        var names=doc.GetProperty("items").EnumerateArray().ToDictionary(a=>a.GetProperty("id").GetString()!,a=>a.GetProperty("name").GetString()!);
        int count=0;
        foreach(var row in doc.GetProperty("lines").EnumerateArray())
        {
            var id=row.GetProperty("id").GetString()!;
            if(names.TryGetValue(id,out var name) && row.TryGetProperty("primaryValue",out var v) && v.ValueKind==JsonValueKind.Number && v.TryGetDouble(out double val) && val>0 && double.IsFinite(val))
            {
                var market=row.TryGetProperty("maxVolumeCurrency",out var cur)&&cur.ValueKind==JsonValueKind.String?cur.GetString()?.ToLowerInvariant():null;
                items[group+"/"+id]=new(name,val*factor,market);count++;
            }
        }
        if(group=="Currency" && count<3)throw new InvalidDataException();
        return (Rate("exalted")/factor,Rate("chaos")/factor);
    }
    public async Task<Book> Refresh(string league,CancellationToken token)
    {
        if(!Leagues.Contains(league))throw new ArgumentException();
        var items=new Dictionary<string,Quote>();
        double ex=0,chaos=0;
        foreach(string group in Book.Groups)
        {
            string url="https://poe.ninja/poe2/api/economy/exchange/current/overview?league="+Uri.EscapeDataString(league)+"&type="+group;
            string path=Path.Combine(root,"http",Array.IndexOf(Leagues,league)+"-"+group);
            using var req=new HttpRequestMessage(HttpMethod.Get,url);
            req.Headers.UserAgent.ParseAdd("HoverPrice/"+Updates.Current[1..]+" (personal Windows client; PoE2 economy)");
            if(File.Exists(path+".etag")&&File.Exists(path+".data")&&EntityTagHeaderValue.TryParse(await File.ReadAllTextAsync(path+".etag",token),out var tag))req.Headers.IfNoneMatch.Add(tag);
            using var response=await http.SendAsync(req,token);
            byte[] bytes;
            if(response.StatusCode==HttpStatusCode.NotModified)bytes=await File.ReadAllBytesAsync(path+".data",token);
            else{response.EnsureSuccessStatusCode();bytes=await response.Content.ReadAsByteArrayAsync(token);}
            using var doc=JsonDocument.Parse(bytes);
            var rates=Add(group,doc.RootElement,items);
            if(group=="Currency")(ex,chaos)=rates;
            if(response.IsSuccessStatusCode && response.Headers.ETag is { } etag)
            {
                try {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    File.Delete(path+".etag");
                    await File.WriteAllBytesAsync(path+".data",bytes,token);
                    await File.WriteAllTextAsync(path+".etag",etag.ToString(),token);
                } catch(IOException){}catch(UnauthorizedAccessException){}
            }
            await Task.Delay(160,token);
        }
        var fresh=new Book(league,DateTimeOffset.UtcNow,ex,chaos,items);
        try
        {
            string path=FileFor(league);
            Directory.CreateDirectory(root);
            await File.WriteAllBytesAsync(path+".new",JsonSerializer.SerializeToUtf8Bytes(fresh),token);
            File.Move(path+".new",path,true);
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return fresh;
    }
}
