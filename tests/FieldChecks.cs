namespace Kisiler;

static class FieldChecks
{
    internal static void Run()
    {
        static void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);}
        var at=new Point(570,500);
        var xp=FieldNote.Parse(at,"Monsters grant 200% increased Experience");
        var loot=FieldNote.Parse(at,"20% increased Quantity of Items Dropped by Monsters");
        var chest=FieldNote.Parse(at,"40% increased Rarity of Items Found in Excavated Chests");
        Check(xp is {Kind:FieldKind.Experience,Percent:200,MonsterWeight:>0,ChestWeight:0}&&loot is
            {Kind:FieldKind.MonsterQuantity,Percent:20,MonsterWeight:>0,ChestWeight:0}&&chest is
            {Kind:FieldKind.ChestRarity,Percent:40,ChestWeight:>0,MonsterWeight:0},"Scope");
        Check(FieldNote.Parse(at,"100% of Damage as extra Fire Damage. increased Experience").Percent==0,"Risk counted as XP");
        var pack=FieldNote.Parse(at,"Monsters are Immune to Fire Damage\n20% increased Pack size");
        var rare=FieldNote.Parse(at,"50% increased number of Rare Monsters");
        var magic=FieldNote.Parse(at,"50% increased number of Magic Monsters");
        var twice=FieldNote.Parse(at,"Runic Monsters are Duplicated");
        var effectiveness=FieldNote.Parse(at,"Monsters have 20% increased Effectiveness");
        var both=FieldNote.Parse(at,"50% increased number of Rare Monsters\n50% increased number of Magic Monsters");
        Check(effectiveness is {Kind:FieldKind.Effectiveness,Percent:20,ChestWeight:0}&&both is
            {Kind:FieldKind.RareAndMagic,Percent:50}&&Math.Abs(both.MonsterWeight-rare.MonsterWeight-magic.MonsterWeight)<1e-8&&
            FieldNote.Parse(at,"20% increased Effectiveness of Flasks").Kind==FieldKind.Other,"Effect scope");
        Check(pack.Kind==FieldKind.PackSize&&rare.Kind==FieldKind.RareCount&&magic.Kind==FieldKind.MagicCount&&
            twice is {Kind:FieldKind.DuplicateRunic,Percent:0,NeedsPercent:false},"Group modifier scope");
        foreach(var element in new[]{"Physical","Fire","Lightning","Cold","Chaos"})
            Check(FieldNote.Danger($"Monsters are Immune to\n{element} Damage").Contains("Risk"),"Undetected immunity");
        Check(FieldNote.Danger("Monsters are not immune to Fire Damage")==""&&
            FieldNote.Parse(at,"25% reduced Detonation Radius").Kind==FieldKind.Other,"Inverted tooltip");
        Check(FieldNote.Parse(at,"50% increased Quantity of Expedition Logbooks dropped by Runic Monsters") is
            {Kind:FieldKind.Logbooks,MonsterWeight:>0,ChestWeight:0},"Runic Logbooks");
        var start=new Marker(Landmark.Detonator,new(500,500));
        var left=new Marker(Landmark.Remnant,new(430,500));var right=new Marker(Landmark.Remnant,at);
        var pick=new RecipePick(new(new(45,120,455,41),"",1,false,1,Recipe:true),1,"Test",6,null,1);
        Expedition Make(params Marker[] others)=>Expedition.Restore(new([start,left,right,..others],1,1920),
            [left,right],1,[],[],1,[new(1,[pick with{Chaos=1.05}]),new(2,[pick])],null);
        var e=Make();
        Check(DigPlanner.Build(e).Included is [1],"Baseline");
        var note=FieldNote.Parse(at,"Recipe goal");
        e.Fields=[note];Check(DigPlanner.Build(e).Included is [1],"Passive note");
        e.Fields=[note with{Prefer=true}];Check(DigPlanner.Build(e).Included is [2],"Priority");
        e.Fields=[xp];e.Plan=DigPlanner.Build(e.Snapshot());
        Check(e.Plan.Included is [2]&&e.Plan.Value==1&&xp.Summary(e).Contains("6"),"XP should favour the right pack, not increase its price");
        foreach(var effect in new[]{pack,rare,magic,twice,both,effectiveness}){
            e.Fields=[effect];e.Plan=DigPlanner.Build(e.Snapshot());
            Check(e.Plan.Included is [2]&&e.Plan.Value==1&&e.Plan.Waves==6&&effect.ChestWeight==0,"Group bonus changed a price or wave count");
        }
        Check(pack.Summary(e).Contains("Risk")&&pack.Summary(e).Contains("6"),"Coverage hid immunity");
        e.Fields=[chest];
        Check(DigPlanner.Build(e).Included is [1],"Chest bonus applied to monsters");
        var leftLoot=new Marker(Landmark.Currency,left.P);var rightLoot=new Marker(Landmark.Currency,right.P);
        var compare=Make(leftLoot,rightLoot);
        compare.Fields=[chest];
        Check(DigPlanner.Build(compare).Included is [2],"Same blast chest");
        var cave=Make(new Marker(Landmark.Light,at));
        Check(DigPlanner.Build(cave).Included is [2],"Entrance skipped");
        cave.Fields=[xp with{Avoid=true}];
        Check(DigPlanner.Build(cave).Included is [1]&&DigPlanner.Evaluate(cave,[at],[],[])==null,"Dangerous point");
        var saved=SavedSite.Capture(cave,new());
        var copy=System.Text.Json.JsonSerializer.Deserialize<SavedSite>(System.Text.Json.JsonSerializer.Serialize(saved))!.Restore(Book.Seed);
        Check(copy.Session.Fields.Single()==cave.Fields.Single(),"Effects lost on reopen");
        var log=FieldNote.Parse(new(566,500),"50% increased Quantity of Expedition Logbooks dropped by Runic Monsters");
        var flag=new FieldNote(at,FieldKind.RunicFlag,0,false,"");
        Check(!flag.NeedsPercent&&log.WaveWeight==0&&log.FlagWeight(true)>0&&log.FlagWeight(false)==0,"Flag scope");
        foreach(bool regular in new[]{false,true}){
            var run=Expedition.Restore(e.Map! with{Regular=regular},[left,right],1,[],[],1,[..e.Readings.Values],null);
            run.Fields=[log];
            Check(DigPlanner.Build(run).Included is [1],"Logbook bonus applied to a recipe");
            run.Fields=[log,flag,flag with{At=left.P}];
            var route=run.Plan=DigPlanner.Build(run);
            Check(route.Included.SequenceEqual(regular?[2]:[1])&&route.Waves==6&&
                route.Value==(regular?1:1.05),"Logbook bonus outside normal flags or incorrect estimate");
            run.Fields=[flag with{Avoid=true}];
            Check(DigPlanner.Build(run).Included is [1],"Ignored flag exclusion");
            run.Readings[2]=new(2,[pick with{Waves=0,Chaos=1}]);
            run.Readings[1]=new(1,[pick with{Waves=0,Chaos=1.04}]);
            run.Fields=[xp];
            Check(DigPlanner.Build(run).Included is [1],"Unknown recipe earned a fictitious wave");
        }
        Console.WriteLine("PASS scoped Logbooks, confirmed flags, combined monster counts, effectiveness and missing waves");
    }
}
