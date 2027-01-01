using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kisiler;

enum FarmMode { Balanced, Grand, Currency, Experience, Logbook, Safe }
enum Propagation { Default, Double, Nothing }
enum Investment { None, Power, Experience, Quantity }
enum Strategy { None, Speed, Impact }
enum Development { None, Remnants, Explosives }
enum Territory { None, Remnants, Expeditions }
enum OceanBiome { None, Water, Mountain, Grass, Forest, Swamp, Desert }

// Shared between maps. Only an explicit save changes the default, never a scan.
sealed record FarmProfile
{
    public bool Inscriptions {get;init;}
    public bool Breeding {get;init;}
    public bool SlotHistory {get;init;}
    public bool KnownRunesOnly {get;init;}=true;
    public LootEntry[]? Observations {get;init;}
    internal bool BreedingActive=>Master==AtlasMaster.Hilda&&Breeding;
    public AtlasMaster Master {get;init;}
    public bool Pressure {get;init;}
    public bool Translations {get;init;}
    public BuildRisk Risks {get;init;}=BuildRisk.All;
    public bool AlwaysBlock {get;init;}
    public uint TreeMask {get;init;}
    internal int Points=>System.Numerics.BitOperations.PopCount(TreeMask);
    public FarmMode Mode {get;init;}
    public Propagation Transfer {get;init;}
    public Investment Investment {get;init;}
    public Strategy Strategy {get;init;}
    public bool Traction {get;init;}
    public bool Seeds {get;init;}
    public int LogbookNodes {get;init;}
    public bool Quest {get;init;}
    public Development Development {get;init;}
    public Territory Territory {get;init;}
    public OceanBiome Biome {get;init;}
    public bool BiomeAdept {get;init;}
    public bool Sentries {get;init;}
    public bool Tomb {get;init;}
    public bool Lucky {get;init;}
    internal static readonly FarmProfile Default=new();
    static readonly JsonSerializerOptions json=new(){Converters={new JsonStringEnumConverter(null,false)},WriteIndented=true};
    internal bool Valid=>(Observations==null||Observations.Length<=64&&Observations.All(x=>x is {Valid:true}))&&Enum.IsDefined(Master)&&(Risks&~BuildRisk.All)==0&&Enum.IsDefined(Mode)&&Enum.IsDefined(Transfer)&&Enum.IsDefined(Investment)&&
        Enum.IsDefined(Strategy)&&Enum.IsDefined(Development)&&Enum.IsDefined(Territory)&&Enum.IsDefined(Biome)&&
        LogbookNodes is >=0 and <=12&&(!BiomeAdept||Biome!=OceanBiome.None)&&AtlasTree.Consistent(this);
    internal static FarmProfile Load(string path,out bool bad)
    {
        bad=false;
        try{
            if(!File.Exists(path))return Default;
            if(new FileInfo(path).Length<=131072&&JsonSerializer.Deserialize<FarmProfile>(File.ReadAllText(path),json) is {Valid:true} p)return p;
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException){}
        bad=true;return Default;
    }
    internal bool Save(string path)
    {
        if(!Valid)return false;
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(tmp,JsonSerializer.Serialize(this,json));
            File.Move(tmp,path,true);return true;
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){
            try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}
            return false;
        }
    }
    internal static string Title(FarmMode m)=>m switch{
        FarmMode.Grand=>"Grand Farm",FarmMode.Currency=>"Currency",FarmMode.Experience=>"XP",FarmMode.Logbook=>"Logbook",
        FarmMode.Safe=>Ui.English?"Safe":"Güvenli",_=>Ui.English?"Balanced":"Dengeli"
    };

    // Relative weights only. Never modify the quoted price or the physical geometry.
    internal bool AffectsGrand=>Mode!=FarmMode.Balanced||Investment!=Investment.None||Transfer==Propagation.Double||
        Traction||Strategy!=Strategy.None||BiomeAdept||Sentries||Tomb;
    internal double PriceWeight=>Mode switch{FarmMode.Currency=>1.5,FarmMode.Experience=>.32,FarmMode.Logbook=>.55,FarmMode.Grand=>.8,_=>1};
    internal double WaveCost=>(Mode switch{FarmMode.Grand=>.012,FarmMode.Experience=>.004,FarmMode.Safe=>.16,
        FarmMode.Logbook=>.045,_=>RecipePick.WaveCost})*(Strategy==Strategy.Speed?.65:Strategy==Strategy.Impact?.84:1);
    internal double Value(RecipePick p,bool regular)
    {
        var raw=p.Chaos is double c?c*PriceWeight-WaveCost*(p.Waves>0?p.Waves:4):-RecipePick.UnknownCost;
        if(regular)raw=Math.Max(0,raw);
        return raw+p.Waves*(Mode switch{FarmMode.Grand=>.055,FarmMode.Experience=>.18,FarmMode.Safe when regular=>-.06,_=>0});
    }
    internal double ChainWeight=>Mode switch{FarmMode.Grand=>1.45,FarmMode.Experience=>.8,FarmMode.Currency=>.25,
        FarmMode.Safe=>.35,_=>1};
    internal double Mark(Landmark k,double baseValue)=>baseValue*(Mode switch{
        FarmMode.Currency when k==Landmark.Currency=>4,
        FarmMode.Currency when FieldNote.Chest(k)=>1.65,
        FarmMode.Experience or FarmMode.Logbook=>.55,_=>1});
    internal bool Blocked(FieldNote f)=>f.Avoid||(Mode==FarmMode.Safe||AlwaysBlock)&&(Risks&f.Risks)!=0;
    internal double Field(FieldNote f,bool regular)=>Blocked(f)?0:f.TargetValue(regular)+(f.Kind switch{
        FieldKind.Sentry when Sentries=>.42,FieldKind.Tomb when Tomb=>.65,
        FieldKind.RunicFlag when regular=>LogbookNodes*.05*.55+(Mode==FarmMode.Logbook?1.4:0),
        FieldKind.RunicFlag when Mode==FarmMode.Grand=>.16,_=>0});
    // Cultivate the Sea confers a biome tag, never the corresponding Adept by itself.
    internal double BiomeWeight(bool regular,bool chest){
        if(!BiomeAdept||regular)return 0;
        if(chest)return Biome==OceanBiome.Mountain?.08:0;
        return Biome switch{
            OceanBiome.Forest=>.045,OceanBiome.Grass=>.015,OceanBiome.Water=>.016,
            OceanBiome.Desert=>.015,_=>0};
    }
    internal double Effect(FieldNote f)=>f.Kind switch{
        FieldKind.Experience when Mode==FarmMode.Experience=>4,
        FieldKind.Logbooks when Mode==FarmMode.Logbook=>3,
        FieldKind.MonsterQuantity or FieldKind.ChestQuantity when Mode==FarmMode.Currency=>1.6,
        FieldKind.PackSize or FieldKind.DuplicateRunic when Mode is FarmMode.Grand or FarmMode.Experience=>1.5,
        _=>1};
    internal double RefinementValue(RecipePick p){
        // Stop a late geometric adjustment from silently adding a risky long encounter.
        if(Mode==FarmMode.Safe)return 0;
        if(Mode==FarmMode.Balanced)return p.Utility;
        return p.Chaos.HasValue?Value(p,false):-RecipePick.UnknownCost;
    }
    internal double TractionBonus(int completed)=>Traction?50d*completed:0;
    internal double Extra(int suppliers)=>Transfer==Propagation.Double?.25*suppliers:0;
    internal double PerModifier=>Investment switch{Investment.Experience=>5,Investment.Quantity=>1,_=>0};
    internal double SeedChance(double modifiers)=>Seeds?50*modifiers:0;
    internal double FlagBonus(double modifiers)=>SeedChance(modifiers)*.0015*(Mode==FarmMode.Logbook?1.7:1);
}
