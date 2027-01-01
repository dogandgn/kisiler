namespace Kisiler;

static partial class ExpeditionChecks
{
    internal static void Motion(string folder,string clean,string nine,string twelve,Action<DigOverlay,string> save)
    {
        using var basis=new Bitmap(clean);
        using var first=new Bitmap(nine);
        using var last=new Bitmap(twelve);
        var map=new Vision(basis).ReadDig(survey:true);
        var run=new Expedition();run.Review(map);Require(run.Accept(),"Base map");
        Require(run.Stones.Length==14&&run.Initial==15,"Lush Isle reference changed");
        var nineOffset=new Point(633,327);
        var twelveOffset=WithTwelve(run);
        var pick=run.Readings[1].Options[0] with{Chaos=9};
        var plan=run.Plan=DigPlanner.Build(run);
        var mismatched=MotionProbe.Create(map,nineOffset,[],last.Size)!;
        using(var other=last.Clone(mismatched.Region,last.PixelFormat))
            Require(new Vision(other,mapScale:mismatched.Scale).Locate(mismatched)==null,"Large pan invented a local match");
        foreach(var step in plan.Steps)Console.WriteLine($"Step {step.Center} R{string.Join(',',step.Targets)} {string.Join(',',step.Extras)}");
        foreach(var image in new[]{first,last}){
            var correct=image==first?nineOffset:twelveOffset;
            foreach(var shift in new[]{Point.Empty,new Point(-12,8),new Point(35,-25)}){
                var offset=Point.Add(correct,(Size)shift);
                var probe=MotionProbe.Create(map,offset,run.Placed.Take(image==first?9:12).ToArray(),image.Size)!;
                using var crop=image.Clone(probe.Region,image.PixelFormat);
                var matcher=new Vision(crop,mapScale:probe.Scale);
                var timer=System.Diagnostics.Stopwatch.StartNew();
                var pos=matcher.Locate(probe);
                for(int n=0;n<15;n++)matcher.Locate(probe);
                Console.WriteLine($"Probe {probe.Anchors.Length} expected {correct} offset {pos} {timer.Elapsed.TotalMilliseconds/16:F2}ms");
                Require(pos.HasValue&&DigFrame.Distance(pos.Value,correct)<=2,"Misaligned motion");
                using var empty=new Bitmap(crop.Width,crop.Height);
                Require(new Vision(empty,mapScale:probe.Scale).Locate(probe)==null,"False empty pan");
            }
            var v=new Vision(image);
            var frame=v.ReadCurrent(map,true,image==first?6:3);
            Require(map.OffsetTo(frame)==correct,"Frame translation");
            if(image==first){
                Require(frame.Remaining==6&&v.PlacementRing(new(816,550)).Color==Placement.Green,"Preview or counter");
                var proposal=Point.Subtract(new(955,524),(Size)correct);
                var item=map.Of(Landmark.Currency).Single(m=>m.P==new Point(317,197));
                double distance=DigFrame.Distance(proposal,run.Placed[9]);
                Require(distance<6&&DigPlanner.Blast(proposal,item.P)<.8&&DigPlanner.Blast(run.Placed[9],item.P)<.8,"10 missed currency");
                Console.WriteLine($"PASS Proposed #10 to blue #10 {distance:F2}px, same currency, green preview");
            }else{
                Require(frame.Remaining==null&&!run.Track(frame)&&run.Offset==correct&&run.Plan==plan&&run.Remaining==3,
                    "Tooltip overwrote the confirmed plan");
            }
        }
        Require(plan.Steps.Length==3,"Expected 13-15 after 12");
        var rare=map.Of(Landmark.Rare).Single(m=>m.P==new Point(417,324));
        foreach(int id in new[]{7,8}){
            double apart=DigPlanner.Reach(run.Stones[id-1].P,rare.P);
            double maxDistance=1+2*run.RadiusFactor*Math.Max(DigPlanner.RadiusX/DigPlanner.ReachX,DigPlanner.RadiusY/DigPlanner.ReachY);
            Require(apart>maxDistance,"Possible last two hits, reconsider detour");
            Console.WriteLine($"R{id} to rare {apart:F3} vs maximum {maxDistance:F3} for #14 and #15 at radius {run.RadiusFactor}");
        }
        var stable=DigOverlay.MapLabels(map,run.Stones,Point.Empty,plan,run.Placed.ToArray()).ToArray();
        foreach(var pan in new Point[]{nineOffset,twelveOffset,new(-270,590)})
            Require(stable.SequenceEqual(DigOverlay.MapLabels(map,run.Stones,pan,plan,run.Placed.ToArray())),"Labels shifted relative to ring");
        foreach(int h in new[]{720,768,900,1440}){
            using var scaled=new Bitmap(basis,new Size(h*16/9,h));
            var probe=MotionProbe.Create(map,new(18,-10),[],scaled.Size)!;
            using var area=scaled.Clone(probe.Region,scaled.PixelFormat);
            var motion=new Vision(area,mapScale:probe.Scale).Locate(probe);
            Console.WriteLine($"Scaled {h} expected 0,0 offset {motion}");
            Require(motion.HasValue&&DigFrame.Distance(motion.Value,Point.Empty)<=3,"Scaled motion");
        }
        // Render both states on the same unmarked map. Its original 15 is
        // from before placement, so cover it in the test window as well.
        using var overlay=new DigOverlay{Opacity=.01,BackgroundImage=basis,BackgroundImageLayout=ImageLayout.None};
        overlay.Controls.Add(new System.Windows.Forms.Label{Text="Test  ·  Sayaç kapalı",Bounds=new(1170,919,210,38),
            BackColor=Color.FromArgb(20,18,16),ForeColor=Color.White,TextAlign=ContentAlignment.MiddleCenter});
        void Render(string name){
            overlay.Present(new(Point.Empty,basis.Size),run,DigStage.Lost,Book.Seed);
            overlay.ProjectPins(Point.Empty);
            Application.DoEvents();overlay.Refresh();Game.DwmFlush();save(overlay,name);
        }
        run.Plan=null;Render("twelve-without-plan");
        run.Plan=plan;Render("twelve");
        Require(overlay.VisiblePlan==plan&&overlay.Trail.Count==12&&overlay.PinsAligned,"Lost remaining markers");
        overlay.ProjectPins(null);
        Require(!overlay.PinsAligned&&overlay.VisiblePlan==plan,"Unsafe projection");
        overlay.ProjectPins(twelveOffset);
        Require(overlay.PinsAligned&&overlay.ShownOffset==twelveOffset&&overlay.Trail.Count==12,"Reacquire");
        Require(run.Track(new Vision(last).ReadCurrent(map,true,3) with{Remaining=3})&&run.Plan==plan,"Resume after tooltip");
        Console.WriteLine("PASS 12 placed + 13-15 visible with tooltip, pause, reacquire, resume");
        overlay.Hide();
        Dashboard.TestCoveredCounter(folder,twelve,run);
        CheckLinks(pick);
    }

