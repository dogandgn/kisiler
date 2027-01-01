namespace Kisiler;
static partial class FarmChecks
{
    static void GuideMechanics(){
        var e=Fixture();
        var risk=FieldNote.Parse(A,"Monsters always Critical Hits\nCannot Leech Life\nFire Resistance Penetration\nChance to Avoid All Damage");
        Check(risk.Risks==(BuildRisk.Critical|BuildRisk.Leech|BuildRisk.Penetration|BuildRisk.Avoid),"Short risk labels");
        Check(FieldNote.Parse(A,"Monsters are not immune to Fire Damage. No fire damage immunity. 0% chance to avoid all damage").Risks==0,"Inverted risk");
        Check(FieldNote.Parse(A,"Monsters always deal CRITICAL\nHITS. Can't leech Mana. Cold Damage Immunity").Risks==
            (BuildRisk.Cold|BuildRisk.Critical|BuildRisk.Leech),"Case and line break");
        var many=FieldNote.Parse(A,"25% increased number of Rare and Magic Monsters, 24% increased Monster Effectiveness, "+
            "Runic Monsters are Duplicated\n12% increased Quantity of Artifacts found in Excavated Chests\n50% increased Experience");
        Check(many.Effects.Select(x=>x.Kind).ToHashSet().SetEquals([FieldKind.DuplicateRunic,FieldKind.RareAndMagic,FieldKind.Effectiveness,
            FieldKind.ChestArtifacts,FieldKind.Experience])&&FieldImpact.Of(e,many) is {Waves:>0,Chests:>0,Duplicate:true},"Mixed rewards");
        var pool=DigPlanner.ExtraRunes.Empty.Add(3,.5).Add(3,.5);
        Check(pool.Count(0)==.875&&pool.Count(1)==.4375&&pool.Count(3)==0,"Duplicate odds");
        Check(DigPlanner.ExtraRunes.Pool(Pick("unknown","Power",4))==0,"Guessed extra rolls");
        e.Bonuses=new(){RunicChance=95,TabletEffect=25,TabletRare=20,TabletEffectiveness=5,TabletTier=10,
            RareCount=25,MagicCount=12,ItemQuantity=3,ItemRarity=7,MonsterTier=9,CurrencyValue=1.2m,EntranceValue=2.345m};
        e.Farm=new(){Transfer=Propagation.Double,Master=AtlasMaster.Jado,Translations=true};
        Check(e.Bonuses.Extra(e.Farm)==.75&&e.AreaMonsterWeight>e.Bonuses.Monster(FarmProfile.Default)&&e.AreaChestWeight>0,"Rate cap or Jado");
        var report=DigPlanner.Report(e,Replay(e));
        Check(report.Stops.Count==3&&report.Stops[0].Contains("R1 · R2")&&report.Stops[1].Contains("Currency")&&report.Stops[2].Contains("R4"),"Charge summary");
        Check(Math.Abs(report.LootEstimate-3.545)<1e-7&&report.Value==3&&report.UnpricedMarks==0&&report.UsefulRolls<report.PotentialRolls,"Loot or price changed");
        var left=new Marker(Landmark.Remnant,new(430,500));
        var right=new Marker(Landmark.Remnant,new(570,500));
        var chest=new Marker(Landmark.Currency,right.P);
        var fork=Expedition.Restore(new([new(Landmark.Detonator,Start),left,right,chest],1,1920),
            [left,right],1,[],[],1,[new(1,[Pick("L",null,3,2)]),new(2,[Pick("R",null,3,1)])],null);
        Check(DigPlanner.Build(fork).Included is [1],"Unpriced mark outweighed higher recipe");
        fork.Bonuses=new(){CurrencyValue=2};
        Check(DigPlanner.Build(fork) is {Included:[2],Value:1},"Custom target estimate had no effect or altered recipe quote");
        var state=SavedSite.Capture(e,new());
        var loaded=System.Text.Json.JsonSerializer.Deserialize<SavedSite>(System.Text.Json.JsonSerializer.Serialize(state))!.Restore(Book.Seed);
        Check(loaded.Session.Bonuses==e.Bonuses&&!(e.Bonuses with{RareCount=1000}).Valid&&!(e.Bonuses with{ChestValue=-1}).Valid,"Area save");
        var data=Book.Seed with{AsOf=DateTimeOffset.UtcNow,Chaos=20,Items=new(){["Verisium/liquid-verisium"]=new("Liquid Verisium",.05)}};
        var weak=new DigReading(1,[Pick("Low","Cold",3,.4)]);
        e.Bonuses=new(){RollAverage=1.30m};
        Check(RuneAdvice.Cost(e.Bonuses,data)==1&&RuneAdvice.For(e,weak,null,data).Action==StoneAction.Keep,"Bad reroll advice");
        e.Bonuses=e.Bonuses with{LiquidCost=.4m};
        Check(RuneAdvice.For(e,weak,null,data).Action==StoneAction.Reroll&&
            RuneAdvice.For(e,weak,null,data with{AsOf=DateTimeOffset.MinValue}).Action==StoneAction.Check,"Market stale or override");
        var ground=new FieldNote(B,FieldKind.BlockedGround,14,false,"");
        e=Fixture();e.Fields=[ground];
        Check(!e.CanPlace(B)&&e.CanPlace(new(B.X,B.Y+12))&&Replay(e)==null,"Terrain at manual centre");
        var detour=DigPlanner.Build(e);
        Check(detour.Included.Contains(3)&&detour.Steps.All(s=>e.CanPlace(s.Center))&&
            DigPlanner.Report(e,detour).Fields==0,"Bypass lost a reachable stone or counted ground");
        Check(DigPlanner.Evaluate(e,detour.Steps.Select(s=>s.Center).ToArray(),[],[])!=null,"Illegal detour link");
        e=Fixture(false,true);e.Fields=[ground with{At=A}];
        Check(Replay(e)!=null&&e.Snapshot().Terrain.Length==1,"Ground erased confirmed charge");
        var restored=SavedSite.Capture(e,new()).Restore(Book.Seed).Session;
        Check(restored.Terrain.Length==1&&restored.TargetFields.Length==0,"Ground restored as loot");
        Console.WriteLine("PASS short risks, multi-effects, overlap, upper cap, scoped loot, reroll cost, blocked ground and prefix");
    }

