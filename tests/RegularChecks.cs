namespace Kisiler;

static partial class ExpeditionChecks
{
    internal static void Regular(string path,Action<DigOverlay,string> save)
    {
        Ui.English=false;
        using var image=new Bitmap(path);
        var reader=new Vision(image);
        var first=reader.ReadDig(survey:true);
        var frame=reader.ReadDig(review:true).Verify(first)??first;
        var live=reader.ReadCurrent(frame,true,frame.Remaining);
        Console.WriteLine($"{frame.Area} {frame.Remaining} {frame.Edges} {frame.Valid} live={frame.OffsetTo(live)}");
        foreach(var m in frame.Marks)Console.WriteLine($"{m.Kind} ({m.X},{m.Y}) {m.Confidence:F3}");
        foreach(var m in reader.ReadDig().Of(Landmark.Player))Console.WriteLine($"Player ({m.X},{m.Y}) {m.Confidence:F3}");
        var run=new Expedition();run.Review(frame);
        using var overlay=new DigOverlay{Opacity=.01,BackgroundImage=image,BackgroundImageLayout=ImageLayout.Stretch};
        void Show(string label,DigStage stage,int w=1919,int h=1079){
            overlay.Present(new(0,0,w,h),run,stage,Book.Seed);
            Application.DoEvents();overlay.Refresh();Game.DwmFlush();save(overlay,label);
            Console.WriteLine(label+" "+string.Join(" / ",overlay.Describe().Select(r=>r.Text)));
        }
        Show("review",run.Draft!=null?DigStage.Review:run.Partial!=null?DigStage.Incomplete:DigStage.Error);
        Require(frame.Regular&&run.Accept()&&!run.CanRoute&&!run.Complete,"Books bypassed");
        Show("ready",DigStage.Ready);
        var pick=new RecipePick(new(new(45,120,455,41),"",1,false,1,Recipe:true),1,"Test",2,null,3);
        for(int i=0;i<run.Stones.Length;i++){
            Require(!run.CanRoute&&DigPlanner.Build(run).Steps.Length==0,"Route before all books");
            Require(run.Record(frame,[pick],run.Stones[i].P)==i+1,"Partial scan");
            if(i==1){
                Show("partial",DigStage.Ready);
                Require(overlay.AccessibleDescription!.Contains("2/4 Remnant"),"Stale ready panel");
            }
        }
        Require(run.CanRoute,"Route still blocked after books");
        run.Plan=DigPlanner.Build(run);
        Console.WriteLine("STEPS "+string.Join(" ",run.Plan.Steps.Select(s=>$"{s.Center.X},{s.Center.Y}:R"+string.Join("+R",s.Targets))));
        Show("route",DigStage.Route);
        Show("narrow",DigStage.Route,1280,720);
        Require(overlay.ClientRectangle.Contains(Rectangle.Ceiling(overlay.PanelBounds))&&
            !run.Plan.Steps.Any(s=>overlay.PanelBounds.Contains(s.Center.X*2f/3,s.Center.Y*2f/3)),"Small layout");
        Require(run.Initial==5&&run.Stones.Length==4&&run.Plan.Steps.Length==4&&
            run.Plan.Included.SequenceEqual([1,2,3,4])&&run.Plan.Decisions.All(d=>d.Row==1&&d.Price==3)&&
            run.Plan.Value==12&&run.Plan.Waves==8,"Incorrect priced route");
        Point[] expected=[new(568,402),new(517,403),new(463,395),new(460,437)];
        var points=run.Plan.Steps.Select(s=>s.Center).ToArray();
        var last=run.Origin;
        for(int i=0;i<expected.Length;i++){
            Require(DigFrame.Distance(expected[i],run.Stones[i].P)<3&&DigPlanner.Reach(last,points[i])<=1&&
                DigPlanner.Blast(points[i],expected[i])<.8,"Unsafe geometry at "+i);
            last=points[i];
        }
        // Simulate a pan and replace each covered stone with a confirmed bomb.
        DigFrame Moved(int n){
            var marks=frame.Marks.Where(m=>!run.Stones.Take(n).Contains(m))
                .Concat(points.Take(n).Select(p=>new Marker(Landmark.Bomb,p)));
            return frame with{Remaining=5-n,Marks=marks.Select(m=>m with{P=new(m.X+180,m.Y+10)}).ToArray()};
        }
        for(int i=1;i<=4;i++){
            var next=Moved(i);
            Require(run.Track(next)&&run.Track(next)&&run.Placed.Count==i&&run.Origin==points[i-1]&&
                run.Offset==new Point(180,10),"Hidden stone or drift at "+i);
            run.Plan=DigPlanner.Build(run);
            Require(run.Plan.Steps.Length<=5-i&&run.Plan.Decisions.Count(d=>d.Reason==DigReason.Placed)==i,"Replan "+i);
        }
        Require(!run.Track(Moved(4) with{Area="Other area"})&&run.Track(Moved(3))&&run.Remaining==2,"Wrong area or undo");
        var restored=run.RestoreSite(Moved(3));
        run.Review(restored.Verify(restored)!);
        Require(run.Accept()&&run.CanRoute&&run.Stones.Length==4&&run.Initial==5&&run.Placed.Count==3&&
            run.Readings.ContainsKey(2),"Sparse reapproval lost site");
        var pair=frame with{Regular=false,Marks=[frame.Of(Landmark.Detonator).Single(),..run.Stones.Take(2)
            .Select(m=>m with{P=Point.Subtract(m.P,new Size(180,10))})]};
        var two=new Expedition();two.Review(pair.Verify(pair)!);
        Require(two.Accept()&&!two.CanRoute,"Two-stone approval");
        foreach(var m in two.Stones)Require(two.Record(two.Map!,[pick],m.P)>0,"Small site scan");
        Require(two.CanRoute,"Two-stone gate");
        var obscured=pair with{Remaining=4,Marks=[pair.Marks[0],pair.Marks[2],new(Landmark.Bomb,pair.Marks[1].P)]};
        Require(two.Track(obscured)&&two.Placed.Count==1,"Small site lost first charge");
        var mini=obscured with{Marks=obscured.Marks.Select(m=>m with{P=new(m.X+1240,m.Y-275)}).ToArray()};
        Require(!two.Track(mini),"Placed markers on corner map");
        var both=obscured with{Remaining=3,Marks=[pair.Marks[0],new(Landmark.Bomb,pair.Marks[2].P),obscured.Marks[2]]};
        Require(two.Track(both)&&two.Placed.Count==2&&two.Track(obscured)&&two.Placed.Count==1,"Two covered stones or undo");
        var grand=frame with{Regular=false,Remaining=18};
        var other=new Expedition();other.Review(grand.Verify(grand)!);
        Require(other.Accept()&&!other.CanRoute&&DigPlanner.Build(other).Steps.Length==0,"Grand bypassed books");
        var shortMap=frame with{Regular=false,Remaining=2};
        var shortRun=new Expedition();shortRun.Review(shortMap.Verify(shortMap)!);
        Require(shortRun.Accept()&&!shortRun.CanRoute,"Short map bypassed books");
        foreach(var m in shortRun.Stones)shortRun.Record(shortRun.Map!,[pick],m.P);
        Require(shortRun.CanRoute&&DigPlanner.Build(shortRun).Steps.Length is >0 and <=2,"Fixed five budget");
        Console.WriteLine("PASS Rockpools book gate, safe reach, complete pricing, obscured sites, undo and budgets");
    }
}
