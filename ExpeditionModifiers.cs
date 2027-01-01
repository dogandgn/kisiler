using System.Text.RegularExpressions;
using System.Runtime.CompilerServices;

namespace Kisiler;

enum AtlasMaster { None, Doryani, Jado, Hilda }

// Immutable and scoped to one saved site. Tablet values are base rolls.
// Leave the random amplification at zero if only adjusted totals are known.
sealed record SiteBonuses
{
    // Final increases for this encounter. Zero leaves calibration on.
    public int PlacementRange {get;init;}
    public int ExplosiveRadius {get;init;}
    public int TabletTypes {get;init;}
    public bool AdjustedTablets {get;init;}
    public decimal WaveValue {get;init;}
    public decimal FlagValue {get;init;}
    public decimal UniqueValue {get;init;}
    public decimal WaystoneValue {get;init;}
    public int RareCount {get;init;}
    public int MagicCount {get;init;}
    public int MonsterTier {get;init;}
    public int ItemQuantity {get;init;}
    public int ItemRarity {get;init;}
    public int TabletEffectiveness {get;init;}
    public int TabletRare {get;init;}
    public int TabletItemRarity {get;init;}
    public int TabletTier {get;init;}
    public decimal LiquidCost {get;init;}
    public decimal RollAverage {get;init;}
    public decimal ChestValue {get;init;}
    public decimal RareValue {get;init;}
    public decimal CurrencyValue {get;init;}
    public decimal EntranceValue {get;init;}
    public decimal SpecialValue {get;init;}
    internal double Estimate(Landmark k)=>(double)(k switch{
        Landmark.Currency=>CurrencyValue,Landmark.Rare=>RareValue,Landmark.Light=>EntranceValue,
        Landmark.Special=>SpecialValue,Landmark.Unique when UniqueValue>0=>UniqueValue,
        Landmark.Waystone when WaystoneValue>0=>WaystoneValue,
        Landmark.Mystery or Landmark.Unique or Landmark.Waystone=>ChestValue,_=>0m});
    public int MonsterQuantity {get;init;}
    public int MonsterRarity {get;init;}
    public int Effectiveness {get;init;}
    public int PackSize {get;init;}
    public int Chests {get;init;}
    public int DoubleChest {get;init;}
    public int RunicChance {get;init;}
    // "of Twins" has Surpassing Chance, including additional full rolls above 100%.
    public int TwinsChance {get;init;}
    public int Logbooks {get;init;}
    public int TabletEffect {get;init;}
    public int ExplicitMods {get;init;}
    public int MinSlots {get;init;}
    internal bool Valid=>PlacementRange is >=0 and <=100&&ExplosiveRadius is >=0 and <=100&&
        RareCount is >=0 and <=999&&MagicCount is >=0 and <=999&&MonsterTier is >=0 and <=999&&
        ItemQuantity is >=0 and <=999&&ItemRarity is >=0 and <=999&&TabletEffectiveness is >=0 and <=999&&
        TabletRare is >=0 and <=999&&TabletItemRarity is >=0 and <=999&&TabletTier is >=0 and <=999&&
        TabletTypes is >=0 and <=12&&new[]{FlagValue,WaveValue,UniqueValue,WaystoneValue,LiquidCost,RollAverage,ChestValue,RareValue,CurrencyValue,EntranceValue,SpecialValue}.All(v=>v is >=0 and <=9999&&decimal.Round(v,3)==v)&&
        MonsterQuantity is >=0 and <=999&&MonsterRarity is >=0 and <=999&&
        Effectiveness is >=0 and <=999&&PackSize is >=0 and <=999&&Chests is >=0 and <=999&&
        DoubleChest is >=0 and <=100&&RunicChance is >=0 and <=100&&TwinsChance is >=0 and <=999&&Logbooks is >=0 and <=999&&
        TabletEffect is >=0 and <=40&&ExplicitMods is >=0 and <=30&&MinSlots is 0 or 5 or 6 or 7;
    internal double Factor(FarmProfile f)=>AdjustedTablets?1:f.Master switch{
        AtlasMaster.Jado when f.Translations=>1+TabletEffect/100d,
        AtlasMaster.Hilda when f.Inscriptions=>1+.08*TabletTypes,
        _=>1};
    internal double RareBonus(FarmProfile f)=>RareCount+TabletRare*Factor(f)+(f.BreedingActive?15:0);
    internal int RareModifiers(FarmProfile f)=>3*Pressure(f)+(f.BreedingActive?25:0);
    internal double Extra(FarmProfile f)=>Math.Min(1-f.Extra(1),RunicChance*Factor(f)/100);
    internal double Twins(FarmProfile f)=>Math.Round(TwinsChance*Factor(f)/100,6);
    internal int Pressure(FarmProfile f)=>f.Master==AtlasMaster.Doryani&&f.Pressure?ExplicitMods:0;
    internal double Monster(FarmProfile f){
        int n=Pressure(f);
        double scale=Factor(f);
        double quality=.003*(MonsterQuantity+Effectiveness+ItemQuantity+2*n+TabletEffectiveness*scale)
            +.001*(MonsterRarity+ItemRarity+MonsterTier+n+(TabletTier+TabletItemRarity)*scale)
            +(f.Mode==FarmMode.Grand?.0008:.0025)*PackSize+.0004*RareModifiers(f)+
            (f.Mode==FarmMode.Grand?.002:.0015)*RareBonus(f)+.0008*MagicCount;
        // Smooth diminishing returns keep high investment maps distinguishable.
        return .28*quality/(.28+quality);
    }
    internal double Chest(FarmProfile f)=>Math.Min(.23,.004*(Chests+DoubleChest+ItemQuantity)+.0015*(ItemRarity+TabletItemRarity*Factor(f)));
    internal double Flag(FarmProfile f)=>Math.Min(.22,Logbooks*Factor(f)*.0015*(f.Mode==FarmMode.Logbook?3:1));
}