    static void GuideScreens(Dashboard app,ExpeditionWindow w,Action<Form,string> capture){
        var saved=app.dig;
        var scenario=Fixture();
        app.dig=scenario;scenario.Farm=app.Profile;
        using(var form=new FarmSettings(w,app,552,444)){
            Exercise(form,()=>{
                Key(form,Keys.Control|Keys.Tab);
                Check(Find<ComboBox>(form,"slots").Visible,"Ctrl+Tab map");
                Find<NumericUpDown>(form,"rare").Value=32;
                capture(form,"small-map");
                var range=Find<NumericUpDown>(form,"placementRange");
                var blast=Find<NumericUpDown>(form,"explosiveRadius");
                Check(range.Value==0&&blast.Value==0,"New map should auto calibrate");
                range.Focus();range.Value=25;blast.Focus();blast.Value=40;
                capture(form,"small-geometry");
                Key(form,Keys.PageDown);capture(form,"small-map-end");
                Find<Button>(form,"tabletTop").PerformClick();
                Find<NumericUpDown>(form,"tabRare").Value=5;
                Find<NumericUpDown>(form,"twins").Value=120;
                Check(form.ReadArea()?.TwinsChance==120,"Twins input");
                capture(form,"small-tablet");
                Key(form,Keys.Control|Keys.Tab);
                Find<NumericUpDown>(form,"cost").Value=.8m;
                Find<NumericUpDown>(form,"average").Value=1.6m;
                Find<NumericUpDown>(form,"currency").Value=.331m;
                Check(form.ReadArea() is {PlacementRange:25,ExplosiveRadius:40,RareCount:32,TabletRare:5,TwinsChance:120,LiquidCost:.8m,RollAverage:1.6m,CurrencyValue:.331m},"Draft lost between pages");
                capture(form,"small-loot");
                Key(form,Keys.Control|Keys.Tab);Check(Find<CheckBox>(form,"always").Focused,"Keyboard risk focus");
                capture(form,"small-risks");Key(form,Keys.PageDown);Key(form,Keys.PageDown);capture(form,"small-risks-end");
                Key(form,Keys.Control|Keys.Shift|Keys.Tab);Check(Find<NumericUpDown>(form,"cost").Focused,"Backwards navigation");
                Key(form,Keys.Escape);
            });
            Check(app.dig.Bonuses==new SiteBonuses(),"Escape applied monetary edits");
        }
        HistoryScreens(app,w,capture);
        foreach(var mode in new[]{FarmMode.Safe,FarmMode.Grand}){
            using var effects=new FieldEditor(B,null,"Monsters have 15% increased Attack Speed\n25% increased Quantity of Items Dropped by Monsters",
                new(){Mode=mode,Risks=BuildRisk.Speed});
            Exercise(effects,()=>{
                var hint=effects.Controls.OfType<Panel>().Single().AccessibleDescription!;
                Check(hint.Contains(mode==FarmMode.Safe?"rota dışında":"puanını düşürür")&&effects.Value.Percent==25,"Risk policy in effect summary");
                capture(effects,"risk-"+mode);
                Key(effects,Keys.Escape);
            });
        }
        using(var editor=new FieldEditor(B,null,"")){
            Exercise(editor,()=>{
                var kind=editor.Controls.OfType<ComboBox>().Single();
                kind.SelectedIndex=(int)FieldKind.BlockedGround;
                Check(editor.Value is {Terrain:true,Percent:24,Avoid:false},"Blocked ground editor");
                capture(editor,"terrain");Key(editor,Keys.Escape);
            });
        }
        var path=Environment.GetEnvironmentVariable("KISILER_BASIN_FIXTURE");
        if(!string.IsNullOrWhiteSpace(path)){
            var site=DeskJournal.Read(path,Book.Seed.League)!.Current;
            var (e,n)=site.Restore(Book.Seed);
            foreach(var b in site.Books)e.Readings[b.Id]=b.Restore();
            e.Farm=AtlasTree.Example(FarmProfile.Default with{Mode=FarmMode.Grand});
            var plan=DigPlanner.Build(e);e.Plan=plan;
            n.Alternative=DigPlanner.Alternative(e,new([],[],false),plan);
            var comparison=DigPlanner.Report(e,n.Alternative);
            Console.WriteLine($"BASIN alternative {comparison.Stones} stones, {comparison.Waves} waves, {comparison.Chests} chests, {comparison.Entrances} entrances, {comparison.Value:F4} C");
            app.dig=e;app.notes[e]=n;app.SelectedStone=0;
            w.ClientSize=new(1240,780);w.Sync();capture(w,"basin");
            var report=DigPlanner.Report(e,plan);
            var mixed=e.Snapshot();
            mixed.Readings[7]=new(7,mixed.Readings[7].Options.Select(p=>p.Row==1?p with{Chaos=null}:p).ToArray());
            mixed.Readings[1]=new(1,mixed.Readings[1].Options.Select(p=>p.Row==1?p with{Chaos=.001}:p).ToArray());
            var alternative=DigPlanner.Build(mixed);
            Check(alternative.Decisions[6] is {Row:1,Price:null,Supplies:"Power"}&&
                alternative.Decisions[0] is {Row:2,Price:null,Supplies:"Bond"}&&
                DigPlanner.Report(mixed,alternative).Powered>=report.Powered&&alternative.Waves>=plan.Waves,
                "Unpriced Power or Bond discarded next to priced options");
            Console.WriteLine("PASS Basin mixed quotes retain R1 Bond and R7 Power without inventing a price");
            Console.WriteLine($"BASIN {report.Stones} stones, {report.Waves} waves, {report.Powered} Power, {report.Chests} chests, {report.Entrances} entrances, empty [{string.Join(",",report.Links)}], {report.Value:F4} C");
            using var compare=new RouteComparison(w,e,plan,n.Alternative);
            Exercise(compare,()=>{
                capture(compare,"basin-summary");
                foreach(var section in new[]{"targets","limits","bonus","advice"}){
                    Find<Button>(compare,section).PerformClick();capture(compare,"basin-"+section);
                    if(section=="limits"){Key(compare,Keys.PageDown);capture(compare,"basin-charges");}
                }
                Key(compare,Keys.Escape);
            });
            e.Fields=[new(plan.Steps[3].Center,FieldKind.BlockedGround,15,false,"")];
            e.Plan=DigPlanner.Build(e);
            Check(e.Plan.Steps.All(s=>e.CanPlace(s.Center)),"Terrain leaked into new route");
            n.Alternative=null;w.Sync();capture(w,"basin-ground");
            e.Fields=[];
            var clock=System.Diagnostics.Stopwatch.StartNew();
            e.Farm=e.Farm with{Transfer=Propagation.Double,KnownRunesOnly=false};e.Bonuses=new(){RunicChance=30,TwinsChance=120};
            var doubled=DigPlanner.Build(e);clock.Stop();
            var d=DigPlanner.Report(e,doubled);
            Check(d.ExtraPower>=d.MinPower-1e-7&&d.ExtraPower<=d.MaxPower+1e-7&&d.ExtraOpulent>=d.MinOpulent-1e-7&&
                d.ExtraOpulent<=d.MaxOpulent+1e-7,"Extra estimate outside bounds");
            Check(d.UsefulRolls<d.PotentialRolls&&d.UsefulRolls>0,"Basin overlap");
            Console.WriteLine($"BASIN Double + tablet {clock.ElapsedMilliseconds} ms, {d.UsefulRolls:F2} useful / {d.PotentialRolls:F2} potential across waves");
            var only=e.Snapshot();only.Farm=only.Farm with{KnownRunesOnly=true};
            var certain=DigPlanner.Build(only);
            var without=only.Snapshot();without.Farm=without.Farm with{Transfer=Propagation.Default,KnownRunesOnly=false};
            without.Bonuses=only.Bonuses with{RunicChance=0};var comparable=DigPlanner.Build(without);
            Check(certain.Decisions.Select(t=>(t.Charge,t.Row)).SequenceEqual(comparable.Decisions.Select(t=>(t.Charge,t.Row)))&&
                DigPlanner.Report(only,certain).UsefulRolls>0,"Report-only mode scored random runes or hid estimates");
            Console.WriteLine("PASS observed-only forecast reports probabilities and preserves deterministic plan");
            using var small=new RouteComparison(w,e,doubled,null,552,440);
            Exercise(small,()=>{
                Find<Button>(small,"bonus").PerformClick();capture(small,"small-bonus");
                Key(small,Keys.PageDown);capture(small,"small-bonus-end");Key(small,Keys.Escape);
            });
        }
        app.dig=saved;
        Console.WriteLine("PASS 552px keyboard, section drafts, cancel, terrain editor");
    }
}
