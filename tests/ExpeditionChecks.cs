namespace Kisiler;
static partial class ExpeditionChecks
{
    internal static void Timing(string[] files,string extra)
    {
        using var basis=new Bitmap(files[1]);
        var reference=new Vision(basis).ReadDig();
        var used=new Expedition();used.Review(reference);Require(used.Accept(),"Missing map");
        Console.WriteLine(string.Join(" ",reference.Marks.Select(m=>$"{m.Kind}({m.X},{m.Y})")));
        List<double> times=[],track=[];
        var pixels=new Vision.FrameBuffer();
        long bytes=0;
        foreach(var i in new[]{5,0,1,2,3,4,5,6,7,8,9,10,11,12,13,14}){
            using var source=new Bitmap(i==0?extra:files[i+1]);
            var sw=System.Diagnostics.Stopwatch.StartNew();
            var v=new Vision(source,Book.Seed);
            var init=sw.Elapsed.TotalMilliseconds;
            var hits=v.Scan();
            var scan=sw.Elapsed.TotalMilliseconds;
            var options=RecipePick.Read(v,hits,Book.Seed);
            var frame=v.ReadBookMap(reference,options);
            var matched=used.Identify(frame,Point.Empty,true);
            var total=sw.Elapsed.TotalMilliseconds;
            var delta=reference.OffsetTo(frame)??reference.BookMiniOffset(frame);
            string near="";
            if(delta is Point d){
                Point? player=used.UsedMini?new(frame.Width-142,142):frame.Of(Landmark.Player).FirstOrDefault(m=>m.Confidence>=.9)?.P;
                if(player is Point center)near=string.Join(" ",used.Stones.Select((s,j)=>(j,q:Point.Subtract(Point.Add(s.P,(Size)d),(Size)center)))
                    .Where(t=>Math.Abs(t.q.X)<50&&Math.Abs(t.q.Y)<50).Select(t=>$"R{t.j+1}({t.q.X},{t.q.Y})"));
            }
            if(i==0)Console.WriteLine("Mini "+string.Join(" ",frame.Marks.Select(m=>$"{m.Kind}({m.X},{m.Y})")));
            var mem=GC.GetAllocatedBytesForCurrentThread();
            sw.Restart();
            var live=new Vision(source,reuse:pixels).ReadCurrent(reference,true,reference.Remaining);
            pixels.Clear();
            var observed=reference.OffsetTo(live);
            var ms=sw.Elapsed.TotalMilliseconds;
            bytes+=GC.GetAllocatedBytesForCurrentThread()-mem;
            times.Add(total);track.Add(ms);
            Console.WriteLine($"R{i} -> {matched} {(used.UsedMini?"mini":"TAB")} {near} {string.Join(' ',frame.Strips.Select(s=>$"({s.Offset.X},{s.Offset.Y}){(s.Matches?"+":s.Covered?"?":"-")}"))} F7 {total:F0} (init {init:F0} OCR {scan-init:F0} map {total-scan:F0}) track {ms:F0} shift {observed}");
        }
        static double Median(List<double> samples)=>samples.Skip(2).Order().Skip(6).Take(2).Average();
        Console.WriteLine($"Median F7 {Median(times):F1} ms / track {Median(track):F1} ms / {bytes/track.Count/1024} KiB");
    }
    internal static void Rematch(string[] files,string extra,Action<DigOverlay,string> save)
    {
        using var photo=new Bitmap(extra);
        var view=new Vision(photo,Book.Seed).ReadDig();
        var run=new Expedition();
        void Show(DigStage stage,string name,Bitmap background,Point shift=default,int width=1919,int height=1079){
            using var overlay=new DigOverlay{Opacity=.01,BackgroundImageLayout=ImageLayout.Stretch,BackgroundImage=background};
            overlay.Present(new Rectangle(0,0,width,height),run,stage,Book.Seed,shift);
            Application.DoEvents();overlay.Refresh();Game.DwmFlush();save(overlay,name);
            Require(overlay.ClientRectangle.Contains(Rectangle.Ceiling(overlay.PanelBounds)),name+" clipped");
            if(stage==DigStage.Ready)
                Require(overlay.Describe().Any(l=>l.Text.EndsWith(" R13"))&&overlay.Describe().Any(l=>l.Text.Contains("R1–R12, R14")),"13/14 missing IDs");
            Console.WriteLine(name+" | "+string.Join(" / ",overlay.Describe().Select(x=>x.Text)));
        }
        run.Review(view);
        Show(DigStage.Review,"review",photo);
        Require(run.Accept()&&run.Stones.Length==14,"Reference");
        var atBook=new DigFrame[15];
        var books=new RecipePick[15][];
        for(int n=1;n<=14;n++){
            using var bitmap=new Bitmap(files[n+1]);var vision=new Vision(bitmap,Book.Seed);
            var f=atBook[n]=vision.ReadDig();
            var options=books[n]=RecipePick.Read(vision,vision.Scan(),Book.Seed);
            if(n==13)continue;
            if(run.Record(f,options,Point.Empty)==0)
                Require(run.Record(view,options,run.Stones[n-1].P,true)==n,"Manual fixture binding");
            Require(run.LastRead==n,"Unexpected auto-match R"+run.LastRead+" vs R"+n);
        }
        var before=run.Readings[8];
        Show(DigStage.Ready,"progress",photo);
        Show(DigStage.Ready,"narrow",photo,default,1280,720);
        var offset=view.OffsetTo(atBook[13])!.Value;
        Point projected=Point.Add(run.Stones[7].P,(Size)offset);
        var hidden=view with{Marks=view.Marks.Where(m=>m.Kind!=Landmark.Player).ToArray()};
        Require(run.Identify(view,Point.Empty,true)==13&&run.Identify(hidden,Point.Empty,true)==0,"A hidden player was inferred at R8");
        int result=run.Record(atBook[13],books[13],projected);
        Console.WriteLine($"R13 book, pointer on R8: saved={result} changed={run.RewardChanged}, protected={run.Readings[8]==before}");
        using var page=new Bitmap(files[14]);
        Show(result==0?DigStage.Pair:DigStage.Reward,"conflict",page,offset);
        Require(result==0&&run.Readings[8]==before&&run.PendingBook!=null,"R13 overwrote R8");
        Require(run.Record(view,books[13],Point.Empty)==0&&run.Readings.Count==13,"Repeated F7 guessed the pending stone");
        Require(run.Record(view,books[13],run.Stones[7].P,true)==0&&run.PendingBook?.Id==8&&run.Readings[8]==before,"R8 collision not protected");
        Show(DigStage.Pair,"occupied",photo);
        Require(run.Record(view,books[13],run.Stones[12].P,true)==13&&run.Complete&&run.Readings[8]==before&&
            run.Readings[13].Matches(books[13])&&!run.ConfirmReplacement(),"Failed to fill R13 safely");
        Show(DigStage.Assigned,"complete",photo);
        var other=new Vision(page,Book.Seed).ReadDig();
        Require(view.OffsetTo(other)!=null&&run.Readings[13].Matches(books[13]),"R13 book view isn't on the same map");
        Console.WriteLine("PASS 14/14, R8 preserved, R13 assigned, replacement disarmed");
    }
    static void Require(bool ok,string msg){
        if(!ok)throw new InvalidOperationException(msg);
    }
    internal static void State()
    {
        var map=new DigFrame([new(Landmark.Detonator,new(140,180)),new(Landmark.Remnant,new(230,190)),
            new(Landmark.Currency,new(244,196)),new(Landmark.Remnant,new(360,196))],8,1920);
        var e=new Expedition();
        e.Review(new([],null,1920));
        Require(!e.Accept()&&e.Map==null,"Accepted empty frame");
        e.Review(map);Require(e.Map==null&&!e.Complete,"Approval bypassed");
        e.Dismiss();Require(!e.Accept(),"Dismissed draft accepted");
        e.Review(map);Require(e.Accept(),"Approval failed");
        var option=new RecipePick(new(new(45,120,455,41),"",1,false,1,Recipe:true),1,"A",3,"Opulent",5);
        var other=option with{Row=2,Name="B",Chaos=2,Hit=option.Hit with{Box=new(45,180,455,41)}};
        Require(e.Record(map,[option,other],new(230,190))==1,"Pointer override");
        e.Click(new(90,188));
        Require(e.Readings[1].Pick.Row==2,"Selected row lost");
        Require(e.Record(map,[option,other],new(230,190))==1&&e.Readings.Count==1,"Duplicate");
        e.Record(map,[option],new(360,196));
        Require(e.Complete,"Incomplete");
        var plan=DigPlanner.Build(e);
        Require(plan.Value==7&&plan.Included.Length==2&&plan.Steps.Length<=8&&
            plan.Decisions[0] is {Price:2,Row:2},"Value, chosen row or limit");
        Point bomb=plan.Steps[0].Center;
        e.Plan=plan;
        Require(!e.Track(map with{Remaining=7}),"Unverified placement");
        Require(e.Track(map with{Remaining=7,Marks=[..map.Marks,new(Landmark.Bomb,bomb)]})&&e.Origin==bomb&&
            e.Plan!=null&&e.Plan.Steps.SequenceEqual(plan.Steps.Skip(1)),"Placement changed route");
        e.Review(map with{Remaining=7});
        Require(e.Accept()&&e.Origin==bomb&&e.Initial==8,"Hidden placed marker lost on rescan");
        Require(e.Track(map)&&e.Origin==map.Marks[0].P&&e.Placed.Count==0,"Undo");
        e.Review(map);e.Accept();
        Require(e.Complete&&e.Readings[1].Pick.Row==2,"Progress lost on recapture");
        var keep=e.Readings[2];
        e.Plan=plan;
        Require(e.Record(map,[option with{Hit=option.Hit with{Quantity=null}}],new(230,190))==0&&
            e.Readings[1].Pick==other&&e.Plan==plan,"Unusable refresh replaced a record");
        Require(e.Record(map,[option with{Rune="Time"},other],new(230,190))==0&&e.Readings[1].Pick==other&&e.ConfirmReplacement()&&
            e.Refreshed&&e.RewardChanged&&e.Readings[1].ClickedRow==null&&e.Plan==null,
            "Changed recipe retained stale selection");
        var reroll=option with{Hit=option.Hit with{Quantity=3},Name="New",Waves=6,Rune="Power",Chaos=50};
        Require(e.Record(map,[reroll],new(230,190))==0&&e.ConfirmReplacement()&&e.Readings.Count==2&&e.Readings[2]==keep&&
            e.Remaining==8&&e.Readings[1].Pick==reroll,"Reroll damaged another Remnant");
        var updated=DigPlanner.Build(e);
        Require(updated.Value==55&&updated.Waves==9&&updated.Decisions[0] is {Price:50,Row:1},
            "Reroll reward, reasons or waves were not recalculated");
        Console.WriteLine("PASS refreshed reward, waves and rune, stale selection cleared, other stone preserved");
        var refreshed=Book.Empty("Test") with{Chaos=25};
        refreshed.Items["A"]=new("A",2);
        refreshed.Items["B"]=new("B",.5);
        e.Readings[1]=new(1,[option with{Hit=option.Hit with{Key="A"}},other with{Hit=other.Hit with{Key="B"}}]){ClickedRow=2};
        e.Plan=plan;
        e.Reprice(refreshed);
        Require(e.Plan?.Steps.SequenceEqual(plan.Steps)==true&&e.Plan.Decisions[0] is {Row:2,Price:12.5}&&
            e.Readings[1].Pick.Chaos==12.5&&e.Readings[1].Best.Chaos==50&&
            e.Readings[2].Pick.Chaos==null,"Stale price or lost player choice");
        Require((map with{Area="First"}).OffsetTo(map with{Area="Second"})==null,"Wrong map carried over");
        e.Review(map with{Marks=map.Marks.Select((m,i)=>m with{P=new Point(m.X+i*55,300+i*46)}).ToArray()});
        Require(e.Accept()&&e.Readings.Count==0,"New map reused readings");
        Point[] repeated=[new(642,389),new(681,398),new(765,542),new(804,551)];
        var twins=new DigFrame(repeated.Select(p=>new Marker(Landmark.Remnant,p)).ToArray(),5,1920){
            Strips=[new(new(0,0),true,false),new(new(39,9),false,false)]};
        Require(twins.MatchWorldGroup(repeated)==0,"Repeated world pattern must stay pending");
        var close=new DigFrame([new(Landmark.Detonator,new(204,234)),new(Landmark.Remnant,new(280,200)),
            new(Landmark.Remnant,new(320,200)),new(Landmark.Rare,new(350,250))],8,1920);
        var mini=close with{Marks=close.Marks.Select(m=>m with{P=new(m.X+1478,m.Y-58)}).ToArray()};
        var pairing=new Expedition();
        pairing.Review(close);
        Require(close.OffsetTo(mini)==null&&close.BookMiniOffset(mini)!=null,"Mini used as full frame");
        Require(pairing.Record(mini,[option],new(1758,142))==0&&pairing.Map==null&&pairing.PendingBook==null&&
            pairing.Accept(),"F7 bypassed explicit map approval");
        Require(pairing.Record(mini,[option],Point.Empty)==0&&pairing.PendingBook!=null,"Guessed between neighbouring stones");
        Require(pairing.Record(mini,[option],new(1758,142))==1&&pairing.UsedMini,"Explicit mini pointer failed");
        Require(pairing.Record(mini,[other],Point.Empty)==0&&pairing.Readings[1].Pick==option,"Ambiguous reroll overwrote a reading");
        Require(pairing.Record(close,[other],new(320,200),true)==2&&pairing.Readings[1].Pick==option&&pairing.Complete,
            "Explicit TAB correction replaced the wrong neighbour");
        var near=close with{Marks=[..close.Marks,new(Landmark.Player,new(284,200))]};
        Require(pairing.Record(near,[other],Point.Empty)==0&&pairing.Readings[1].Pick==option&&
            pairing.PendingBook!=null,"Wrong neighbour silently replaced an expensive TAB book");
        var deferred=pairing.PendingBook;
        pairing.Review(close with{Remaining=null});
        Require(pairing.Partial!=null&&pairing.PendingBook==deferred,"Partial F9 discarded pending book");
        pairing.Review(close);
        Require(pairing.PendingBook==deferred&&pairing.Accept()&&pairing.Record(mini,[other],new(1778,142),true)==0,
            "Mini midpoint assigned an ambiguous book");
        Require(pairing.Record(mini,[other],new(1798,142),true)==2&&pairing.UsedMini&&pairing.PendingBook==null,
            "Explicit mini recovery failed");
        Require(pairing.Record(near,[option],Point.Empty)==0&&pairing.PendingBook!=null,"Pending reroll expected");
        pairing.Review(close with{Area="A"});
        Require(pairing.Accept(),"Approve A");
        pairing.ForgetBook();
        Require(pairing.Record(near,[option],Point.Empty)==0&&pairing.PendingBook!=null,"Pending draft expected");
        pairing.Review(close with{Area="B"});
        Require(pairing.PendingBook!=null&&pairing.Readings.Count==2&&pairing.Accept()&&pairing.PendingBook==null&&
            pairing.Readings.Count==0,"Map swap did not respect approval boundary");
        Decisions(option);
        Console.WriteLine("PASS close mini neighbours, explicit pointer, pending book and protected previous reading");
        Console.WriteLine("PASS map approval, retry, row choice, duplicate, placement, undo, new map");
    }

