namespace Kisiler;

static partial class ExpeditionChecks
{
    internal static void Trail(string[] nine,string[] fourteen,string preview,Action<DigOverlay,string> save)
    {
        Ui.English=false;
        using var image=new Bitmap(preview);
        using var basis=new Bitmap(fourteen[1]);
        var map=new Vision(basis).ReadDig();
        var seen=new Vision(image);
        var fast=seen.ReadCurrent(map,true,18);
        var full=seen.ReadDig(true);
        Console.WriteLine($"18 preview, fast {map.OffsetTo(fast)}, full {map.OffsetTo(full)}, count {fast.Remaining}, marks {fast.Marks.Length}, bombs {full.Of(Landmark.Bomb).Length}");
        Require(fast.Remaining==18&&full.Remaining==18&&full.Of(Landmark.Bomb).Length==0&&
            map.OffsetTo(fast) is Point a&&map.OffsetTo(full) is Point b&&DigFrame.Distance(a,b)<4,"Preview moved or counted");
        // Pointers sampled near the centre of the clipped arc. A still has no cursor metadata.
        foreach(var p in new Point[]{new(885,912),new(887,880),new(881,843),new(901,889)})
            Require(seen.PlacementRing(p) is {Color:Placement.Green,Radius:>=370 and <=440},"Clipped placement "+p);
        Require(seen.PlacementRing(new(958,520)).Color==Placement.Unknown&&
            seen.PlacementRing(Point.Empty).Color==Placement.Unknown,"Arc away from pointer");
        using var start=new Bitmap(nine[0]);
        using var placedImage=new Bitmap(nine[3]);
        using var panned=new Bitmap(nine[4]);
        var initial=new Vision(start).ReadDig();
        var placed=new Vision(placedImage).ReadCurrent(initial,true,15);
        var moved=new Vision(panned).ReadCurrent(initial,true,14);
        var run=new Expedition();run.Review(initial);Require(run.Accept(),"Initial map");
        Book display=Book.Seed;
        var option=new RecipePick(new(new(45,120,455,41),"",1,false,1,Recipe:true),1,"Trial",2,null,1);
        for(int id=1;id<=run.Stones.Length;id++)run.Readings[id]=new(id,[option]);
        Require(run.Track(placed)&&run.Placed.Count==1,"No real charge");
        Console.WriteLine($"15 -> 14 real placement {run.Placed[0]} offset {run.Offset} detonator {initial.Of(Landmark.Detonator)[0].P}");
        using var overlay=new DigOverlay{Opacity=.01,BackgroundImageLayout=ImageLayout.Stretch};
        void Show(string name,Bitmap background,DigStage stage,int width=1919,int height=1079){
            overlay.BackgroundImage=background;
            overlay.Present(new(0,0,width,height),run,stage,display);
            Application.DoEvents();overlay.Refresh();Game.DwmFlush();save(overlay,name);
            Require(overlay.Trail.SequenceEqual(run.Placed)&&overlay.ShownOffset==run.Offset,name+" stale trail");
            Require(overlay.ClientRectangle.Contains(Rectangle.Ceiling(overlay.PanelBounds)),name+" clipped");
            Console.WriteLine(name+" "+overlay.Describe()[0].Text);
        }
        run.Plan=DigPlanner.Build(run);
        Show("placed",placedImage,DigStage.Route);
        Require(run.Track(moved),"Panned frame");
        Show("moved",panned,DigStage.Route);
        Show("lost",panned,DigStage.Lost);
        Show("narrow",panned,DigStage.Route,1280,720);
        Require(run.Initial==15&&run.Remaining==14&&!run.Track(placed with{Remaining=15})&&
            run.Placed.Count==1,"Stale count cleared a visible charge");
        var ids=run.Stones;
        var offset=initial.OffsetTo(placed)!.Value;
        var hidden=Point.Add(ids[0].P,(Size)offset);
        run.Review(placed with{Marks=[..placed.Marks.Where(m=>DigFrame.Distance(m.P,hidden)>5),
            new(Landmark.Player,hidden)]});
        Require(run.Accept()&&run.Complete&&run.Stones.Length==ids.Length&&run.Placed.Count==1&&
            ids.Select(m=>Point.Add(m.P,(Size)offset)).SequenceEqual(run.Stones.Select(m=>m.P)),
            "Reapproval renumbered a covered stone");
        Console.WriteLine("PASS real placement, pan, reapproval with occlusion, stale count and narrow trail");

        var prices=new Prices();display=prices.Load(prices.Current());
        run=new Expedition();run.Review(map);
        Require(run.Accept()&&run.Initial==18&&run.Stones.Length==14,"Second map");
        for(int i=2;i<fourteen.Length;i++){
            using var bookImage=new Bitmap(fourteen[i]);
            var v=new Vision(bookImage,display);
            var picks=RecipePick.Read(v,v.Scan(),display);
            Require(run.Record(v.ReadBookMap(map,picks),picks,Point.Empty)==i-1,"Book "+(i-1));
        }
        Require(run.Track(fast with{Preview=seen.PlacementRing(new(887,880))})&&run.Placed.Count==0&&
            run.Placement==Placement.Green&&run.Remaining==18,"Preview consumed a charge");
        var original=run.Plan=DigPlanner.Build(run);
        Require(original.Steps.Length>=5,"No route for trail replay");
        var points=original.Steps.Select(s=>s.Center).ToList();
        // Exercise the image reader too. Replay the observed marker from the
        // smaller map and synthetic counter strokes on a disposable test frame.
        var marker=placed.Of(Landmark.Bomb).Single();
        var sample=new Rectangle(marker.X-7,marker.Y-7,15,15);
        var replay=run.Snapshot();
        using(var synthetic=new Bitmap(basis)){
            foreach(var (n,digit) in new (int,int[])[]{(17,[31,31,3,6,6,12,12,12,8]),(16,[7,12,24,30,27,17,17,27,14])}){
                using(var g=Graphics.FromImage(synthetic)){
                    var at=points[17-n];
                    g.DrawImage(placedImage,new Rectangle(at.X-7,at.Y-7,15,15),sample,GraphicsUnit.Pixel);
                    int x=synthetic.Width/2+327,y=synthetic.Height-141;
                    g.FillRectangle(Brushes.Black,x-16,y-8,32,16);
                    void Stroke(int left,int[] rows){
                        for(int j=0;j<9;j++)for(int i=0;i<5;i++)
                            if((rows[j]&(16>>i))!=0)g.FillRectangle(Brushes.White,left+i,y-4+j,1,1);
                    }
                    Stroke(x-6,[3,15,11,3,3,3,3,3,3]);Stroke(x+1,digit);
                }
                var frame=new Vision(synthetic).ReadCurrent(map,true,replay.Remaining);
                Require(frame.Remaining==n&&replay.Track(frame)&&replay.Placed.Count==18-n&&
                    DigFrame.Distance(replay.Origin,points[17-n])<4,"Synthetic image marker "+n+
                    $" read {frame.Remaining}, found {frame.Of(Landmark.Bomb).Length}");
            }
        }
        Console.WriteLine("PASS simulated OCR 18 -> 17 -> 16 using an observed marker");
        // If market prices shorten the recommendation, still test counter zero.
        while(points.Count<18)points.Add(new(points[^1].X,points[^1].Y+35));
        DigFrame After(int count,int dx=0){
            var markers=map.Marks.Concat(points.Take(count).Reverse().Select(p=>new Marker(Landmark.Bomb,p)));
            return map with{Remaining=18-count,Marks=markers.Select(m=>m with{P=new(m.X+dx,m.Y)}).ToArray()};
        }
        void Advance(int count,int dx=0){
            var frame=After(count,dx);
            Require(run.Track(frame)&&run.Track(frame)&&run.Placed.SequenceEqual(points.Take(count))&&
                run.PlacedRadius.Count==count&&run.Remaining==18-count&&run.Offset.X==dx,"Advance "+count);
            if(count<=original.Steps.Length)
                Require(run.Plan!=null&&run.Plan.Steps.SequenceEqual(original.Steps.Skip(count))&&
                    run.Plan.Decisions.All(d=>d.Charge==null||d.Charge>count||d.Reason==DigReason.Placed),
                    "Future steps or decision numbers changed at "+count);
            else Require(run.Plan is {Steps.Length:0},"Extra charge generated another route");
        }
        Advance(1);
        Require(!run.Track(After(2) with{Remaining=15})&&run.Placed.Count==1&&run.Remaining==17,
            "Partial two-charge update");
        Advance(3,71);
        Require(!run.Track(After(3) with{Remaining=null})&&!run.Track(After(3) with{Remaining=18})&&
            !run.Track(After(3) with{Remaining=0})&&!run.Track(initial)&&run.Placed.Count==3,"False reset or finish");
        Advance(4);Advance(5);
        Show("five",basis,DigStage.Route);
        Require(overlay.Describe()[0].Text.StartsWith("6 / 18"),"Wrong step after five placements");
        Require(!run.Track(After(0,-930))&&run.Placed.Count==5,"Offscreen markers treated as undo");
        run.Review(After(5) with{Remaining=18});
        Require(!run.Accept()&&run.Placed.Count==5&&run.Remaining==13,"F9 accepted conflicting undo");
        Require(run.Track(After(4))&&run.Placed.SequenceEqual(points.Take(4))&&run.Origin==points[3],"Undo suffix");
        Require(run.Plan!.Steps.SequenceEqual(original.Steps.Skip(4)),"Undo moved the rest of the plan");
        for(int i=5;i<=6;i++)Advance(i);
        // First the HUD decrements while the seventh marker is still under
        // an effect. Then the player pans after it becomes visible.
        var previewPlan=run.Plan!;
        Require(previewPlan.Steps.Length>1&&!run.Track(After(6) with{Remaining=11})&&
            run.Placed.Count==6&&run.Remaining==12,"Seventh charge guessed from HUD");
        Show("waiting-seven",basis,DigStage.Lost);
        Require(overlay.VisiblePlan==previewPlan&&overlay.Trail.Count==6,"Lost points after six");
        Advance(7);
        var sevenPlan=run.Plan!;
        Require(!run.Track(After(7) with{Remaining=null}),"Unreadable count accepted");
        Show("seven",basis,DigStage.Lost);
        Require(overlay.VisiblePlan==sevenPlan&&overlay.Trail.Count==7&&
            sevenPlan.Steps.SequenceEqual(original.Steps.Skip(7)),"Lost points after seven");
        // Replay a visible marker under the transparent guide.
        using(var covered=new Bitmap(basis)){
            var at=points[6];
            using(var game=Graphics.FromImage(covered))
                game.DrawImage(placedImage,new Rectangle(at.X-7,at.Y-7,15,15),sample,GraphicsUnit.Pixel);
            overlay.BackgroundImage=covered;
            overlay.Refresh();Game.DwmFlush();
            using var withGuide=new Bitmap(basis.Width,basis.Height);
            overlay.DrawToBitmap(withGuide,new Rectangle(Point.Empty,withGuide.Size));
            var detected=new Vision(withGuide).ReadDig(tracking:true);
            Require(detected.Of(Landmark.Bomb).Any(b=>DigFrame.Distance(b.P,at)<=3)&&
                map.OffsetTo(detected)!=null,"Guide obscured marker seven or alignment");
            overlay.BackgroundImage=basis;
        }
        Advance(8,33);
        Console.WriteLine("PASS delayed marker 7, lost counter after 7, visible route and marker through overlay, pan to 8");
        for(int i=9;i<=18;i++)Advance(i);
        run.Plan=null;
        Show("finish",basis,DigStage.Finish);
        var empty=new Expedition();empty.Review(After(18));
        Require(!empty.Accept(),"Started a fresh session with zero remaining");
        run.Review(After(18,23));
        Require(run.Accept()&&run.Placed.Count==18&&run.Initial==18&&run.Complete,"Cannot review at zero");
        run.Review(After(18));Require(run.Accept(),"Could not return from a pan at zero");
        Require(run.Track(After(17))&&run.Remaining==1&&run.Placed.SequenceEqual(points.Take(17)),"Undo after zero");
        Require(run.Track(After(18))&&run.Remaining==0&&run.Placed.Count==18,"Replace last charge");
        Console.WriteLine("PASS 14 books, clipped green arc, simulated 18 placements, lost frames, repeat, pan, undo, zero and recovery");
    }
}