    static void CheckLinks(RecipePick pick)
    {
        DigPlan Trial(int y,double? price,double radius=1){
            var trial=new Expedition{RadiusFactor=radius};
            trial.Review(new([new(Landmark.Detonator,new(500,500)),new(Landmark.Remnant,new(575,y)),
                new(Landmark.Remnant,new(725,500)),new(Landmark.Remnant,new(987,850))],3,1920));
            Require(trial.Accept(),"Bridge approval");
            trial.RadiusFactor=radius;
            for(int i=0;i<trial.Stones.Length;i++)
                trial.Readings[i+1]=new(i+1,[pick with{Chaos=trial.Stones[i].X==575?price:9}]);
            var test=DigPlanner.Build(trial);
            var previous=trial.Origin;
            Require(test.Steps.Length==3&&test.Steps[^1].Targets.Length==1,"Dropped destination");
            foreach(var step in test.Steps){
                Require(DigPlanner.Reach(previous,step.Center) is >=.09 and <=1,"Broken chain");
                foreach(int id in step.Targets)Require(DigPlanner.Blast(step.Center,trial.Stones[id-1].P)<=radius,"Missed target");
                previous=step.Center;
            }
            return test;
        }
        var improved=Trial(528,.30);
        Require(improved.Steps[0].Targets.Length==1&&improved.Decisions.Any(d=>d is {Charge:1,Reason:DigReason.OnWay})&&
            Math.Abs(improved.Value-9.3)<.001&&improved.Waves==6,"No free Remnant on empty link");
        var bend=Trial(537,.30);
        Require(bend.Included.Length==2&&bend.Steps[1].Center.Y>500,"Neighbouring bridge failed");
        Console.WriteLine($"PASS two linked shifts {bend.Steps[0].Center} / {bend.Steps[1].Center}, unchanged destination {bend.Steps[2].Center}");
        Require(Trial(580,.30).Included.Length==1&&Trial(528,null).Included.Length==1&&
            Trial(528,.05).Included.Length==1&&Trial(550,.30,.8).Included.Length==1,"Unsafe detour");
        Console.WriteLine($"PASS Nearby positive Remnant at {improved.Steps[0].Center} without extra charge, price and waves updated. Range, loss, radius and missing price respected");
    }
    internal static Point WithTwelve(Expedition run)
    {
        // The overlay hides the in-game bomb dots. Supply the confirmed blue
        // centres as history, never as evidence that the count just advanced.
        Point[] centers=[new(1157,682),new(1111,664),new(1076,611),new(1141,581),new(1126,526),
            new(1119,485),new(1093,435),new(1038,416),new(994,380),new(912,373),new(860,413),new(808,450)];
        var offset=new Point(595,174);
        run.Placed.AddRange(centers.Select(p=>Point.Subtract(p,(Size)offset)));
        run.PlacedRadius.AddRange(centers.Select((_,i)=>i==9?.8:1));
        run.Remaining=3;run.Origin=run.Placed[^1];
        double[] prices=[2.5,.572,1.47,.378,1,10.56,.33,.056,.428,.572,1,.428,1,.596];
        var pick=new RecipePick(new(new(45,120,455,41),"",1,false,1,Recipe:true),1,"Test",3,null,9);
        for(int i=0;i<prices.Length;i++)
            run.Readings[i+1]=new(i+1,[pick with{Chaos=prices[i],Waves=i==7?4:3}]);
        return offset;
    }
}