    static void Decisions(RecipePick reward)
    {
        var map=new DigFrame([new(Landmark.Detonator,new(500,500)),new(Landmark.Remnant,new(550,500)),
            new(Landmark.Remnant,new(450,500)),new(Landmark.Remnant,new(800,500))],1,1920);
        var run=new Expedition();run.Review(map);Require(run.Accept(),"Decision fixture");
        Require(DigPlanner.Build(run).Decisions.Length==0,"Reasons shown before all readings");
        DigPlan Compare(double? price,int waves=3){
            run.Readings[1]=new(1,[reward]);
            run.Readings[2]=new(2,[reward with{Chaos=price,Waves=waves}]);
            run.Readings[3]=new(3,[reward with{Chaos=100}]);
            return DigPlanner.Build(run);
        }
        var result=Compare(2);
        Require(result.Decisions is [{Charge:1,Reason:DigReason.Value,Difference:3},
            {Charge:null,Reason:DigReason.Value,Related:1,Difference:3},
            {Charge:null,Reason:DigReason.OutOfReach,Related:4}],"Wrong price comparison or reach");
        Require(Compare(null).Decisions[1].Reason==DigReason.Unpriced&&
            Compare(.05).Decisions[1].Reason==DigReason.LowReturn&&
            Compare(5,5).Decisions[1] is {Reason:DigReason.Waves,Related:2}&&
            Compare(5).Decisions[1].Reason==DigReason.Tie,"Skipped reason incorrect");
        run.Stones[1]=run.Stones[1] with{P=new(558,500)};
        var shared=Compare(2);
        Require(shared.Decisions[0] is {Charge:1,Reason:DigReason.Shared,Related:2}&&
            shared.Decisions[1] is {Charge:1,Reason:DigReason.Shared,Related:1},"Shared charge missed");
        run.Placed.Add(shared.Steps[0].Center);run.PlacedRadius.Add(1);run.Remaining=0;
        Require(DigPlanner.Build(run).Decisions.Take(2).All(r=>r is {Charge:1,Reason:DigReason.Placed}),
            "Placed charges assigned twice");
        Console.WriteLine("PASS decision rows, value, waves, tie, no quote, low return, range, shared and placed charges");
    }

