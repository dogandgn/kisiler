namespace Kisiler;

// IDs and connections from RePoE passive_skill_trees/Atlas.json (Expedition).
// Index is the saved bit position. Coordinates are in the player's 780x700 tree crop.
internal static class AtlasTree
{
    internal sealed record Node(int Id,int Parent,int X,int Y,int BendX,int BendY,string Name="Logbook Chance",
        int Example=0,params string[] Options)
    {
        internal int Radius=>Example>0?33:Name=="Logbook Chance"?12:22;
        internal Point Center=>new(X,Y);
    }
    internal static readonly Point Root=new(390,418);
    internal static readonly Node[] Nodes=[
        new(9360,-1,310,464,355,458),new(33248,0,156,367,211,473,"Feeling Lucky?"),
        new(62418,-1,300,394,342,427),new(11295,2,252,305,263,364,"The Quest Continues"),
        new(45535,3,270,211,249,259),new(42673,4,344,122,291,158,"Double or Nothing",3,"Double","Nothing","Default"),
        new(22997,5,420,82,379,65),new(379,6,464,160,474,94,"Cultivate the Sea",3,"Water","Mountain","Grass","Forest","Swamp","Desert"),
        new(18339,-1,366,329,357,381),new(16035,8,521,235,415,246,"Buried Ambition"),
        new(53148,-1,455,353,411,375),new(52933,10,556,350,509,329,"Steady Development",1,"Remnants","Explosives"),
        new(63183,11,631,434,605,381),new(11918,12,667,530,656,479,"Sown Seeds"),
        new(9419,13,639,617,695,589),new(41292,14,561,580,590,638,"Face the Past"),
        new(37138,-1,479,442,436,410),new(182,16,459,623,508,525,"Strategic Advantage",2,"Speed","Impact"),
        new(18733,-1,413,507,423,457),new(12090,18,334,579,383,562,"Expanding Territory",1,"Remnants","Expeditions"),
        new(17995,19,225,619,288,616),new(2098,20,127,604,177,624,"Gaining Traction"),
        new(5892,21,73,531,74,584),new(51877,22,166,499,89,460,"Calculated Investment",3,"Power","Experience","Quantity")
    ];
    internal const uint All=(1u<<24)-1;
    internal static bool Has(uint mask,int i)=>i>=0&&(mask&(1u<<i))!=0;
    internal static uint PathTo(int i){
        uint path=0;
        for(;i>=0;i=Nodes[i].Parent)path|=1u<<i;
        return path;
    }
    internal static uint Descendants(int i){
        uint result=0;
        for(int j=i;j<Nodes.Length;j++)if(Has(PathTo(j),i))result|=1u<<j;
        return result;
    }
    internal static int Option(FarmProfile f,int i)=>!Has(f.TreeMask,i)?0:Nodes[i].Id switch{
        42673=>f.Transfer switch{Propagation.Double=>1,Propagation.Nothing=>2,Propagation.Default=>3,_=>0},379=>(int)f.Biome,52933=>(int)f.Development,
        182=>(int)f.Strategy,12090=>(int)f.Territory,51877=>(int)f.Investment,_=>0
    };
    static FarmProfile Project(FarmProfile f,uint mask)=>f with{
        TreeMask=mask,LogbookNodes=Enumerable.Range(0,Nodes.Length).Count(i=>Has(mask,i)&&Nodes[i].Radius==12),
        Lucky=Has(mask,1),Quest=Has(mask,3),Sentries=Has(mask,9),Seeds=Has(mask,13),Tomb=Has(mask,15),Traction=Has(mask,21),
        Transfer=Has(mask,TransferNode)?f.Transfer:Propagation.Default,Biome=Has(mask,7)?f.Biome:OceanBiome.None,
        BiomeAdept=Has(mask,7)&&f.BiomeAdept,Development=Has(mask,11)?f.Development:Development.None,
        Strategy=Has(mask,17)?f.Strategy:Strategy.None,Territory=Has(mask,19)?f.Territory:Territory.None,
        Investment=Has(mask,23)?f.Investment:Investment.None
    };
    internal static bool Consistent(FarmProfile f){
        if(f.TreeMask>All||Project(f,f.TreeMask)!=f)return false;
        for(int i=0;i<Nodes.Length;i++)if(Has(f.TreeMask,i)){
            if((PathTo(i)&~f.TreeMask)!=0)return false;
            if(Nodes[i].Example>0&&(Option(f,i)<1||Option(f,i)>Nodes[i].Options.Length))return false;
        }
        return true;
    }
    internal static int RequiredChoice(FarmProfile f,int target){
        int result=target;
        for(int i=Nodes[target].Parent;i>=0;i=Nodes[i].Parent)
            if(Nodes[i].Example>0&&!Has(f.TreeMask,i))result=i;
        return result;
    }
    internal static FarmProfile Allocate(FarmProfile f,int i,int option=0){
        if(RequiredChoice(f,i)!=i||option<0||option>Nodes[i].Options.Length||(Nodes[i].Example>0&&option==0))
            throw new ArgumentException("Choose a valid passive option first.");
        var updated=Nodes[i].Id switch{
            42673=>f with{Transfer=option switch{1=>Propagation.Double,2=>Propagation.Nothing,3=>Propagation.Default,
                _=>throw new ArgumentOutOfRangeException(nameof(option))}},
            379=>f with{Biome=(OceanBiome)option,BiomeAdept=f.BiomeAdept&&(int)f.Biome==option},
            52933=>f with{Development=(Development)option},182=>f with{Strategy=(Strategy)option},
            12090=>f with{Territory=(Territory)option},51877=>f with{Investment=(Investment)option},_=>f
        };
        return Project(updated,f.TreeMask|PathTo(i));
    }
    internal static FarmProfile Remove(FarmProfile f,int i)=>Project(f,f.TreeMask&~Descendants(i));
    internal static FarmProfile Clear(FarmProfile f)=>Project(f,0);
    internal static FarmProfile Example(FarmProfile f){
        for(int i=0;i<Nodes.Length;i++)f=Allocate(f,i,Nodes[i].Example);
        return f;
    }
    // Game text is kept in English even when the planner itself is in Turkish.
    // An unallocated node and choice 3 both propagate one modifier, but only
    // the latter spends an Atlas point. Never infer allocation from Transfer.
    internal const int TransferNode=5;
    internal static string Caption(int i,int choice){
        var node=Nodes[i];
        return choice>0?$"{node.Name}: {node.Options[choice-1]}":node.Name;
    }
    internal static string TransferLabel(FarmProfile f)=>Option(f,TransferNode) switch{
        0=>"Not allocated",int n=>Nodes[TransferNode].Options[n-1]
    };
    internal static string Description(int i,int choice=0)=>Nodes[i].Id switch{
        33248=>"Farrow now sells Liquid Verisium in exchange for Verisium",
        11295=>"Grand Expeditions may have up to 3 Modifiers\nGrand Expeditions have +1 Area Level",
        16035=>"Expeditions may now contain Verisium Sentries",
        11918=>"Runic Monsters have 50% increased chance to drop Expedition Logbooks per Runic Modifier",
        41292=>"The Tomb of the Fallen Knight can be found in Expeditions",
        2098=>"Verisium Remnants have 50% increased Monster Rarity per Remnant Completed in Area",
        42673=>choice switch{
            1=>"25% chance to add an additional Runic Modifier",
            2=>"Will not add Runic Modifiers",
            3=>"Adds a single Runic Modifier (no change)",
            _=>"Adjust how Verisium Remnants within Expeditions and Grand Expeditions add Runic Modifiers to future Remnants"},
        379=>choice==0?"Ocean and Island Areas are also considered to be another Biome":Nodes[i].Options[choice-1],
        52933=>choice switch{
            1=>"Add 1 Verisium Remnant to Expeditions",
            2=>"Add 1 Explosive to Expeditions",
            _=>"Add an Explosive or Verisium Remnant to Expeditions"},
        182=>choice switch{
            1=>"Explosives only wait for 50% of Monsters to be slain before continuing",
            2=>"Runic Monsters spawn with an additional 20% of Life missing",
            _=>"Improve Explosives used within Expeditions and Grand Expeditions"},
        12090=>choice switch{
            1=>"10% chance for an additional Verisium Remnant Encounter",
            2=>"25% increased chance of Expedition Encounters",
            _=>"Select additional Verisium Remnant or Expedition chance"},
        51877=>choice switch{
            1=>"25% chance Verisium Remnants count as affected by a Power Rune",
            2=>"5% increased Experience from Monsters per Runic Modifier",
            3=>"1% increased Quantity of Items dropped by Monsters per Runic Modifier",
            _=>"Select an additional bonus for Runic Modifiers"},
        _=>"5% increased Quantity of Expedition Logbooks dropped by Runic Monsters"
    };

    internal static bool Matches(int i,string query){
        var n=Nodes[i];
        // Keep familiar Turkish search terms usable in the English tree.
        string aliases=n.Id switch{
            33248=>"sıvı verisium",11295=>"seviye özellik",16035=>"nöbetçi",11918=>"runik canavar şansı",
            41292=>"mezar",2098=>"nadirlik",42673=>"aktarım rün aktarımı ek rün tek rün aktarım kapalı",
            379=>"biyom okyanus ada",52933=>"patlayıcı taş",182=>"can hız patlama",
            12090=>"karşılaşma",51877=>"eşya miktarı deneyim tecrübe güç",_=>"miktar runik canavar"
        };
        bool Contains(string s)=>s.Contains(query,StringComparison.OrdinalIgnoreCase)||
            s.Contains(query,StringComparison.CurrentCultureIgnoreCase);
        return Contains(n.Name)||Contains(Description(i))||Contains(aliases)||
            Enumerable.Range(1,n.Options.Length).Any(j=>Contains(Caption(i,j))||Contains(Description(i,j)));
    }
}
