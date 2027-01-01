namespace Kisiler;

static partial class ExpeditionChecks
{
    internal static void Sites(string clean,string marked,Action<DigOverlay,string> save)
    {
        Ui.English=false;
        using var image=new Bitmap(clean);
        using var annotated=new Bitmap(marked);
        var reader=new Vision(image);
        var first=reader.ReadDig(survey:true);
        var second=reader.ReadDig(review:true);
        var tagged=new Vision(annotated).ReadDig(review:true);
        foreach(var f in new[]{first,second,tagged})
            Require(f.Remaining==5&&f.LeftCount==5&&f.Triggers().Length==2&&f.Of(Landmark.Remnant).Length==8,
                $"Two sites and HUD counters expected, got {f.LeftCount} / {f.Remaining}");
        var run=new Expedition();
        using var overlay=new DigOverlay{Opacity=.01,BackgroundImage=image,BackgroundImageLayout=ImageLayout.Stretch};
        void Show(string label,DigStage stage,int w=1919,int h=1079){
            overlay.Present(new(0,0,w,h),run,stage,Book.Seed);
            Application.DoEvents();overlay.Refresh();Game.DwmFlush();save(overlay,label);
            Console.WriteLine(label+" "+string.Join(" / ",overlay.Describe().Select(r=>r.Text)));
        }
        run.Review(second.Verify(first)??second);
        Show("review",run.Draft!=null?DigStage.Review:run.Partial!=null?DigStage.Incomplete:DigStage.Error);
        Require(run.Partial?.NeedsChoice==true&&!run.Accept(),"Merged sites");
        var a=new Point(326,225);
        var b=new Point(774,666);
        var boundary=second with{Marks=[..second.Marks,new(Landmark.Remnant,new(550,446))]};
        Require(boundary.SelectSite(a) is {NeedsChoice:true,AmbiguousSplit:true},"Border stone assigned by guessing");
        var pick=new RecipePick(new(new(45,120,455,41),"",1,false,1,Recipe:true),1,"Test",2,"Bond",3);
        foreach(var p in new[]{a,b}){
            run=new Expedition();
            var frame=second.SelectSite(p).Verify(first.SelectSite(p))!;
            string name=p==a?"A":"B";
            var other=tagged.SelectSite(p==a?b:a);
            Require(frame.Site?.Letter==name&&frame.Regular&&frame.Valid&&frame.Remaining==5&&
                frame.Of(Landmark.Remnant).Length==4&&frame.OffsetTo(other)==null,"Incorrect partition "+name);
            Require(frame.OffsetTo(tagged.SelectSite(p))==Point.Empty,"Annotation changed detection");
            var live=reader.ReadCurrent(frame,true,5);
            Require(frame.OffsetTo(live)==Point.Empty&&live.Of(Landmark.Remnant).Length==4,"Tracking mixed sites");
            run.Review(frame);
            Show(name+"-review",DigStage.Review);
            Require(run.Accept()&&run.Stones.Length==4&&run.Initial==5&&!run.CanRoute,"Unscanned route "+name);
            Show(name+"-ready",DigStage.Ready);
            Require(run.Identify(live,other.Of(Landmark.Remnant)[0].P,true,true)==0,"Foreign point");
            for(int i=0;i<4;i++){
                Require(DigPlanner.Build(run).Steps.Length==0,"Partial route "+name);
                var option=pick with{Waves=i==3?7:2,Rune=i==0?"Opulent":i==3?null:"Bond"};
                Require(run.Record(frame,[option],run.Stones[i].P)==i+1,"Missing book");
            }
            run.Plan=DigPlanner.Build(run);
            Require(run.Plan.Steps.Length is >0 and <=5&&run.Plan.Included.Length==4&&
                run.Plan.Steps.All(s=>DigFrame.Distance(s.Center,p)<175)&&run.Plan.Value==12,"Cross-site plan "+name);
            Show(name+"-route",DigStage.Route);
            Show(name+"-narrow",DigStage.Route,1280,720);
            Require(overlay.ClientRectangle.Contains(Rectangle.Ceiling(overlay.PanelBounds)),"Panel clipped");
            var clipped=second with{LeftCount=null,Marks=second.Marks.Where(m=>
                m.Kind!=Landmark.Detonator||DigFrame.Distance(m.P,p)<5).ToArray()};
            run.Review(clipped.Verify(clipped)!);
            Require(!run.Accept()&&run.Partial?.Site?.Letter==name&&run.Readings.Count==4&&run.Stones.Length==4,
                "Clipped review silently merged sites");
            run.Dismiss();
            Require(run.CanRoute&&run.Map!.Site?.Letter==name,"Failed review lost active site");
            var firstBomb=new Marker(Landmark.Bomb,run.Plan.Steps[0].Center);
            var foreign=new Marker(Landmark.Bomb,other.Of(Landmark.Remnant)[0].P);
            foreach(bool left in new[]{false,true}){
                var changed=second with{LeftCount=left?4:5,Remaining=left?5:4};
                var away=(changed with{Marks=[..second.Marks,foreign]}).ForTracking(frame,5);
                Require(run.Track(away)&&run.Remaining==5&&run.Placed.Count==0,"Other charge consumed");
                var here=(changed with{Marks=[..second.Marks,firstBomb]}).ForTracking(frame,5);
                Require(run.Track(here)&&run.Remaining==4&&run.Placed.SequenceEqual([firstBomb.P]),"Missed own charge");
                var both=(second with{Remaining=4,LeftCount=4,Marks=[..second.Marks,firstBomb,foreign]}).ForTracking(frame,4);
                Require(run.Track(both)&&run.Placed.Count==1&&both.Of(Landmark.Bomb).Length==1,"Two charges mixed");
                Require(run.Track(away)&&run.Placed.Count==0,"Site undo");
                run.Plan=DigPlanner.Build(run);
            }
        }
        // Mirror two equally reachable stones. The receiving waves, not the R
        // number or a fixed 'longest last' rule, should break the tie.
        var symmetric=new DigFrame([new(Landmark.Detonator,new(500,500)),new(Landmark.Remnant,new(464,466)),
            new(Landmark.Remnant,new(536,466))],2,1920){Regular=true};
        DigPlan Order(RecipePick one,RecipePick two){
            var e=new Expedition();e.Review(symmetric);Require(e.Accept(),"Ordering fixture");
            e.Record(symmetric,[one],e.Stones[0].P);e.Record(symmetric,[two],e.Stones[1].P);
            return DigPlanner.Build(e);
        }
        var strong=pick with{Rune="Opulent",Waves=7};
        var neutral=pick with{Rune=null};
        var early=Order(neutral,strong);
        var late=Order(strong with{Rune=null},pick);
        Require(early.Included.SequenceEqual([2,1])&&early.Decisions[1].Supplies=="Opulent"&&
            late.Included.SequenceEqual([2,1])&&late.Decisions[0].BoostedWaves==7&&early.Value==late.Value,
            "Crown and wave priority");
        Require(Order(pick,pick).Decisions.Count(d=>d.Supplies!=null)==1,"Duplicate rune");
        var wisdom=Order(neutral with{Waves=7},pick with{Rune="Wisdom"});
        Require(wisdom.Decisions[1] is {Charge:1,Supplies:"Wisdom",BoostedWaves:0}&&
            wisdom.Decisions[0].BoostedWaves==7&&wisdom.Value==6,"Wisdom should favour later XP without changing the price");
        Console.WriteLine("PASS Wisdom transfer rewards later waves only, preserving recipe prices");
        var choices=new Expedition();choices.Review(symmetric);Require(choices.Accept(),"Choice fixture");
        var crown=neutral with{Row=2,Rune="Opulent",Chaos=2.85};
        choices.Record(symmetric,[neutral,crown],choices.Stones[0].P);
        choices.Record(symmetric,[neutral with{Waves=7}],choices.Stones[1].P);
        var recommended=DigPlanner.Build(choices);
        Require(recommended.Decisions[0] is {Charge:1,Row:2,Supplies:"Opulent",Suggested:true}&&
            recommended.Decisions[1].BoostedWaves==7&&Math.Abs(recommended.Value-5.85)<.001&&
            choices.Readings[1].ClickedRow==null,"Crown must improve a subsequent burst without changing a user choice");
        choices.DisableTransfer=true;
        var off=DigPlanner.Build(choices.Snapshot());
        var offManual=DigPlanner.Evaluate(choices,recommended.Steps.Select(s=>s.Center).ToArray(),[],[])!;
        foreach(var result in new[]{off,offManual})
            Require(result.Decisions.All(d=>d.Row==1&&d.Supplies==null&&d.BoostedWaves==0)&&result.Value==6,
                "Atlas suppression changed price or propagated a rune");
        choices.DisableTransfer=false;
        choices.Plan=recommended;
        var hit=symmetric with{Remaining=1,Marks=[..symmetric.Marks,new(Landmark.Bomb,recommended.Steps[0].Center)]};
        Require(choices.Track(hit)&&DigPlanner.Build(choices).Decisions[0] is {Row:2,Reason:DigReason.Placed}&&
            choices.Track(symmetric)&&choices.Readings[1].PlacedRow==null,"Placed recommendation or undo");
        choices.Readings[1].ClickedRow=1;
        Require(DigPlanner.Build(choices).Decisions[0] is {Row:1,Supplies:null,Suggested:false},"Ignored clicked reward");
        choices.Readings[1]=new(1,[neutral,crown with{Chaos=.1}]);
        Require(DigPlanner.Build(choices).Decisions[0].Row==1,"Sacrificed valuable reward");
        choices.Readings[1]=new(1,[neutral,crown]);
        choices.Stones[1]=choices.Stones[0] with{P=new(470,468)};
        choices.Remaining=1;
        var shared=DigPlanner.Build(choices);
        Require(shared.Included.Length==2&&shared.Decisions.All(d=>d.Supplies==null&&d.BoostedWaves==0&&d.Row==1),
            "A shared charge cannot feed itself");
        var pair=choices.Stones;
        var third=new Marker(Landmark.Remnant,new(534,468));
        var geometry=new DigFrame([symmetric.Of(Landmark.Detonator).Single(),..pair,third],2,1920){Regular=true};
        var group=Expedition.Restore(geometry,[..pair,third],2,[],[],1,
            [new(1,[strong]),new(2,[strong]),new(3,[neutral])],null);
        var replay=DigPlanner.Evaluate(group,[new Point(467,468),third.P],[],[])!;
        Require(replay.Decisions.Count(d=>d.Supplies!=null)==1&&replay.Decisions[2].BoostedWaves>0&&
            replay.Decisions.Take(2).All(d=>d.BoostedWaves==0),"Edited shared crown duplicated or fed itself");
        Console.WriteLine("PASS Atlas transfer switch, automatic and manual rows, simultaneous duplicate crowns");
        Console.WriteLine("PASS alternative rows, clicked reward, duplicate and shared crowns, placed row and undo");
        Console.WriteLine("PASS clean and marked A/B, 4+4 books, 5+5 charges, undo and propagation order");
    }
}