    // Explicit one-shot diagnostic for an attended playtest. Never takes focus, sends inputs
    // or saves a screenshot. Use only on the foreground game, independently of the app.
    internal static void CheckForeground(string? manifest,Action<DigOverlay,string>? save)
    {
        var game=Game.Focused();
        if(game==IntPtr.Zero){Console.WriteLine("SKIP PoE 2 not in foreground");return;}
        var bounds=Game.Bounds(game);
        using var a=Game.CaptureOnce(game,bounds);
        Thread.Sleep(90);
        if(Game.Focused()!=game||Game.Bounds(game)!=bounds){Console.WriteLine("SKIP focus or size changed");return;}
        using var b=Game.CaptureOnce(game,bounds);
        var first=new Vision(a).ReadDig(survey:true);
        var last=new Vision(b).ReadDig(review:true);
        var session=new Expedition();
        if(last.Verify(first) is {} match)session.Review(match);
        Console.WriteLine($"Foreground {bounds.Size}, map review={session.Draft!=null}, Remnants={last.Of(Landmark.Remnant).Length}, Detonators={last.Of(Landmark.Detonator).Length}, placed={last.Of(Landmark.Bomb).Length}, charges={last.Remaining}");
        if(manifest==null||session.Draft==null)return;
        // Cross-check the nine supplied books with the current TAB landmarks. Use a
        // disposable session, never the player's selection or a saved live screenshot.
        var files=File.ReadAllLines(manifest);
        using var known=new Bitmap(files[0]);
        var reference=new Vision(known).ReadDig(review:true);
        var view=session.Draft;
        if(reference.OffsetTo(view) is not Point shift||view.Of(Landmark.Remnant).Length!=9||
           !reference.Of(Landmark.Remnant).All(m=>view.Of(Landmark.Remnant)
                .Any(t=>DigFrame.Distance(t.P,Point.Add(m.P,(Size)shift))<=4))){
            Console.WriteLine("SKIP different or obscured map");return;
        }
        Console.WriteLine($"PASS matched all nine positions to reference at {shift}");
        var storage=new Prices();
        var market=storage.Load(storage.Current());
        Console.WriteLine($"Market cache {market.AsOf:O} stale={market.Old}");
        if(!session.Accept())return;
        for(int i=5;i<=13;i++){
            using var image=new Bitmap(files[i]);
            var vision=new Vision(image,market);
            var picks=RecipePick.Read(vision,vision.Scan(),market);
            var id=session.Record(vision.ReadDig(),picks,Point.Empty);
            if(id!=i-4){Console.WriteLine($"SKIP reference numbering changed at R{i-4}: R{id}");return;}
        }
        var plan=DigPlanner.Build(session);
        Console.WriteLine($"PASS live map + supplied books, route {string.Join(" ",plan.Included)}, steps={plan.Steps.Length}, waves={plan.Waves}, estimate={plan.Value:F2} C, origin={session.Origin}");
        foreach(var id in plan.Included){
            var pick=session.Readings[id].Pick;
            Console.WriteLine($"R{id} row {pick.Row} {pick.Hit.Quantity}x {pick.Name}: {pick.Chaos:F3} C");
        }
        if(save!=null){
            // Render only on the supplied test background. Live game frames stay in memory.
            using var fixture=new Bitmap(files[3]);
            var previous=new Vision(fixture).ReadDig();
            if(!session.Track(previous))return;
            session.Plan=plan;
            using var overlay=new DigOverlay{Opacity=.01,BackgroundImage=fixture,BackgroundImageLayout=ImageLayout.None};
            overlay.Present(new Rectangle(Point.Empty,fixture.Size),session,DigStage.Route,market);
            Application.DoEvents();overlay.Refresh();Game.DwmFlush();
            save(overlay,"Route-market");overlay.Hide();
        }
    }
    // Two full views, then one book per numbered Remnant. The manifest only lives on the test machine.
    internal static void Books(string manifest,Action<DigOverlay,string> save)
    {
        var files=File.ReadAllLines(manifest);
        var prices=new Prices();var market=prices.Load(prices.Current());
        using var mapA=new Bitmap(files[0]);using var mapB=new Bitmap(files[1]);
        var a=new Vision(mapA).ReadDig(survey:true);
        var b=new Vision(mapB).ReadDig(review:true);
        var run=new Expedition();run.Review(b.Verify(a)??throw new Exception("Map views disagree"));
        Require(run.Accept(),"Map incomplete");
        Console.WriteLine($"Market {market.AsOf:O} {market.Chaos:F4} C/Div, map {run.Stones.Length} stones {run.Initial} charges");
        var picture=DeskPicture.Map(mapB,b);
        int sparseMatched=0;
        int mismatches=0,pointed=0;
        for(int i=2;i<files.Length;i++){
            using var bitmap=new Bitmap(files[i]);var vision=new Vision(bitmap,market);
            var hits=vision.Scan();
            var options=RecipePick.Read(vision,hits,market);
            var frame=vision.ReadBookMap(b,options);
            if(files.Length==16&&frame.Strips.Count(s=>s.Matches)==1){
                var offset=b.OffsetTo(frame)??b.BookMiniOffset(frame);
                if(offset!=null){
                    var at=Point.Add(run.Stones[i-2].P,(Size)offset.Value);
                    var sparse=frame with{Marks=frame.Marks.Where(m=>m.Kind==Landmark.Player||
                        m.Kind==Landmark.Remnant&&DigFrame.Distance(m.P,at)<=4).ToArray()};
                    var proof=vision.MatchBookContours(b,sparse,picture);
                    var replay=Expedition.Restore(b,run.Stones,run.Initial,[],[],1,[],null);
                    int id=replay.Identify(proof,Point.Empty,true);
                    Console.WriteLine($"Sparse R{i-1} -> {id}, mini={replay.UsedMini}, registration={proof.BookRegistration!=null}");
                    Require(id==0||id==i-1,"Incorrect outline assignment");
                    if(id>0)sparseMatched++;
                }
            }
            if(files.Length==16&&i-1==13){
                var retry=Expedition.Restore(b,run.Stones,run.Initial,[],[],1,[],null);
                var noBar=frame with{Strips=[]};
                Require(retry.Record(noBar,options,Point.Empty)==0&&retry.PendingBook!=null,"Uncertain R13");
                Require(retry.Record(frame,options,Point.Empty)==13&&retry.PendingBook==null,"Fresh world evidence ignored");
                var obscured=frame with{Marks=frame.Marks.Where(m=>m.Kind!=Landmark.Player).ToArray()};
                Require(run.Identify(obscured,Point.Empty,true)==13,"R13 relative bar layout");
                Require(run.Identify(obscured with{Strips=obscured.Strips.Where(s=>s.Matches).ToArray()},Point.Empty,true)==0,"Single floating bar guessed a player");
                var d=b.OffsetTo(frame)!.Value;
                var target=Point.Add(run.Stones[12].P,(Size)d);
                var covered=frame with{Marks=frame.Marks.Where(m=>DigFrame.Distance(m.P,target)>5).ToArray()};
                Require(run.Identify(covered,Point.Empty,true)==13,"Covered R13 with neighbours and world strip");
                Console.WriteLine("PASS R13 refreshed F7, hidden player, covered icon, ambiguous frame deferred");
            }
            if(i-1 is 5 or 6 or 13&&files.Length==16){
                int adjacent=(i-1) switch{5=>6,6=>5,_=>12};
                Point cursor=Point.Add(run.Stones[adjacent-1].P,(Size)b.OffsetTo(frame)!.Value);
                Require(run.Identify(frame,cursor,true)==0,"A stale pointer overrode the book");
                Require(run.Identify(frame with{Strips=[]},Point.Empty,true)==0,"Guessed without strip evidence");
            }
            int found=run.Record(frame,options,Point.Empty);
            bool mini=run.UsedMini;
            string mode=mini?"mini":"TAB";
            if(found==0&&run.PendingBook!=null){
                // Emulate the user's second F7, pointing at the declared icon on
                // the unobstructed map. Never fix a wrong auto-match silently.
                pointed++;
                found=run.Record(b,options,run.Stones[i-2].P,bindPending:true);
                mode="pointed";
            }
            if(found!=i-1)mismatches++;
            Console.WriteLine($"Book {i-1} => R{found} {mode} | "+
                string.Join(" ; ",options.Select(p=>$"{p.Hit.Quantity}x {p.Name} {p.Chaos:F3}C/{p.Waves}w")));
        }
        if(files.Length==16){
            Require(sparseMatched>=12,"Insufficient sparse matches: "+sparseMatched);
            Console.WriteLine("PASS "+sparseMatched+" single-icon matches verified against the F9 contour");
        }
        Require(mismatches==0,$"{mismatches} uncertain or misplaced books");
        Require(run.Complete&&files.Length==run.Stones.Length+2,"Incomplete book set");
        Console.WriteLine($"PASS {run.Readings.Count-pointed} automatic and {pointed} explicitly assigned books");
        var timer=System.Diagnostics.Stopwatch.StartNew();
        var plan=run.Plan=DigPlanner.Build(run);
        Console.WriteLine($"PLAN {timer.ElapsedMilliseconds} ms: {string.Join(",",plan.Included)} | {plan.Value:F4} C = {plan.Value/market.Chaos:F3} Div | {plan.Waves} waves | {plan.Steps.Length} charges");
        foreach(var row in plan.Decisions){
            var reading=run.Readings[row.Id];
            var pick=reading.Options.Single(p=>p.Row==row.Row);
            Require(row.Price==pick.Chaos&&row.Waves==pick.Waves&&row.Suggested==(reading.ClickedRow==null)&&
                (reading.ClickedRow==null||reading.ClickedRow==row.Row)&&row.Charge.HasValue==plan.Included.Contains(row.Id)&&
                (row.Charge==null||plan.Steps[row.Charge.Value-1].Targets.Contains(row.Id)),"Incorrect panel row R"+row.Id);
            Console.WriteLine($"R{row.Id} #{row.Charge} {pick.Hit.Quantity}x {pick.Name} {pick.Chaos:F4} C, {pick.Waves} waves, {pick.Rune} => {row.Reason} {row.Related} {row.Difference:F3}");
        }
        Require(run.Track(b),"Return to confirmed TAB view");
        Require(plan.Decisions.Length==run.Stones.Length&&plan.Steps.Length<=run.Initial,"Decision count / charges");
        Point from=run.Origin;
        foreach(var step in plan.Steps){
            Require(DigPlanner.Reach(from,step.Center)<=1&&step.Targets.All(id=>
                DigPlanner.Blast(step.Center,run.Stones[id-1].P)<=run.RadiusFactor),"Invalid link or blast estimate");
            from=step.Center;
        }
        Console.WriteLine("STEPS "+string.Join(" ",plan.Steps.Select(s=>$"{s.Center.X},{s.Center.Y}")));
        Console.WriteLine("EXTRAS "+string.Join(" ",plan.Steps.Select((s,i)=>$"{i+1}={string.Join(',',s.Extras)}")));
        using var overlay=new DigOverlay{Opacity=.01,BackgroundImageLayout=ImageLayout.None,BackgroundImage=mapB};
        bool english=Ui.English;
        try{
            Ui.English=false;
            overlay.Present(new Rectangle(Point.Empty,mapB.Size),run,DigStage.Route,market);
            Application.DoEvents();overlay.Refresh();Game.DwmFlush();save(overlay,"Books-Route");
            Require(plan.Decisions.All(d=>overlay.AccessibleDescription!.Contains($"R{d.Id} ")&&
                overlay.AccessibleDescription.Contains(DigOverlay.ReasonText(d))),"Missing accessible decision");
            Require(overlay.AccessibleDescription!.Contains("* Önerilen satır")&&
                Math.Abs(plan.Decisions.Where(d=>d.Charge!=null).Sum(d=>d.Price??0)-plan.Value)<.001&&
                plan.Decisions.Where(d=>d.Charge!=null).Sum(d=>d.Waves)==plan.Waves,
                "Recommendations, wave estimate or displayed price do not match the plan");
            Ui.English=true;
            overlay.BackgroundImageLayout=ImageLayout.Stretch;
            overlay.Present(new Rectangle(0,0,960,540),run,DigStage.Route,market);
            Application.DoEvents();overlay.Refresh();
            int pages=overlay.PageCount;
            for(int i=0;i<pages;i++){
                Require(overlay.DecisionPage==i,"Invalid page");
                Require(overlay.ClientRectangle.Contains(Rectangle.Ceiling(overlay.PanelBounds))&&
                    !plan.Steps.Any(s=>overlay.PanelBounds.Contains(s.Center.X*.5f,s.Center.Y*.5f)),
                    "Narrow panel clipped or covered a placement");
                Game.DwmFlush();save(overlay,"Books-narrow-"+(i+1));
                overlay.AdvancePage();overlay.Refresh();
            }
            Require(overlay.DecisionPage==0&&overlay.AccessibleDescription!.Contains("Row "),"Narrow English decisions");
            Console.WriteLine($"PASS estimated geometry, TR and narrow EN panel, {pages} pages");
        }finally{Ui.English=english;overlay.Hide();}
    }
    static void FollowRoute(DigFrame frame,Expedition source)
    {
        var e=source.Snapshot();
        e.Initial=e.Remaining+e.Placed.Count;
        var count=e.Remaining;
        int steps=0;
        while(e.Remaining>0){
            var next=DigPlanner.Build(e).Steps.FirstOrDefault();
            if(next==null)break;
            var prev=e.Origin;
            int left=e.Remaining;
            Require(DigPlanner.Reach(prev,next.Center)<=1,"Replanned step too far");
            var offset=e.Map!.OffsetTo(frame)??throw new Exception("Map drift");
            var displayed=Point.Add(next.Center,(Size)offset);
            var after=frame with{Remaining=left-1,Marks=[..frame.Marks,new(Landmark.Bomb,displayed)]};
            Require(e.Track(after)&&e.Origin==next.Center&&e.Remaining==left-1,"Placed marker lost at "+steps);
            Require(e.Track(after)&&e.Remaining==left-1,"Repeated frame consumed an extra charge");
            if(steps==0||steps==4){
                Require(e.Track(frame)&&e.Origin==prev&&e.Remaining==left,"Undo from planned route");
                Require(e.Track(after)&&e.Origin==next.Center,"Replacing charge after undo");
            }
            frame=after;
            steps++;
        }
        Require(steps>=2&&steps<=count,"Chain did not advance");
        Console.WriteLine($"PASS simulated chain: {steps} placements, {e.Remaining} unused, repeat frames and undo");
    }
    // Optional private manifest. Three full TAB views, two after placing a charge,
    // R1 .. R9, a partial TAB view, and three closed TAB views. Never bundled.
    internal static void Read(string manifest,Action<DigOverlay,string> save,bool includeMarket=false)
    {
        var files=File.ReadAllLines(manifest);
        var dig=new Expedition();
        using var overlay=new DigOverlay{Opacity=.01};
        using var mapImage=new Bitmap(files[0]);
        using var placedImage=new Bitmap(files[3]);
        using var bookImage=new Bitmap(files[12]);
        overlay.BackgroundImageLayout=ImageLayout.None;
        Ui.English=false;
        void Show(DigStage stage,string? label=null){
            overlay.BackgroundImage=stage==DigStage.Reward?bookImage:stage==DigStage.Route?placedImage:mapImage;
            overlay.Present(new Rectangle(0,0,1919,1079),dig,stage,Book.Seed);
            Application.DoEvents();overlay.Refresh();Game.DwmFlush();
            save(overlay,label??stage.ToString());
        }
        Show(DigStage.Loading);Show(DigStage.Error);
        DigFrame? initial=null,placed=null;
        for(int i=0;i<files.Length;i++){
            using var bitmap=new Bitmap(files[i]);
            var vision=new Vision(bitmap,Book.Seed);
            var map=vision.ReadDig(review:i<5||i==14);
            if(i<=4){
                Require(map.Area=="Stagnant Basin"&&map.Remaining==(i<=2?15:14),"Title/counter "+i);
                Require(map.Of(Landmark.Remnant).Length==9,"Stone count "+i);
                Require(map.Of(Landmark.Rare).Length==3&&map.Of(Landmark.Currency).Length==10&&
                    map.Of(Landmark.Special).Length==3&&map.Of(Landmark.Mystery).Length==3&&
                    map.Of(Landmark.Unique).Length==4&&map.Of(Landmark.Waystone).Length==2,"Reward count "+i);
                if(i==0){initial=map;dig.Review(map);Show(DigStage.Review);Require(dig.Accept(),"Accept");Show(DigStage.Ready);}
                if(i>0)Require(initial!.OffsetTo(map)!=null,"Map translation "+i);
                if(i==3){placed=map;Require(dig.Track(map)&&dig.Placed.Count==1,"Real charge detection");}
                if(i==4)Require(dig.Track(map)&&dig.Remaining==14,"Stable charge");
            }else if(i<=13){
                var hits=vision.Scan();
                var picks=RecipePick.Read(vision,hits,Book.Seed);
                int id=dig.Record(map,picks,Point.Empty);
                if(i is 9 or 10){
                    // The slot bar hides both the player and this stone on TAB.
                    Require(id==0&&dig.PendingBook!=null,"Guessed a stone behind the slot bar");
                    id=dig.Record(initial!,picks,dig.Stones[i-5].P,true);
                }
                Require(id==i-4,$"Wrong remnant {id} on {i}");
                var chosen=dig.Readings[id].Best;
                if(id is 4 or 6)Require(chosen.Name=="Perfect Orb of Augmentation"&&chosen.Rune=="Opulent"&&chosen.Waves==7,"8-slot recipe");
                if(id==8)Require(chosen.Name=="Uncut Spirit Gem (Level 19)"&&chosen.Row==2&&chosen.Rune=="Momentum","R8");
                if(id==9)Require(chosen.Name=="Glassblower's Bauble"&&chosen.Hit.Quantity==3,"R9");
                Console.WriteLine($"R{id} row {chosen.Row} {chosen.Hit.Quantity}x {chosen.Name} / {chosen.Rune}");
                if(id==8)Show(DigStage.Reward);
            }else if(i==14){
                var partial=new Expedition();
                partial.Review(map);
                Require(map.Of(Landmark.Remnant).Length<9&&partial.Draft==null&&!partial.Accept(),"Cropped TAB map accepted");
                Require(partial.Partial!=null&&map.Cut.HasFlag(CutSide.Bottom),"Missing lower contour");
                overlay.BackgroundImage=bitmap;
                overlay.Present(new Rectangle(Point.Empty,bitmap.Size),partial,DigStage.Incomplete,Book.Seed);
                Application.DoEvents();overlay.Refresh();Game.DwmFlush();
                save(overlay,"Incomplete");overlay.BackgroundImage=null;
                partial.Review(initial!);
                Require(partial.Accept()&&partial.Stones.Length==9,"Retry after cropped TAB map");
                Console.WriteLine("PASS cropped TAB blocked; full retry recognized");
            }else if(i>=15){
                Require(!map.Valid&&initial!.OffsetTo(map)==null&&!dig.Track(map),"Accepted minimap "+i);
                var ring=vision.PlacementRing(i==16?new Point(782,626):new Point(1111,724));
                Console.WriteLine($"{i} {ring}");
                Require(ring.Color==(i==16?Placement.Green:i==17?Placement.Red:Placement.Unknown),"Ring "+i);
            }
        }
        Require(dig.Complete&&dig.Readings.Count==9,"Completion");
        var oldR8=dig.Readings[8];
        dig.Readings[8]=new(8,[oldR8.Pick with{Rune="Test",Chaos=0}]){ClickedRow=oldR8.Pick.Row};
        var bookVision=new Vision(bookImage,Book.Seed);
        var options=RecipePick.Read(bookVision,bookVision.Scan(),Book.Seed);
        Require(dig.Record(bookVision.ReadDig(),options,Point.Empty)==0&&dig.PendingBook?.Id==8&&dig.ConfirmReplacement()&&dig.RewardChanged&&
            dig.Readings[8].Pick==oldR8.Pick,"Refresh of R8 failed");
        Show(DigStage.Reward,"Reward-refresh");
        var watch=System.Diagnostics.Stopwatch.StartNew();
        var plan=dig.Plan=DigPlanner.Build(dig);
        // The Grand planner retains the original four priced targets and also
        // reaches R5 and R7 on this map. Verify every added hit against the
        // actual scan rather than accepting a longer list of IDs alone.
        Require(plan.Steps.Length<=14&&plan.Included.Order().SequenceEqual(new[]{3,4,5,6,7,8})&&
            plan.Steps.SelectMany(s=>s.Targets).Order().SequenceEqual(plan.Included.Order())&&
            plan.Waves==28&&plan.Value>=36.9,
            "Unexpected plan "+string.Join(", ",plan.Decisions.Where(d=>d.Charge!=null)
                .Select(d=>$"R{d.Id}.{d.Row} {d.Price:F2}C {d.Waves}w {d.Supplies}")));
        var from=dig.Origin;
        int number=dig.Placed.Count;
        foreach(var step in plan.Steps){
            number++;
            Require(DigPlanner.Reach(from,step.Center)<=1,"Out of estimated reach");
            foreach(int id in step.Targets){
                var decision=plan.Decisions.Single(d=>d.Id==id);
                double distance=DigPlanner.Blast(step.Center,dig.Stones[id-1].P);
                Require(distance<=dig.RadiusFactor&&decision.Charge==number&&
                    dig.Readings[id].Options.Any(p=>p.Row==decision.Row&&p.Chaos==decision.Price&&p.Waves==decision.Waves),
                    $"R{id} invalid blast, price or recipe at #{number}");
                Console.WriteLine($"R{id} #{number} radius used {distance/dig.RadiusFactor:P1}, row {decision.Row}");
            }
            from=step.Center;
        }
        Require(placed!=null&&dig.Track(placed),"Return to TAB");
        Console.WriteLine($"PASS 9/9, {plan.Steps.Length} steps, R3 R4 R5 R6 R7 R8, {plan.Value:F2} C, {watch.ElapsedMilliseconds}ms");
        Show(DigStage.Route);Show(DigStage.Lost);Show(DigStage.Finish);overlay.Hide();
        FollowRoute(placed!,dig);
        if(includeMarket){
            var prices=new Prices();
            var market=prices.Load(prices.Current());
            dig.Reprice(market);
            var current=dig.Plan=DigPlanner.Build(dig);
            overlay.BackgroundImage=placedImage;
            overlay.Present(new Rectangle(Point.Empty,placedImage.Size),dig,DigStage.Route,market);
            Application.DoEvents();overlay.Refresh();Game.DwmFlush();
            save(overlay,"Route-market");overlay.Hide();
            Console.WriteLine($"Reference with local prices {market.AsOf:O}, {string.Join(" ",current.Included)}, {current.Value:F2} C");
        }
    }
}