[Flags]
enum BuildRisk {
    None=0,Physical=1,Fire=2,Cold=4,Lightning=8,Chaos=16,Extra=32,Leech=64,NoCrit=128,
    Critical=256,Penetration=512,Avoid=1024,Flask=2048,Hexproof=4096,Recovery=8192,
    Defence=16384,Ailment=32768,Speed=65536,Resistance=131072,Damage=262144,
    Life=524288,Threshold=1048576,ElementalAilments=2097152,All=4194303
}

sealed partial record FieldNote
{
    static readonly ConditionalWeakTable<FieldNote,Analysis> cache=new();
    sealed record Analysis(FieldNote[] Additional,BuildRisk Risks);
    Analysis Details=>cache.GetValue(this,n=>new(n.ParseMore(),FindRisks(n.Text)));
    internal BuildRisk Risks=>Details.Risks;
    internal FieldNote[] Additional=>Details.Additional;
    internal IEnumerable<FieldNote> Effects {
        get {yield return this;foreach(var item in Additional)yield return item;}
    }
    FieldNote[] ParseMore(){
        if(Text.Length==0||Kind==FieldKind.Other||Parse(At,Text).Kind!=Kind)return [];
        // The editable primary percentage overrides its OCR value. Do not
        // infer a second bonus if the player corrected the type by hand.
        var used=new HashSet<FieldKind>{Kind,FieldKind.Other};
        if(Kind==FieldKind.RareAndMagic){used.Add(FieldKind.RareCount);used.Add(FieldKind.MagicCount);}
        var list=new List<FieldNote>();
        var normalized=Regex.Replace(Text.Replace('İ','I').Replace('ı','i').ToLowerInvariant(),@"\s+"," ");
        var parts=Regex.Split(normalized,@"(?=(?<![\d.,])\d{1,3}\s*%\s*increased\b|\brunic monsters drop other items instead|\bmonsters spawn with an additional|\bitems dropped by monsters have|\bmonsters have \+?\d{1,3}\s*% chance to coalesce|\brunic monsters are duplicated|\bsubsequent explosives have|\boil derrick|\bverisium sentry|\btomb of the fallen knight)");
        foreach(var piece in parts){
            var f=Parse(At,piece);
            if(used.Add(f.Kind))list.Add(f);
        }
        return list.ToArray();
    }

