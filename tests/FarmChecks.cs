namespace Kisiler;

static partial class FarmChecks
{
    static void Check(bool x,string why){if(!x)throw new InvalidOperationException(why);}
    static T Find<T>(Control f,string name) where T:Control=>(T)f.Controls.Find(name,true).Single();
    static void Show(Form f){
        f.Opacity=.01;f.ShowInTaskbar=false;f.Show();Application.DoEvents();f.Refresh();Application.DoEvents();
    }
    static DialogResult Exercise(Form f,Action act){
        f.Opacity=.01;f.ShowInTaskbar=false;
        f.Shown+=(_,_)=>f.BeginInvoke(()=>{
            act();
            if(f.DialogResult==DialogResult.None)f.Close();
        });
        return f.ShowDialog();
    }
    static void Wait(Dashboard a){
        var end=Environment.TickCount64+10000;
        do{Application.DoEvents();Thread.Sleep(5);Check(Environment.TickCount64<end,"Planner timeout");}while(a.Planning);
    }
    // WinForms adds the current desktop modifiers even to synthetic input.
    // Wait for a plain key rather than testing Shift+PageDown or a pan gesture.
    internal static void WaitForPlainInput(){
        var end=Environment.TickCount64+5000;
        while(Control.ModifierKeys!=Keys.None){
            Check(Environment.TickCount64<end,"Desktop modifier active during plain input test");
            Thread.Sleep(15);Application.DoEvents();
        }
    }
    static void Key(Control c,Keys k){
        WaitForPlainInput();
        var m=Message.Create(c.Handle,0x100,(IntPtr)k,0);
        Check(c.PreProcessMessage(ref m),"Unhandled key "+k);
        Application.DoEvents();
    }
    static readonly Point Start=new(500,500), A=new(565,500), B=new(630,500), C=new(695,500);
    static RecipePick Pick(string name,string? rune,int waves,double? price=1)=>
        new(new(new(45,120,455,41),"",1,false,1,Recipe:true),1,name,waves,rune,price);
    static Expedition Fixture(bool regular=false,bool placed=false){
        Marker[] stones=[new(Landmark.Remnant,A),new(Landmark.Remnant,new(A.X+4,A.Y)),
            new(Landmark.Remnant,B),new(Landmark.Remnant,C)];
        var map=new DigFrame([new(Landmark.Detonator,Start),..stones,new(Landmark.Currency,new(644,499)),
            new(Landmark.Light,new(701,499))],placed?2:3,1920){Regular=regular};
        var items=new[]{Pick("Unique Belt","Bond",3),Pick("Medved's Saga","Rage",5),
            Pick("Passion of Aldur","Power",6),Pick("Unique Belt","Wisdom",3,null)};
        var e=Expedition.Restore(map,stones,3,placed?[A]:[],placed?[1]:[],1,
            items.Select((p,i)=>new DigReading(i+1,[p]){PlacedRow=placed&&i<2?1:null}),null);
        e.Fields=[new(B,FieldKind.RunicFlag,0,false,""),new(C,FieldKind.Experience,25,false,"")];
        return e;
    }
    static DigPlan Replay(Expedition e)=>DigPlanner.Evaluate(e,e.Placed.Count>0?[B,C]:[A,B,C],[],[])!;
    static void Score(){
        var active=new FarmProfile{Mode=FarmMode.Grand,Transfer=Propagation.Double,Investment=Investment.Quantity,
            Traction=true,Seeds=true,LogbookNodes=4,Strategy=Strategy.Speed};
        var e=Fixture(true);e.Farm=active;
        var p=Replay(e);var r=DigPlanner.Report(e,p);
        Check(r is {Waves:17,Stones:4,Charges:3,Links.Count:0,Chests:1,Entrances:1,Missing:1,Flags:1,Fields:1}
            &&p.Value==3,"Incorrect first hits or price");
        Check(r.PeakTraction==150&&Math.Abs(r.SeedChance-50*(2+.5-1d/240))<1e-8&&r.DoubleRolls==.75&&r.Powered==6&&r.Boosted==9,"Per-wave or per-charge report");
        // 3+5+6+3 waves. Incoming Rage already appears locally from Aldur wave 2.
        // Shared first blast gives no incoming modifier to either of the first two stones.
        // Wisdom can come from Belt (1/12), Saga (1/20), Aldur (1/24).
        // On Aldur it is local from wave 5, on the last Belt from wave 3.
        double wisdom=1-(11d/12)*(19d/20);
        double lastWisdom=1-(1-wisdom)*23/24;
        double alduExtras=6*(2d/12+4d/20)+4*wisdom;
        double beltExtras=3*(4d/20+4d/24)+1d/12+2*lastWisdom;
        var avg=(9+20+27+7+alduExtras+9+6+beltExtras)/17d;
        Check(Math.Abs(r.UsefulRolls-alduExtras-beltExtras)<1e-7&&r.PotentialRolls==5.25,"Overlapping additional rolls");
        Check(Math.Abs(r.AverageInvestment-avg)<1e-7,"Duplicate modifiers or extra transfer on same charge "+r.AverageInvestment);
        e.Farm=active with{Investment=Investment.Experience};
        Check(Math.Abs(DigPlanner.Report(e,Replay(e)).AverageInvestment-avg*5)<1e-7,"Experience per modifier");
        var placed=Fixture(true,true);placed.Farm=active;
        var pr=DigPlanner.Report(placed,Replay(placed));
        Check(pr.Boosted==r.Boosted&&pr.AverageInvestment==r.AverageInvestment&&pr.PeakTraction==r.PeakTraction
            &&pr.Flags==r.Flags&&pr.SeedChance==r.SeedChance,"Replan lost prefix or flags");
        e.Farm=active with{Transfer=Propagation.Nothing};
        var off=DigPlanner.Report(e,Replay(e));
        Check(off.Boosted==0&&off.SeedChance==0&&off.DoubleRolls==0&&off.AverageInvestment>0&&off.Powered==3,"Nothing suppressed local runes or supplied new ones");
        e=Fixture();e.Farm=active;
        Check(DigPlanner.Report(e,Replay(e)).SeedChance==0,"Grand Logbook credit");
        foreach(var mode in Enum.GetValues<FarmMode>()){
            e.Farm=active with{Mode=mode};
            var plan=DigPlanner.Build(e);
            Check(plan.Steps.Length<=3&&plan.Included.Length>0&&plan.Value==plan.Decisions.Where(d=>d.Charge.HasValue).Sum(d=>d.Price??0),"Budget or price "+mode);
            var drag=DigPlanner.Evaluate(e,plan.Steps.Select(s=>s.Center).ToArray(),[],[]);
            Check(drag!=null&&plan.Waves==drag.Waves&&plan.Value==drag.Value,"Different replay "+mode);
        }
        e.Fields=[FieldNote.Parse(B,"Monsters are Immune to Fire Damage")];
        e.Farm=new(){Mode=FarmMode.Safe};
        Check(DigPlanner.Evaluate(e,[A,B,C],[],[])==null&&!DigPlanner.Build(e).Included.Contains(3),"Safe mode ignored immunity");
        Check(new FarmProfile{Strategy=Strategy.Impact}.WaveCost<RecipePick.WaveCost&&
              new FarmProfile{Biome=OceanBiome.Forest}.BiomeWeight(false,false)==0,"Phantom biome or impact");
        Check(new FarmProfile{Biome=OceanBiome.Forest,BiomeAdept=true}.BiomeWeight(false,false)>0,"Missing adept");
        var fork=Expedition.Restore(new([new(Landmark.Detonator,Start),new(Landmark.Remnant,A)],1,1920),
            [new(Landmark.Remnant,A)],1,[],[],1,
            [new(1,[Pick("Unique Belt","Ward",3,1),Pick("Passion of Aldur","Earth",6,.96) with{Row=2}])],null);
        fork.Farm=new(){Mode=FarmMode.Experience};
        Check(DigPlanner.Build(fork).Waves==6,"XP did not choose a longer recipe");
        fork.Farm=new(){Mode=FarmMode.Currency};
        Check(DigPlanner.Build(fork).Waves==3,"Currency did not choose the higher quote");
        fork.Readings[1].ClickedRow=2;
        Check(DigPlanner.Build(fork).Waves==6,"Farm profile changed a manual choice");
        var seed=Fixture(true);seed.Farm=active;
        seed.Readings[1].ClickedRow=1;
        seed.Readings[1]=new(1,[Pick("Unique Belt",null,3),Pick("Unique Belt","Ward",3) with{Row=2}]){ClickedRow=1};
        var noSupply=DigPlanner.Report(seed,Replay(seed));
        Check(noSupply.DoubleRolls==.50&&noSupply.SeedChance==62.5,"Unselected bonus counted as an active rune");
        var skipped=Fixture();skipped.Farm=active;
        var locked=DigPlanner.Build(skipped,new([1],[4],false));
        Check(locked.Included.Contains(1)&&!locked.Included.Contains(4),"Profile broke manual include/skip");
        var unchanged=placed.Snapshot();
        Check(unchanged.Farm==placed.Farm&&unchanged.Placed.SequenceEqual(placed.Placed),"Snapshot changed profile");
        Console.WriteLine("PASS 6 modes, shared explosions, real inscriptions, duplicate suppression, placement suffix, Safe and Logbook scope");
    }
    internal static void Run(string folder,Action<Form,string> capture){
        Score();
        RoutePlus();
        GuideMechanics();
        StageTwo();
        CompleteMechanics(folder);
        Dashboard.CheckFixedTracking(Path.Combine(folder,"fixed"),capture);
        var full=AtlasTree.Example(FarmProfile.Default);
        Check(full is {Valid:true,Points:24,Transfer:Propagation.Default,LogbookNodes:12,Development:Development.Remnants,
            Strategy:Strategy.Impact,Biome:OceanBiome.Grass,Investment:Investment.Quantity,Territory:Territory.Remnants,
            BiomeAdept:false,Lucky:true,Quest:true,Tomb:true,Sentries:true,Traction:true,Seeds:true},"Uploaded 24/24 allocation");
        Check(AtlasTree.Nodes.Select(n=>n.Id).Distinct().Count()==24&&AtlasTree.Nodes.Count(n=>n.Parent<0)==6,"Tree structure");
        for(int i=0;i<24;i++){
            var part=AtlasTree.Remove(full,i);
            Check(part.Valid&&!AtlasTree.Has(part.TreeMask,i)&&part.Points<24,"Branch refund "+i);
            for(int j=1;j<=AtlasTree.Nodes[i].Options.Length;j++){
                var changed=AtlasTree.Allocate(full,i,j);
                Check(changed.Valid&&changed.Points==24&&AtlasTree.Option(changed,i)==j,"Option "+i+" / "+j);
            }
        }
        Check(!(full with{TreeMask=0xFFFEFF}).Valid&&!(full with{TreeMask=1u<<29}).Valid,"Disconnected profile");
        Check(AtlasTree.Remove(full with{BiomeAdept=true},5) is {Points:21,BiomeAdept:false,Biome:OceanBiome.None},"Biome dependency");
        Console.WriteLine("PASS screenshot 24/24, 6 branches, 18 variants, disconnected and refund cases");
        Directory.CreateDirectory(folder);
        using var app=new Dashboard(true,new Prices(folder));Show(app);
        app.data=Book.Seed;app.ExpeditionHelp.Checked=true;
        using var w=new ExpeditionWindow(app){Opacity=.01,ShowInTaskbar=false};app.desk=w;app.ShowDesk();
        w.ClientSize=new(675,460);w.Sync();capture(w,"empty");
        using(var f=new FarmSettings(w,app)){
            var result=Exercise(f,()=>{
            capture(f,"settings");
            var mode=Find<ComboBox>(f,"mode");
            Check(mode.Focused,"Initial focus");
            mode.SelectedIndex=(int)FarmMode.Experience;
            Key(f,Keys.PageDown);capture(f,"page2");
            Key(f,Keys.Escape);
            });
            Check(result==DialogResult.Cancel&&!f.Visible&&app.Profile==FarmProfile.Default&&!File.Exists(app.ProfilePath),"Escape committed a change");
        }
        void ClickNode(AtlasCanvas c,int index,MouseButtons button=MouseButtons.Left){
            var p=c.Pixel(index);
            var args=new MouseEventArgs(button,1,p.X,p.Y,0);
            foreach(var action in new[]{"OnMouseDown","OnMouseUp"})
                typeof(AtlasCanvas).GetMethod(action,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(c,[args]);
            Application.DoEvents();
        }
        // The title and numbers must match the game in either planner language.
        bool previousLanguage=Ui.English;
        try{
            foreach(bool english in new[]{false,true}){
                Ui.English=english;
                using var passives=new AtlasDialog(w,app,764,522);
                var result=Exercise(passives,()=>{
                    var f=passives;
                    var search=Find<TextBox>(f,"search");
                    Check(f.Text.EndsWith("Expedition passives")&&search.PlaceholderText.StartsWith("Search"),"Atlas language");
                    Check(AtlasTree.TransferLabel(f.Read())=="Not allocated","Unallocated default shown as spent");
                    search.Focus();
                    search.Text="aktarım";Check(f.tree.Selected==5,"Turkish search");
                    search.Text="Runic Modifiers";Check(f.tree.Matches.Contains(5),"English effect search");
                    search.Text="Double or Nothing: Default";
                    Check(f.tree.Selected==5,"Game title search");
                    Key(search,Keys.Enter);
                    var expected=new[]{Propagation.Double,Propagation.Nothing,Propagation.Default};
                    string[] text=["25% chance to add an additional Runic Modifier","Will not add Runic Modifiers",
                        "Adds a single Runic Modifier (no change)"];
                    for(int n=1;n<=3;n++){
                        Key(f,(Keys)((int)Keys.D0+n));
                        var draft=f.Read();
                        Check(draft.Valid&&draft.Points==4&&draft.Transfer==expected[n-1]&&
                            AtlasTree.TransferLabel(draft)==expected[n-1].ToString(),"Wrong transfer choice "+n);
                        Check(Find<Button>(f,"choice"+n).Text.Contains(text[n-1]),"Wrong game text "+n);
                        var site=new Expedition{Farm=draft};
                        Check(site.DisableTransfer==(n==2)&&draft.Extra(1)==(n==1?.25:0),"Planner transfer choice "+n);
                        string path=Path.Combine(folder,"choice-"+n+".json");
                        Check(draft.Save(path)&&FarmProfile.Load(path,out bool bad)==draft&&!bad,"Choice not persisted "+n);
                    }
                    if(!english){
                        capture(f,"tree-default-small");
                        Key(f,Keys.PageDown);capture(f,"tree-scroll-small");Key(f,Keys.PageUp);
                    }
                    Find<Button>(f,"reset").PerformClick();
                    Find<Button>(f,"node7").PerformClick();
                    Find<Button>(f,"choice3").PerformClick();
                    Check(f.tree.Selected==5&&f.Read().Points==0&&!Find<Button>(f,"save").Enabled,"Biome bypassed parent");
                    Key(f.tree,Keys.Escape);
                    Check(f.Read().Points==0&&Find<Button>(f,"save").Enabled,"Cancelled choice changed tree");
                    search.Focus();search.Text="Calculated Investment: Quantity";Key(search,Keys.Enter);
                    Key(f,Keys.D3);
                    Check(f.tree.Selected==19&&!Find<Button>(f,"save").Enabled,"Investment bypassed parent");
                    Key(f,Keys.D2);
                    Check(f.Read() is {Valid:true,Territory:Territory.Expeditions,Investment:Investment.Quantity,Points:6},
                        "Choice lost after prerequisite");
                    Find<Button>(f,"undo").PerformClick();
                    Check(f.Read().Points==0,"Deferred path undo");
                    Key(f.tree,Keys.Escape);
                });
                Check(result==DialogResult.Cancel&&app.Profile==FarmProfile.Default,"Language test saved draft");
            }
        }finally{Ui.English=previousLanguage;}
        Console.WriteLine("PASS TR/EN Atlas, 3 Double or Nothing options, saved selections, prerequisite, cancel and undo");
        using(var f=new AtlasDialog(w,app,764,522)){
            var result=Exercise(f,()=>{
                Check(f.tree.Focused,"Tree focus");
                capture(f,"tree-small");
                Key(f.tree,Keys.Home);Key(f.tree,Keys.Enter);Check(f.Read().Points==1,"Keyboard allocate");
                Key(f.tree,Keys.Delete);Check(f.Read().Points==0,"Keyboard remove");
                ClickNode(f.tree,23);Check(f.tree.Selected==19&&!Find<Button>(f,"save").Enabled,"Missing choice not prompted");
                Key(f,Keys.D1);Check(f.tree.Selected==23,"Next choice");
                Key(f,Keys.D3);Check(f.Read() is {Points:6,Traction:true,Investment:Investment.Quantity,LogbookNodes:3},"Path");
                ClickNode(f.tree,19,MouseButtons.Right);Check(f.Read().Points==1,"Remove disconnected");
                Find<Button>(f,"undo").PerformClick();Check(f.Read().Points==6,"Undo");
                ClickNode(f.tree,21);Check(f.Read().Points==3,"Parent refund collapsed branch");
                var edited=f.Read();
                Find<Button>(f,"undo").PerformClick();
                Check(AtlasTree.Allocate(edited,21).Points==4,"Partial branch recovery");
                Find<Button>(f,"plus").PerformClick();Check(f.tree.Hit(f.tree.Pixel(5))==5,"Zoom");
                Find<Button>(f,"fit").PerformClick();
                for(int i=0;i<24;i++)Check(f.tree.Hit(f.tree.Pixel(i))==i,"Hit "+i);
                var search=Find<TextBox>(f,"search");
                search.Text="not-a-match";Check(f.tree.Matches.Length==0,"Empty search");
                search.Text="Quantity";Check(f.tree.Matches.Contains(23),"Search by variant");
                search.Text="Double";Check(f.tree.Selected==5,"Search");
                Key(f,Keys.PageDown);Key(f,Keys.PageUp);capture(f,"tree-search");Key(f,Keys.Escape);
            });
            Check(result==DialogResult.Cancel&&app.Profile==FarmProfile.Default,"Tree cancel committed");
        }
        w.BeginInvoke(()=>{
            var f=Application.OpenForms.OfType<AtlasDialog>().Single();
            f.Opacity=.01;capture(f,"tree-empty");
            Find<Button>(f,"example").PerformClick();capture(f,"tree-full");
            Point p=f.tree.Pixel(21);
            typeof(AtlasCanvas).GetMethod("OnMouseMove",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
                .Invoke(f.tree,[new MouseEventArgs(MouseButtons.None,0,p.X,p.Y,0)]);
            capture(f,"tree-hover");
            Check(f.Read()==full&&app.Profile==FarmProfile.Default,"Preview preset");
            ClickNode(f.tree,5);capture(f,"tree-choice");
            var transferPoint=f.tree.Pixel(5);
            typeof(AtlasCanvas).GetMethod("OnMouseMove",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
                .Invoke(f.tree,[new MouseEventArgs(MouseButtons.None,0,transferPoint.X,transferPoint.Y,0)]);
            capture(f,"tree-transfer-hover");
            foreach(int index in new[]{7,11,17,19,23}){
                f.InspectNode(index);capture(f,"tree-node-"+index);
            }
            f.InspectNode(5);
            Find<Button>(f,"choice2").PerformClick();Check(f.Read().Transfer==Propagation.Nothing,"Nothing not applied");
            Find<Button>(f,"undo").PerformClick();Check(f.Read()==full,"Choice undo");
            Find<Button>(f,"save").PerformClick();
        });
        w.controlsByName["atlas"].PerformClick();Application.DoEvents();
        Check(app.Profile==full,"Example failed to persist");
        app.dig=Fixture(false,true);app.dig.Farm=app.Profile;w.Sync();
        using(var f=new FarmSettings(w,app)){
            var draft=FarmProfile.Default;
            var result=Exercise(f,()=>{
            Find<ComboBox>(f,"mode").SelectedIndex=1;
            Find<CheckBox>(f,"adept").Checked=true;Find<CheckBox>(f,"duplicate").Checked=true;
            Check(f.Read().TreeMask==full.TreeMask,"Profile changed when setting a farm goal");
            Find<Button>(f,"mapTop").PerformClick();
            Find<ComboBox>(f,"slots").SelectedIndex=2;
            Find<NumericUpDown>(f,"extra").Value=30;
            Find<NumericUpDown>(f,"placementRange").Value=35;
            Find<NumericUpDown>(f,"explosiveRadius").Value=25;
            Check(!Find<NumericUpDown>(f,"tablet").Enabled,"Jado should require its master");
            Find<ComboBox>(f,"master").SelectedIndex=(int)AtlasMaster.Jado;
            Find<CheckBox>(f,"translations").Checked=true;
            Find<NumericUpDown>(f,"tablet").Value=20;
            Check(f.ReadArea() is {MinSlots:6,RunicChance:30,TabletEffect:20},"Map settings");
            Find<Button>(f,"riskTop").PerformClick();
            Check(Find<CheckBox>(f,"always").Focused,"Keyboard risk focus");
            Find<CheckBox>(f,"riskCold").Checked=false;
            Check(f.Read().Risks==(BuildRisk.All&~BuildRisk.Cold),"Risk preference");
            capture(f,"edited");
            draft=f.Read();
            Find<Button>(f,"save").PerformClick();
            });
            Check(result==DialogResult.OK&&!f.Visible&&app.Profile==draft&&app.dig.AreaDuplicates,"Settings not applied");
            Wait(app);
            Check(app.dig.Bonuses is {MinSlots:6,RunicChance:30,TabletEffect:20,PlacementRange:35,ExplosiveRadius:25}&&app.dig.Placed is [{X:565}]&&app.dig.Plan!=null&&app.dig.Readings.Count==4,"Changed placed prefix or books");
        }
        var saved=app.Profile;
        Check(FarmProfile.Load(app.ProfilePath,out bool bad)==saved&&!bad,"Saved profile mismatch");
        w.Sync();capture(w,"narrow");
        w.SelectStone(3);
        Check(w.rows.AccessibleDescription is {Length:>0},"Stone advice unavailable to keyboard");
        capture(w,"stone-narrow");
        w.SelectStone(0);
        app.Planning=true;w.Sync();
        Check(!w.controlsByName["plan"].Enabled&&!w.controlsByName["farm"].Enabled,"Editable during replan");
        capture(w,"working");app.Planning=false;w.Sync();
        using(var report=new RouteComparison(w,app.dig,app.dig.Plan!,null)){
            Exercise(report,()=>{capture(report,"single");Key(report,Keys.PageDown);capture(report,"single-end");
            Key(report,Keys.Escape);});
        }
        var second=Fixture(false,true);app.dig=second;second.Farm=saved;
        var primary=Replay(second);
        var alternate=DigPlanner.Evaluate(second,[B],[],[])!;
        second.Plan=primary;app.Notes.Alternative=alternate;
        w.Sync();capture(w,"choices");
        Check(w.controlsByName["compare"].Enabled&&w.controlsByName["compare"].Visible,"Compare disabled");
        w.BeginInvoke(()=>{
            var window=Application.OpenForms.OfType<RouteComparison>().Single();
            window.Opacity=.01;
            var advice=Find<Button>(window,"advice");
            advice.PerformClick();capture(window,"advice");advice.PerformClick();
            Find<Button>(window,"choose").PerformClick();
        });
        w.controlsByName["compare"].PerformClick();Application.DoEvents();
        Check(ReferenceEquals(app.dig.Plan,alternate)&&ReferenceEquals(app.Notes.Alternative,primary),"Comparison did not select an alternative");
        app.dig.Bonuses=new(){MinSlots=6};
        app.NewBoard();
        Check(app.dig.Farm==saved&&app.dig.Bonuses==new SiteBonuses()&&!app.dig.AreaDuplicates&&app.dig.Placed.Count==0,"Leaked map effects or lost saved profile");
        using(var next=new Dashboard(true,new Prices(folder))){
            Check(next.Profile==saved&&!next.ExpeditionHelp.Checked,"Restart or default helper");
            using var f=new AtlasDialog(w,next);Show(f);
            Check(f.Read()==saved,"Settings changed on reopen");
            Find<Button>(f,"reset").PerformClick();
            var cleared=FarmProfile.Default with{Mode=FarmMode.Grand,Master=AtlasMaster.Jado,Translations=true,Risks=BuildRisk.All&~BuildRisk.Cold};
            Check(f.Read()==cleared&&next.Profile==saved,"Reset draft changed stored values");
            Find<Button>(f,"save").PerformClick();
            Check(FarmProfile.Load(app.ProfilePath,out bad)==cleared&&!bad,"Reset did not persist");
        }
        File.WriteAllText(app.ProfilePath,"{broken");
        Check(FarmProfile.Load(app.ProfilePath,out bad)==FarmProfile.Default&&bad,"Bad data accepted");
        Check(!(saved with{LogbookNodes=13}).Save(app.ProfilePath)&&!saved.Save(folder)&&saved.Save(app.ProfilePath),"Write failure or recovery");
        using(var errors=new Dashboard(true,new Prices(Path.Combine(folder,"retry")))){
            Directory.CreateDirectory(errors.ProfilePath);
            using var f=new AtlasDialog(w,errors);
            var result=Exercise(f,()=>{
                Find<Button>(f,"example").PerformClick();
                Find<Button>(f,"save").PerformClick();
                Check(f.Visible&&errors.Profile==FarmProfile.Default&&f.Read()==full,"Failed save applied a draft");
                capture(f,"tree-retry");
                Directory.Delete(errors.ProfilePath);
                Find<Button>(f,"save").PerformClick();
            });
            Check(result==DialogResult.OK&&errors.Profile==full,"Save retry lost choices");
        }
        GuideScreens(app,w,capture);
        Console.WriteLine("PASS keyboard, scroll, cancel, reset, persistence, corrupt data, recovery, editable passives, new map and startup with Help off");
    }
}
