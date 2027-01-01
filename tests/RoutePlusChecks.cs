namespace Kisiler;
static partial class FarmChecks
{
    static void RoutePlus()
    {
        var e=Fixture();
        var text="Monsters grant 100% increased Experience\n20% increased Quantity of Items Dropped by Monsters\n"+
            "40% increased Rarity of Items Found in Excavated Chests\nMonsters have 20% increased Effectiveness";
        var note=FieldNote.Parse(B,text);
        var fx=FieldImpact.Of(e,note);
        Check(note.Additional.Length==3&&Math.Abs(fx.Waves-.185)<1e-8&&Math.Abs(fx.Chests-.06)<1e-8,"Combined tooltip");
        Check((note with{Kind=FieldKind.ChestQuantity}).Additional.Length==0,"Manual edit reapplied OCR");
        Check((note with{Percent=50}).Additional.Length==3,"Primary percentage changed other types");
        Check(FieldImpact.Of(e,FieldNote.Parse(B,"25% increased Quantity of Artifacts found in Chests")) is {Waves:0,Chests:>0}
            &&FieldImpact.Of(e,FieldNote.Parse(B,"25% increased Quantity of Artifacts dropped by Monsters")) is {Waves:>0,Chests:0},"Artifact recipients");
        var warnings=FieldNote.Parse(B,"Monsters are Immune to Cold Damage\nLife cannot be Leeched from Monsters\n"+
            "Monsters Penetrate 30% Fire Resistance\nHits against Monsters cannot be Critical Hits");
        Check(warnings.Risks==(BuildRisk.Cold|BuildRisk.Leech|BuildRisk.Penetration|BuildRisk.NoCrit),"Build risk types");
        e.Fields=[warnings];
        e.Farm=new(){Mode=FarmMode.Safe,Risks=BuildRisk.Fire};
        Check(Replay(e)!=null,"Irrelevant risk blocked a route");
        e.Farm=e.Farm with{Risks=BuildRisk.Leech};
        Check(Replay(e)==null&&!DigPlanner.Build(e).Included.Contains(3),"Safe no-leech ignored");
        e.Farm=e.Farm with{AlwaysBlock=true,Mode=FarmMode.Currency};
        Check(Replay(e)==null,"Currency bypassed always-block");
        e.Farm=new();e.Fields=[new(new(644,499),FieldKind.Entrance,0,false,"")];
        var result=DigPlanner.Report(e,Replay(e));
        Check(result.Chests==0&&result.Entrances==2&&result.Value==3,"Confirmed marker double counted");
        e.Fields=[note];e.Bonuses=new(){RunicChance=30,TabletEffect=20,ExplicitMods=5,Chests=5,MinSlots=6};
        e.Farm=new(){Master=AtlasMaster.Jado,Translations=true,Pressure=true};
        Check(e.Bonuses.Pressure(e.Farm)==0&&Math.Abs(e.Bonuses.Extra(e.Farm)-.36)<1e-8&&
            Math.Abs(DigPlanner.Report(e,Replay(e)).TabletRolls-1.08)<1e-8,"Jado scope or extra rolls");
        e.DisableTransfer=true;
        Check(DigPlanner.Report(e,Replay(e)).TabletRolls==0,"Nothing still added tablet rolls");
        e.DisableTransfer=false;
        e.Farm=e.Farm with{Master=AtlasMaster.Doryani};
        Check(e.Bonuses.Pressure(e.Farm)==5&&Math.Abs(e.Bonuses.Extra(e.Farm)-.3)<1e-8&&e.AreaMonsterWeight>0,"Doryani scope");
        Check(e.Snapshot().Bonuses==e.Bonuses&&!(e.Bonuses with{TabletEffect=41}).Valid&&!(e.Bonuses with{MinSlots=4}).Valid,"Area validation");
        var saved=SavedSite.Capture(e,new());
        var restored=System.Text.Json.JsonSerializer.Deserialize<SavedSite>(System.Text.Json.JsonSerializer.Serialize(saved))!.Restore(Book.Seed);
        Check(restored.Session.Bonuses==e.Bonuses&&restored.Session.Fields[0].Additional.Length==3,"Site persistence");
        e=Fixture();
        var weak=new DigReading(1,[Pick("test","Cold",4,.4)]);
        StoneAction Advice(DigReading b,bool old=false)=>RuneAdvice.For(e,b,null,16,old).Action;
        Check(Advice(weak)==StoneAction.Check&&Advice(weak,true)==StoneAction.Check&&
            RuneAdvice.For(e,weak,null,16,false,100).Action==StoneAction.Check&&
            RuneAdvice.For(e,weak,null,16,false,0,(8,99m)).Action==StoneAction.Check&&
            RuneAdvice.For(e,weak,null,16,false,1,(3,1.4m)).Action==StoneAction.Keep&&
            RuneAdvice.For(e,weak,null,16,false,1,(3,1.5m)).Action==StoneAction.Reroll&&
            Advice(new(1,[Pick("test","Cold",3,16)]))==StoneAction.Keep&&
            Advice(new(1,[Pick("test","Cold",3,null)]))==StoneAction.Check&&
            Advice(new(1,[Pick("test","Cold",6)]))==StoneAction.Late,"Reroll guards");
        e.Bonuses=new(){MinSlots=6};Check(Advice(weak)==StoneAction.Check,"Below minimum roll");
        e.Bonuses=new();
        var manual=weak with{ClickedRow=1};
        Check(Advice(manual)==StoneAction.Keep,"Manual row received reroll");
        e.Readings[1]=new(1,[Pick("A","Power",3,.258),Pick("B","Cold",3,.51) with{Row=2}]);
        e.Readings[3]=new(3,[Pick("C",null,6,3)]);
        e.Readings[4]=new(4,[Pick("D",null,6,3)]);
        foreach(double quote in new[]{.50,.51}){
            e.Readings[1].Options[1]=e.Readings[1].Options[1] with{Chaos=quote};
            var plan=Replay(e);
            Check(plan.Decisions[0] is {Row:1,Supplies:"Power",SupplyWaves:12}&&
                RuneAdvice.For(e,e.Readings[1],plan.Decisions[0],16,false).Action==StoneAction.Early,"Power price cliff");
        }
        var paid=e.Readings[1].Options[0];
        e.Readings[1].Options[0]=paid with{Chaos=null};
        Check(Replay(e).Decisions[0] is {Price:null,Row:1,Supplies:"Power"},"Unpriced transfer discarded");
        e.Farm=e.Farm with{Mode=FarmMode.Currency};
        Check(Replay(e).Decisions[0].Row==2,"Unknown reward replaced a confirmed currency quote");
        e.Farm=e.Farm with{Mode=FarmMode.Grand};
        e.Readings[1].Options[1]=e.Readings[1].Options[1] with{DivineRate=.5};
        Check(Replay(e).Decisions[0].Row==2,"Unpriced rune overrode Divine protection");
        e.Readings[1].Options[0]=paid;
        Check(Replay(e).Decisions[0].Row==2,"Divine quote not protected");
        e.DisableTransfer=true;
        Check(Replay(e).Decisions[0].Row==2&&DigPlanner.Report(e,Replay(e)).Boosted==0,"Protected price with Nothing");
        e.Readings[1].ClickedRow=1;Check(Replay(e).Decisions[0].Row==1,"Lost manual override");
        Console.WriteLine("PASS price cliff, locked rewards, Liquid advice, risks, master/tablet, marker override, combined effects and per-site persistence");
    }
}