sealed partial class Dashboard
{
    internal static void TestCoveredCounter(string folder,string file,Expedition run)
    {
        using var mock=new Form{FormBorderStyle=FormBorderStyle.None,Opacity=.01,ShowInTaskbar=false,
            StartPosition=FormStartPosition.Manual,Location=Point.Empty,ClientSize=new(1919,1079)};
        mock.Show();Application.DoEvents();
        using var app=new Dashboard(true,new Prices(folder)){Opacity=.01,ShowInTaskbar=false};
        app.Show();Application.DoEvents();
        app.digOverlay.Opacity=.01;
        var source=new Replay(mock.Handle,[file]);
        app.Source=source;app.lastGame=mock.Handle;app.active=true;app.deskMode=false;app.ExpeditionHelp.Checked=true;
        var box=app.digBounds=Game.Bounds(mock.Handle);
        app.dig=run;app.tracking=true;
        var original=run.Plan;
        app.digOverlay.Present(box,run,DigStage.Route,Book.Seed);
        void Sample(){
            app.trackDue=0;app.TickDig(box);
            long deadline=app.Now+6000;
            while(app.trackingBusy&&app.Now<deadline){Application.DoEvents();Thread.Sleep(10);}
            if(app.trackingBusy||!app.digOverlay.Visible||app.digOverlay.Trail.Count!=12||
                app.digOverlay.VisiblePlan!=original||original?.Steps.Length!=3)
                throw new InvalidOperationException("Live guide lost the suffix with a covered counter");
        }
        for(int i=0;i<4;i++)Sample();
        if(app.digOverlay.Stage!=DigStage.Lost)throw new InvalidOperationException("Missing verification hint");
        for(int i=0;i<2;i++){source.Tab=true;app.TickDig(box);source.Tab=false;app.TickDig(box);}
        Sample();
        Console.WriteLine("PASS tooltip for 4 updates and TAB close/reopen in the shortcut loop, 12+3 preserved");
    }
}
