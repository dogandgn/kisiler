namespace Kisiler;

static partial class FarmChecks
{
    static void CompleteMechanics(string folder){
        FinalMechanics();
        var mixed=FieldNote.Parse(A,"Monsters are immune to Fire, Cold and Lightning Damage\nMonsters have +30% chance to Coalesce Corruption\nMonsters spawn with an additional 15% of Life missing\nRunic Monsters drop other Items instead of Jewellery\nItems dropped by Monsters have 10% chance to be Corrupted\n20% increased Pack size");
        Check(mixed.Risks==(BuildRisk.Fire|BuildRisk.Lightning|BuildRisk.Cold)&&mixed.Effects.Select(t=>t.Kind).ToHashSet().SetEquals(
            [FieldKind.Coalesce,FieldKind.Corrupt,FieldKind.MissingLife,FieldKind.NoJewellery,FieldKind.PackSize]),"Mixed effects and multiple immunities");
        Check(FieldNote.Parse(A,"Runic Monsters drop other Items instead of Weapons").Kind==FieldKind.NoWeapons&&
            FieldNote.Parse(A,"Runic Monsters drop other Items instead of Armour").Kind==FieldKind.NoArmour,"Equipment conversion");
        var hilda=new FarmProfile{Master=AtlasMaster.Hilda,Breeding=true,Inscriptions=true,Pressure=true,Translations=true};
        var site=new SiteBonuses{TabletTypes=3,TabletRare=25,ExplicitMods=5,RunicChance=25,TabletEffect=30};
        Check(site.Factor(hilda)==1.24&&site.Pressure(hilda)==0&&site.RareBonus(hilda)==46&&site.RareModifiers(hilda)==25&&
            site.Extra(hilda)==.31,"Hilda arithmetic");
        var finished=site with{AdjustedTablets=true};
        Check(finished.RareBonus(hilda)==40&&finished.Extra(hilda with{Master=AtlasMaster.Jado})==.25&&
            site.RareBonus(hilda with{Master=AtlasMaster.Doryani})==25&&!(site with{TabletTypes=13}).Valid,"Master double counting");
        var odds=DigPlanner.ExtraRunes.Empty.Add(5,1);
        Check(odds.WithPower(0)==0&&odds.Add(5,1).WithPower(0)==.5&&
            DigPlanner.ExtraRunes.Empty.Add(1,.4).Add(4,.5).WithPower(0)==.2,"Correlated rune draws");
        var e=Fixture();
        e.Bonuses=new(){WaveValue=.2m,FlagValue=2m,WaystoneValue=3m,UniqueValue=4m,ChestValue=1m,RunicChance=30};
        var p=Replay(e);
        var report=DigPlanner.Report(e,p);
        Check(report.TotalEstimate==report.Waves*.2+2&&p.Value==3&&report.Flags==1&&report.UnpricedMarks==2&&
            e.Bonuses.Estimate(Landmark.Waystone)==3&&e.Bonuses.Estimate(Landmark.Unique)==4,"Price polluted by estimate");
        e.Fields=[new(B,FieldKind.WaystoneChest,0,false,""),new(C,FieldKind.UniqueChest,0,false,"")];
        var chests=DigPlanner.Report(e,Replay(e));
        Check(chests.LootEstimate==7&&chests.Chests==3&&chests.Counts[Landmark.Unique]==1,"Split estimates");
        var league=Book.Seed.League;
        LootEntry[] obs=[new(league,false,"average",2,4,4),new(league,false,"average",2,0,4),
            new(league,false,"average",1,35,5),new("other",false,"average",1,51,4),new(league,true,"waves",2,100)];
        var sample=LootEntry.Average(obs.Take(2));
        Check(sample==(4,1m)&&!(obs[0] with{Count=0}).Valid&&!(obs[0] with{Key="unknown"}).Valid,"Weights and validation");
        string path=Path.Combine(folder,"observations.json");
        var farm=hilda with{Observations=obs,SlotHistory=true,KnownRunesOnly=true};
        Check(farm.Save(path)&&FarmProfile.Load(path,out var bad) is {Observations:{} entries,KnownRunesOnly:true,SlotHistory:true}&&
            entries.SequenceEqual(obs)&&!bad,"History persistence");
        var market=Book.Seed with{AsOf=DateTimeOffset.UtcNow,Chaos=20};
        var weak=new DigReading(1,[Pick("Low","Cold",3,.4)]);
        e.Bonuses=new(){LiquidCost=.8m,RollAverage=5m};
        e.Farm=farm;
        Check(RuneAdvice.For(e,weak,null,market) is {Action:StoneAction.Keep,Reason:var why}&&why.Contains("n=4"),"Liquid matched wrong league or slots");
        e.Farm=e.Farm with{SlotHistory=false};
        Check(RuneAdvice.For(e,weak,null,market).Action==StoneAction.Reroll,"Manual average ignored");
        e=RouteCase(5,A,B,new Point(630,540),new Point(760,500));
        e.Bonuses=new(){LiquidCost=.2m,RollAverage=2m};
        e.Readings[3]=new(3,[Pick("Low","Cold",3,.2)]);
        e.Readings[4]=new(4,[Pick("Low","Cold",4,.2)]);
        e.Plan=DigPlanner.Evaluate(e,[A,B],[],[])!;
        StoneAction Hint(int index,bool exclude=false)=>RuneAdvice.For(e,e.Readings[index],e.Plan!.Decisions[index-1],market,exclude).Action;
        Check(Hint(3)==StoneAction.Reroll&&Hint(3,true)==StoneAction.Skip&&Hint(4)==StoneAction.Skip,"Off-path reach or exclusion");
        e.Bonuses=e.Bonuses with{MinSlots=5};
        Check(Hint(4)==StoneAction.Reroll,"Guaranteed minimum outside path");
        e.Fields=[new(e.Stones[3].P,FieldKind.Other,0,true,"")];
        Check(Hint(4)==StoneAction.Skip,"Blocked reroll target");
        e.Fields=[];e.Bonuses=e.Bonuses with{MinSlots=0};
        e.Readings[1]=new(1,[Pick("Power source","Power",3,.2)]);
        e.Readings[2]=new(2,[Pick("Same","Power",3,.2)]);
        e.Plan=DigPlanner.Evaluate(e,[A,B],[],[])!;
        Check(Hint(1)==StoneAction.Early&&Hint(2)==StoneAction.Reroll,"Duplicate Power treated as a separate source");
        e.Readings[2].ClickedRow=1;
        Check(Hint(2)==StoneAction.Keep,"Manual reroll lock");
        Console.WriteLine("PASS Liquid near-path vs distant, minimum slots, forced skip, blocked pin, duplicate Power and manual row");
        e=RouteCase(3,new Point(710,500));
        e.Fields=[new(new(570,520),FieldKind.BlockedGround,45,false,""),new(new(640,480),FieldKind.BlockedGround,45,false,"")];
        var turn=DigPlanner.Build(e,new([1],[],false));
        Check(turn.Steps.Length==3&&turn.Included is [1]&&turn.Steps[0].Center.Y<500&&turn.Steps[1].Center.Y>500&&
            turn.Steps.All(t=>e.CanPlace(t.Center)),"S-turn blocked "+string.Join(" ",turn.Steps.Select(t=>t.Center)));
        e=RouteCase(5,A,B,C);
        var longPlan=DigPlanner.Evaluate(e,[A,new(630,477),C,B],[],[])!;
        var improved=DigPlanner.Reorder(e,longPlan);
        Check(improved.Steps.Length==3&&improved.Steps.Select(s=>s.Center).SequenceEqual([A,B,C])&&
            improved.Value==longPlan.Value&&improved.Waves==longPlan.Waves,"Whole-route order failed");
        e=Fixture();e.Plan=Replay(e);
        var after=e.Map! with{Remaining=2,Marks=[..e.Map!.Marks,new(Landmark.Bomb,new(535,500))]};
        Check(e.Track(after)&&e.Proposed[0]==A&&e.Snapshot().Proposed[0]==A,"Prediction before replan");
        var trail=DigPlanner.Report(e,DigPlanner.Build(e));
        Check(trail.Measured==1&&trail.Shifted.SequenceEqual([1])&&trail.MaxOffset==30&&trail.Changes.Single().Contains("R2"),"Coverage delta");
        var saved=SavedSite.Capture(e,new());
        var restored=System.Text.Json.JsonSerializer.Deserialize<SavedSite>(System.Text.Json.JsonSerializer.Serialize(saved))!.Restore(Book.Seed).Session;
        Check(restored.Proposed[0]==A&&e.Track(e.Map!)&&e.Proposed.Count==0,"Undo or persisted marker comparison");
        Console.WriteLine("PASS master scope, extra rune joint odds, loot weights, per-slot Liquid, mixed effects, S-turn, reordering, placement deltas and undo");
    }

