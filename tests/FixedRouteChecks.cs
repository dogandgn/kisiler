namespace Kisiler;

sealed partial class Dashboard
{
    internal static void CheckFixedTracking(string folder,Action<Form,string> capture)
    {
        static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        Directory.CreateDirectory(folder);
        using var a=new Dashboard(true,new Prices(folder)){ShowInTaskbar=false,Opacity=.01};
        a.Show();Application.DoEvents();a.data=Book.Seed;a.ExpeditionHelp.Checked=true;
        using var w=new ExpeditionWindow(a){Opacity=.01,ShowInTaskbar=false};
        a.desk=w;a.ShowDesk();w.ClientSize=new(1150,715);
        var path=Enumerable.Range(1,15).Select(i=>new Point(320+65*i,510)).ToArray();
        var actual=path.ToArray();
        actual[0]=new(350,510); // miss R1, next link too long
        actual[6]=new(path[6].X+24,510); // measured range grows
        actual[11]=new(path[11].X-17,500);
        var stones=path.Select(p=>new Marker(Landmark.Remnant,p)).ToArray();
        var map=new DigFrame([new(Landmark.Detonator,new(320,510)),..stones],15,1920);
        var pick=new RecipePick(new(new(45,120,455,41),"",1,false,1,Recipe:true),1,"Unique Belt",3,"Power",1);
        var e=a.dig=Expedition.Restore(map,stones,15,[],[],1,
            stones.Select((_,i)=>new DigReading(i+1,[pick])),null);
        var first=e.Plan=DigPlanner.Evaluate(e,path,[],[])!;
        w.Sync();capture(w,"fixed-start");
        DigFrame Frame(int n,int dx=0)=>map with{Remaining=15-n,Marks=map.Marks
            .Concat(actual.Take(n).Select(p=>new Marker(Landmark.Bomb,p)))
            .Select(m=>m with{P=new(m.X+dx,m.Y)}).ToArray()};
        void Verify(Expedition run,int n){
            Check(!a.Planning&&run.Placed.SequenceEqual(actual.Take(n))&&run.Remaining==15-n&&
                run.Plan!=null&&run.Plan.Steps.Select(s=>s.Center).SequenceEqual(path.Skip(n))&&
                run.Plan.Decisions.Select(d=>(d.Charge,d.Row)).SequenceEqual(first.Decisions.Select(d=>(d.Charge,d.Row))),
                "Route or selection changed after #"+n);
        }
        void Move(int n,int dx=0){
            var f=Frame(n,dx);
            a.ApplyDeskFrame(f);a.ApplyDeskFrame(f);
            Verify(e,n);
        }
        var ring=Frame(0) with{Preview=new(Placement.Green,460)};
        a.ApplyDeskFrame(ring);a.ApplyDeskFrame(ring);
        Check(e.RadiusFactor==1.2&&ReferenceEquals(first,e.Plan),"Ring moved route");
        // No preview override on the first placement.
        e.RadiusFactor=1;
        Move(1);
        Check(e.CheckNext&&e.Plan!.Decisions[0].Reason==DigReason.Check,"Missed stone shown as collected");
        capture(w,"fixed-warning");
        Move(0);Move(1);Move(3,67);Move(6);
        a.ApplyDeskFrame(Frame(6) with{Remaining=8});Verify(e,6);
        Move(7);Check(e.LinkFactor>1,"No range calibration");
        a.ApplyDeskFrame(Frame(7) with{Remaining=null});Verify(e,7);
        Move(8);Move(10);Move(12,36);
        var view=new Rectangle(0,0,1280,720);
        a.digOverlay.Opacity=.01;
        a.digOverlay.Present(view,e,DigStage.Route,a.data,routeOnly:true);
        a.HideForTab();Check(!a.digOverlay.Visible,"TAB did not hide the guide");
        a.digOverlay.Present(view,e,DigStage.Route,a.data,routeOnly:true);
        Check(a.digOverlay.Trail.Count==12&&a.digOverlay.VisiblePlan!.Steps.Select(s=>s.Center)
            .SequenceEqual(path.Skip(12)),"TAB did not restore 13–15");
        a.digOverlay.Hide();
        w.ClientSize=new(820,540);capture(w,"fixed-twelve");
        a.RefreshDeskPrices();Verify(e,12);
        a.journalTask.GetAwaiter().GetResult();
        var loaded=DeskJournal.Read(DeskJournal.PathFor(a.prices,a.data),a.data.League)!.Current.Restore(a.data).Session;
        Verify(loaded,12);Check(loaded.Track(Frame(11)),"Restore undo");Verify(loaded,11);
        Move(11);Move(12);Move(14);Move(15);Move(14);Move(15);
        Check(e.Plan!.Steps.Length==0,"Extra path after completion");
        Move(0);
        e.Review(Frame(0,72));Check(e.Accept()&&e.Plan!.Steps.Select(s=>s.Center)
            .SequenceEqual(path.Select(p=>new Point(p.X+72,p.Y))),"Reapproval changed relative positions");
        a.journalTask.GetAwaiter().GetResult();
        Console.WriteLine("PASS fixed route, misses, range, radius, #7/12/15, undo, TAB, prices, restart and reapproval");
        Marker[] fork=[new(Landmark.Remnant,new(430,500)),new(Landmark.Remnant,new(570,493)),new(Landmark.Remnant,new(570,506))];
        a.dig=Expedition.Restore(new([new(Landmark.Detonator,new(500,500)),..fork],1,1920),fork,1,[],[],1,
            fork.Select((_,i)=>new DigReading(i+1,[pick with{Rune=null,Chaos=i==0?100:2}])),null);
        void Wait(Func<bool> ready){
            var end=Environment.TickCount64+15000;
            while(!ready()){
                Application.DoEvents();Thread.Sleep(5);
                Check(Environment.TickCount64<end,"Fixed route control timed out");
            }
        }
        a.PlanDesk();Wait(()=>!a.Planning);
        var primary=a.dig.Plan;
        Check(primary?.Included is [1]&&a.Notes.Alternative==null,"Unexpected second plan");
        var task=a.PrepareComparison();Wait(()=>task.IsCompleted);task.GetAwaiter().GetResult();
        Check(ReferenceEquals(primary,a.dig.Plan)&&a.Notes.Alternative?.Included is [2,3],"Comparison replaced the active path");
        w.controlsByName["alternative"].PerformClick();
        Check(a.dig.Plan?.Included is [2,3],"Manual alternative ignored");
        w.controlsByName["plan"].PerformClick();Wait(()=>!a.Planning);
        Check(a.dig.Plan!=null&&a.Notes.Alternative==null,"Recalculate displayed two paths");
        a.journalTask.GetAwaiter().GetResult();
        Console.WriteLine("PASS one automatic path, explicit comparison, manual switch and recalculation");

        var small=map with{Regular=true,Remaining=5,Marks=[map.Marks[0],..stones[..5]]};
        var normal=a.dig=Expedition.Restore(small,stones[..5],5,[],[],1,
            Enumerable.Range(1,5).Select(id=>new DigReading(id,[pick])),null);
        normal.Plan=DigPlanner.Evaluate(normal,path[..5],[],[]);
        var step=small with{Remaining=4,Marks=[..small.Marks,new(Landmark.Bomb,actual[0])]};
        a.ApplyDeskFrame(step);w.Sync();
        Check(normal.CheckNext&&normal.Plan!.Steps.Select(s=>s.Center).SequenceEqual(path[1..5]),
            "Normal site moved the pending steps");
        var old=normal.FixedRoute;
        w.controlsByName["plan"].PerformClick();Wait(()=>!a.Planning);
        Check(normal.Placed.SequenceEqual(actual[..1])&&normal.Plan!=null&&!ReferenceEquals(normal.FixedRoute,old)&&
            normal.Plan.Steps.Length<=4&&!normal.CheckNext,"Explicit replan did not preserve the confirmed trail");
        Console.WriteLine("PASS normal Expedition fixed steps, manual replan from the actual placement");

        if(Environment.GetEnvironmentVariable("KISILER_CAY_FIXTURE") is {Length:>0} cayFile){
            var cay=DeskJournal.Read(cayFile,a.data.League)!.Current;
            var (current,cayNotes)=cay.RestoreFor(a.data,new(){Mode=FarmMode.Grand});
            a.dig=current;a.notes[current]=cayNotes;a.SelectedStone=0;
            w.ClientSize=new(1199,775);w.Sync();capture(w,"cay-warning");
            Check(current.CoverageWarning().Contains("#6 R3")&&current.CoverageWarning().Contains("#9 Currency"),
                "Missing Cay indicators");
            var source=cay.Books.Single(b=>b.Id==2);
            var clean=cay with{Remaining=15,Placed=[],Radii=[],Proposed=[],Route=null,
                Books=[source with{Placed=null}],Marks=cay.Marks.Where(m=>m.Kind!=Landmark.Player).ToArray()};
            (current,cayNotes)=clean.RestoreFor(a.data,new(){Mode=FarmMode.Grand});
            a.dig=current;a.notes[current]=cayNotes;w.Sync();
            var recipe=source.Options;
            using var page=new Bitmap(1919,1079);
            a.ReadDeskBook(page,new(Point.Empty,page.Size),current.Map,recipe,
                recipe.Select(p=>p.Hit).ToArray(),current.Stones[2].P,a.data);
            Check(a.PendingTwin==2&&a.SelectedStone==3&&current.Readings.Count==1&&!a.Planning&&
                w.controlsByName["assign"].Enabled,"Automatic duplicate was not held for R3");
            capture(w,"cay-twin");
            w.controlsByName["assign"].PerformClick();
            Check(current.Readings.Count==2&&current.Readings[3].TwinConfirmed&&current.PendingBook==null&&
                current.Readings[2].Options.Length==recipe.Length&&!a.Planning,"Twin confirmation failed");
            a.SelectedStone=0;
            Console.WriteLine("PASS Scorched Cay R2/R3 pending, explicit assignment and R3/Currency warnings");
        }

        var fixture=Environment.GetEnvironmentVariable("KISILER_BASIN_FIXTURE");
        if(string.IsNullOrWhiteSpace(fixture))return;
        var site=DeskJournal.Read(fixture,a.data.League)!.Current;
        var (basin,note)=site.RestoreFor(a.data,AtlasTree.Example(FarmProfile.Default with{Mode=FarmMode.Grand}));
        foreach(var book in site.Books)basin.Readings[book.Id]=book.Restore();
        a.dig=basin;a.notes[basin]=note;a.Profile=basin.Farm;
        var original=basin.Plan=DigPlanner.Build(basin);
        Check(original.Steps.Length>=13,"Basin needs a thirteenth step");
        w.ClientSize=new(1199,775);w.Sync();capture(w,"basin-original");
        List<Marker> trail=[];
        for(int i=0;i<original.Steps.Length;i++){
            var expected=original.Steps[i].Center;
            var actualPoint=i is 6 or 11?new Point(expected.X+9,expected.Y+3):expected;
            trail.Add(new(Landmark.Bomb,actualPoint));
            var next=basin.Map! with{Remaining=basin.Initial-i-1,Marks=[..basin.Map!.Marks,..trail]};
            a.ApplyDeskFrame(next);a.ApplyDeskFrame(next);
            Check(!a.Planning&&basin.Placed.Count==i+1&&basin.Plan!.Steps.SequenceEqual(original.Steps.Skip(i+1)),
                "Basin plan changed after step "+(i+1));
            if(i is 6 or 11)capture(w,"basin-"+(i+1));
        }
        a.journalTask.GetAwaiter().GetResult();
        Console.WriteLine($"PASS Stagnant Basin fixed {original.Steps.Length} steps with two off-centre placements");
    }
}