    internal static readonly (BuildRisk Key,string Tr,string En,string Pattern)[] Conditions=[
        (BuildRisk.Physical,"Fiziksel bağışıklık","Physical immunity",@"monsters are immune to physical damage|\bphysical damage immunity\b"),
        (BuildRisk.Fire,"Ateş bağışıklığı","Fire immunity",@"monsters are immune to fire damage|\bfire damage immunity\b"),
        (BuildRisk.Cold,"Soğuk bağışıklığı","Cold immunity",@"monsters are immune to cold damage|\bcold damage immunity\b"),
        (BuildRisk.Lightning,"Yıldırım bağışıklığı","Lightning immunity",@"monsters are immune to lightning damage|\blightning damage immunity\b"),
        (BuildRisk.Chaos,"Kaos bağışıklığı","Chaos immunity",@"monsters are immune to chaos damage|\bchaos damage immunity\b"),
        (BuildRisk.Extra,"Ek hasar","Extra damage",@"\b[1-9]\d*\s*% of damage as extra (fire|cold|lightning|chaos)\b"),
        (BuildRisk.Leech,"Can veya mana çalamama","No life or mana leech",@"(?:life|mana) (?:cannot|can't) be leeched from monsters|\b(?:cannot|can't) leech (?:life|mana)\b"),
        (BuildRisk.NoCrit,"Kritik vuramama","Cannot deal critical hits",@"hits against monsters (?:cannot|can't) be critical hits"),
        (BuildRisk.Critical,"Canavarların kritik vuruşları","Monster critical hits",@"hits (?:are always|always deal) critical hits|monsters always (?:deal |inflict )?critical hits|increased critical hit chance against enemies"),
        (BuildRisk.Penetration,"Direnç delme","Resistance penetration",@"monsters penetrate [1-9]\d*\s*% (?:of )?(fire|cold|lightning|chaos|elemental) resistances?|\b(?:fire|cold|lightning|chaos|elemental) resistance penetration\b"),
        (BuildRisk.Avoid,"Vuruş hasarından kaçınma","Avoid damage from hits",@"avoid all damage from hits|chance to avoid all damage\b"),
        (BuildRisk.Flask,"Flask dolmaması","No flask charges",@"(?:do not|don't|cannot|can't) grant flask charges"),
        (BuildRisk.Hexproof,"Lanet bağışıklığı","Hexproof",@"monsters are hexproof"),
        (BuildRisk.Recovery,"Can yenileyen canavarlar","Monster regeneration",@"monsters regenerate [1-9]\d*\s*% of (?:their )?maximum life"),
        (BuildRisk.Defence,"Zırh kırma veya kaçınılamayan vuruş","Armour break or unavoidable hits",@"hits (can't|cannot) be evaded|hits break armour"),
        (BuildRisk.Ailment,"Zehir, kanama veya lanet","Poison, bleed or curse",@"monsters poison on hit|hits contributes? to poison magnitude|hits inflict bleeding|monsters apply \d+ random curse"),
        (BuildRisk.Speed,"Hız artışı","Increased speed",@"monsters have [1-9]\d*\s*% increased (?:attack|cast|movement) speed"),
        (BuildRisk.Resistance,"Direnç artışı","Higher resistances",@"monsters have \+?[1-9]\d*\s*% to all (?:maximum )?resistances"),
        (BuildRisk.Damage,"Hasar artışı","Increased damage",@"monsters deal [1-9]\d*\s*% increased damage\b"),
        (BuildRisk.Life,"Azami can artışı","Increased maximum life",@"monsters have [1-9]\d*\s*% increased maximum life\b"),
        (BuildRisk.Threshold,"Elemental durum eşiği","Elemental ailment threshold",@"monsters have [1-9]\d*\s*% increased elemental ailment threshold"),
        (BuildRisk.ElementalAilments,"Donma, tutuşma veya şok","Freeze, flammability or shock",@"monsters have [1-9]\d*\s*% increased (?:freeze buildup|flammability magnitude|chance to shock)")
    ];
    static readonly (BuildRisk Key,Regex Test)[] riskRules=Conditions.Select(c=>(c.Key,new Regex(c.Pattern,RegexOptions.CultureInvariant))).ToArray();
    // Only repair known OCR confusions inside words. Don't guess missing
    // percentages or turn a reward line's number into a monster modifier.
    static string RiskText(string text){
        var s=text.Replace('İ','I').Replace('ı','i').ToLowerInvariant().Replace('’','\'').Replace('‘','\'');
        s=Regex.Replace(s,@"(?<=[a-z])-\s*\r?\n\s*(?=[a-z])","");
        s=Regex.Replace(s,@"\s+"," ").Replace("m0nsters","monsters").Replace("mon5ters","monsters")
            .Replace("rnonsters","monsters").Replace("darnage","damage").Replace("dam4ge","damage")
            .Replace("reslstance","resistance").Replace("llghtning","lightning").Replace("flre","fire")
            .Replace("can not","cannot").Replace("can t ","can't ").Replace("% ot damage as extra","% of damage as extra")
            .Replace("lmmune","immune").Replace("irnmune","immune").Replace("critlcal","critical").Replace("crltical","critical").Replace("arnour","armour")
            .Replace("leechcd","leeched").Replace("monstcrs","monsters").Replace("penctrat","penetrat");
        // A single immunity line may name several elements.
        s=Regex.Replace(s,@"\bmonsters are immune to ((?:(?:fire|cold|physical|chaos|lightning)(?:,?\s+(?:and\s+)?)){2,5})damage\b",
            m=>string.Join(" ",Regex.Matches(m.Groups[1].Value,@"fire|cold|lightning|physical|chaos").Select(x=>"monsters are immune to "+x.Value+" damage")));
        return Regex.Replace(s,@"\b(?:no|without|lose|loses|not) (?:any )?(?:fire|cold|lightning|physical|chaos|elemental) (?:damage immunity|resistance penetration)\b|\b(?:no|(?<![\d.])0\s*%) chance to avoid all damage(?: from hits)?|\b(?:cannot|can't|do not|don't|never) avoid all damage from hits|\b(?:no|without) (?:chance to )?(?:poison on hit|extra damage)\b"," ");
    }
    static BuildRisk FindRisks(string text){
        if(text.Length==0)return BuildRisk.None;
        string s=RiskText(text);
        BuildRisk mask=0;
        if(Regex.IsMatch(s,@"\bmonsters are immune to elemental damage\b|\belemental damage immunity\b"))
            mask|=BuildRisk.Fire|BuildRisk.Cold|BuildRisk.Lightning;
        foreach(var c in riskRules)if(c.Test.IsMatch(s))mask|=c.Key;
        return mask;
    }
}

readonly record struct FieldImpact(double Waves,double Flags,double Chests,bool Radius,bool Duplicate)
{
    internal static FieldImpact Of(Expedition e,FieldNote note){
        double waves=0,flags=0,chests=0;
        bool radius=false,duplicate=false;
        foreach(var f in note.Effects){
            double w=e.Farm.Effect(f);
            if(f.Kind==FieldKind.DuplicateRunic){duplicate=true;continue;}
            radius|=f.Kind==FieldKind.Radius;
            waves+=f.WaveWeight*w;flags+=f.FlagWeight(e.Map!.Regular)*w;chests+=f.ChestWeight*w;
            // Artifacts are separate from item quantity and recipe prices.
            double artifact=Math.Min(.1,f.Percent*.00065);
            if(f.Kind==FieldKind.Artifacts){waves+=artifact;flags+=artifact;}
            if(f.Kind==FieldKind.ChestArtifacts)chests+=artifact;
        }
        if((e.Farm.Risks&note.Risks)!=0){
            double penalty=.04*Math.Min(3,System.Numerics.BitOperations.PopCount((uint)(e.Farm.Risks&note.Risks)));
            waves-=penalty;flags-=penalty;
        }
        return new(waves,flags,chests,radius,duplicate);
    }
}