    static void FinalMechanics(){
        var t=new SiteBonuses{TwinsChance=120,TabletEffect=25,TabletTypes=2};
        var j=new FarmProfile{Master=AtlasMaster.Jado,Translations=true};
        var h=new FarmProfile{Master=AtlasMaster.Hilda,Inscriptions=true};
        Check(t.Valid&&!(t with{TwinsChance=1000}).Valid&&t.Twins(j)==1.5&&t.Twins(h)==1.392&&
            (t with{AdjustedTablets=true}).Twins(j)==1.2&&t.Extra(j)==0,"Twins surpassing/masters");
        var site=Fixture();
        site.Bonuses=new(){TwinsChance=40};
        var partial=site.AreaMonsterWeight;
        Check(partial>0&&site.DuplicateGain>0&&site.Bonuses.RunicChance==0,"Twins chance missing");
        site.AreaDuplicates=true;
        Check(site.DuplicateGain==0&&Math.Abs(site.AreaMonsterWeight-2.5*partial)<1e-7,"Area duplicate counted twice");
        site.Bonuses=new(){TwinsChance=120};
        Check(Math.Abs(site.AreaMonsterWeight-3*partial)<1e-7&&site.DuplicateGain==0,"Twins capped at 100%");
        var saved=SavedSite.Capture(site,new());
        Check(saved.Restore(Book.Seed).Session.Bonuses.TwinsChance==120,"Lost Twins on resume");
        var bound=new DigPlanner.ExtraRunes.Bounds().Add(5,4,.5).Add(4,4,.5);
        Check(bound.Low==.5&&bound.High==.75&&bound.Add(1,4,1)==bound&&FarmProfile.Default.KnownRunesOnly,
            "Conservative extra-rune bounds");
        var orders=new HashSet<string>();
        Point[] ring=[new(520,485),new(535,485),new(550,485),new(550,510),new(535,510),new(520,510)];
        DigPlanner.ExploreOrders(Start,ring,6,p=>orders.Add(string.Join("|",p)),()=>orders.Count,720);
        Check(orders.Count==720,"Six-stop order search "+orders.Count);
        var seen=new HashSet<Point>();
        int count=0;
        DigPlanner.ExploreOrders(Start,[..ring,new(510,500)],7,p=>{seen.Add(p[0]);count++;},()=>count,192);
        Check(count>48&&count<=192&&seen.Count==7,"Long chain search starved some entries");
        var e=RouteCase(1,A);
        // The sole reachable reward comes after 260 irrelevant pins. It must
        // neither disappear nor alias a low bit, including during refinement.
        var more=Enumerable.Range(0,260).Select(i=>new Marker(Landmark.Currency,new(950+i,750)));
        var dense=e.Map! with{Marks=[..e.Map.Marks,..more,new(Landmark.Light,new(603,500))]};
        e=Expedition.Restore(dense,e.Stones,1,[],[],1,e.Readings.Values,null);
        var first=DigPlanner.Evaluate(e,[A],[],[])!;
        var result=DigPlanner.RefineRoute(e,first,null);
        Check(result.Steps[0].Extras.Contains(Landmark.Light)&&result.Included is [1],"High marker not refined");
        var chosen=DigPlanner.Build(e);
        Check(chosen.Steps.Length==1&&chosen.Included is [1]&&chosen.Steps[0].Extras is [Landmark.Light],"High marker missing or aliased");
        Console.WriteLine("PASS Twins, forecast bounds, all 720 short orders, 7 starts, dense route with 261 loot pins");
    }

    static void HistoryScreens(Dashboard app,ExpeditionWindow w,Action<Form,string> capture){
        using var form=new FarmSettings(w,app,552,444);
        var prior=app.Profile;
        Exercise(form,()=>{
            Find<ComboBox>(form,"master").SelectedIndex=(int)AtlasMaster.Hilda;
            Find<CheckBox>(form,"inscriptions").Checked=true;
            Find<CheckBox>(form,"breeding").Checked=true;
            Find<CheckBox>(form,"known").Checked=true;
            Find<CheckBox>(form,"breeding").Focus();
            capture(form,"hilda");
            Find<Button>(form,"tabletTop").PerformClick();
            var types=Find<NumericUpDown>(form,"types");types.Value=3;
            var adjusted=Find<CheckBox>(form,"adjusted");
            Check(types.Enabled,"Hilda type count disabled");
            adjusted.Checked=true;
            Check(!types.Enabled&&form.ReadArea()!.Factor(form.Read())==1,"Adjusted Hilda stacked");
            adjusted.Checked=false;
            Find<Button>(form,"lootTop").PerformClick();
            Find<Button>(form,"sampleJump").PerformClick();
            Check(Find<ComboBox>(form,"sampleKind").Focused,"History shortcut");
            var count=Find<NumericUpDown>(form,"sampleCount");var total=Find<NumericUpDown>(form,"sampleTotal");
            var category=Find<ComboBox>(form,"sampleKind");
            var add=Find<Button>(form,"sampleAdd");var use=Find<Button>(form,"sampleUse");
            var undo=Find<Button>(form,"sampleUndo");
            Check(!use.Enabled&&!undo.Enabled,"History not empty");
            for(int i=0;i<7;i++)Key(form,Keys.PageDown);
            capture(form,"history-empty");
            count.Value=0;add.PerformClick();
            Check(!use.Enabled&&form.Read().Observations==null,"Stored empty batch");capture(form,"history-error");
            count.Value=3;total.Value=6;add.PerformClick();count.Value=1;total.Value=0;add.PerformClick();
            Check(form.ReadArea()!.WaveValue==1.5m,"Wrong weighted average on form");
            undo.PerformClick();Check(form.ReadArea()!.WaveValue==2,"Undo mean");
            Find<NumericUpDown>(form,"waves").Value=9;use.PerformClick();
            Check(form.ReadArea()!.WaveValue==2,"Apply historical mean");
            category.SelectedIndex=category.Items.Count-1;
            Find<ComboBox>(form,"sampleSlots").SelectedIndex=3;count.Value=4;total.Value=3;add.PerformClick();
            Check(form.Read() is {KnownRunesOnly:true,Inscriptions:true,Breeding:true,SlotHistory:true,Observations:[_,{Slots:4}]}&&
                form.ReadArea()!.RollAverage==0,"Slot-specific average changed general roll");
            capture(form,"history-filled");Key(form,Keys.Escape);
        });
        Check(app.Profile==prior&&app.dig.Bonuses==new SiteBonuses(),"Cancelled history changed live data");
        using(var save=new FarmSettings(w,app)){
            Check(Exercise(save,()=>{
                Find<Button>(save,"lootTop").PerformClick();
                Find<NumericUpDown>(save,"sampleCount").Value=3;Find<NumericUpDown>(save,"sampleTotal").Value=6;
                Find<Button>(save,"sampleAdd").PerformClick();
                Find<Button>(save,"save").PerformClick();
            })==DialogResult.OK,"History not saved");
            Wait(app);
            Check(FarmProfile.Load(app.ProfilePath,out bool error) is {Observations:[{Count:3,Total:6}]}&&!error&&
                app.dig.Bonuses.WaveValue==2,"Saved history or applied estimates missing");
        }
        app.dig=Fixture(true);app.dig.Farm=app.Profile;
        using(var other=new FarmSettings(w,app)){
            Exercise(other,()=>{
                Find<Button>(other,"lootTop").PerformClick();
                Check(!Find<Button>(other,"sampleUse").Enabled&&other.ReadArea()!.WaveValue==0,"Grand history in Normal");
                Key(other,Keys.Escape);
            });
        }
        app.Profile=prior;
        var moved=Fixture();moved.Plan=Replay(moved);
        Check(moved.Track(moved.Map! with{Remaining=2,Marks=[..moved.Map!.Marks,new(Landmark.Bomb,new(535,500))]}),"Offset comparison");
        using(var review=new RouteComparison(w,moved,DigPlanner.Build(moved),null)){
            Exercise(review,()=>{Find<Button>(review,"limits").PerformClick();capture(review,"offsets");Key(review,Keys.Escape);});
        }
        Console.WriteLine("PASS keyboard + history empty, invalid, calibrated, undo, apply, slot isolation, cancel");
    }
}
