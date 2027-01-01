namespace Kisiler;

sealed partial class Dashboard
{
    // Exercise the same shortcut dispatcher without registering keys or capturing a real game.
    sealed class Replay(IntPtr game,string[] files):ScreenshotSource
    {
        internal int Frame;
        internal readonly Queue<int> Sequence=new();
        internal bool Cancel;
        internal bool FailNext;
        internal bool EmptyFrame;
        internal bool PriceFrame,HideCounter;
        internal bool Tab;
        internal bool CoverButtons;
        internal bool SimulateFlash;
        internal bool ShowBook;
        internal string? BookOverlay;
        internal Point Target=Point.Empty;
        internal Point Pan;
        internal override bool TabDown()=>Tab;
        // The replay must not depend on the user typing or moving in another app.
        internal override bool DismissRequested()=>Cancel;
        internal override Point Pointer()=>Target;
        internal override IntPtr Focused()=>game;
        internal override Bitmap ReadRegion(IntPtr h,Rectangle bounds,Rectangle region){
            using var frame=Read(h,bounds);
            var result=new Bitmap(region.Width,region.Height);
            using var g=Graphics.FromImage(result);
            g.DrawImageUnscaled(frame,Pan.X-region.X,Pan.Y-region.Y);
            return result;
        }
        internal override Bitmap Read(IntPtr h,Rectangle bounds)
        {
            if(h!=game)throw new InvalidOperationException();
            if(FailNext){FailNext=false;throw new IOException("Simulated capture failure");}
            if(EmptyFrame)return new Bitmap(bounds.Width,bounds.Height);
            if(PriceFrame){
                var price=TrialChecks.Frame(681,491);
                using var g=Graphics.FromImage(price);
                g.FillRectangle(Brushes.Magenta,755,563,23,23);
                return price;
            }
            int n=Sequence.TryDequeue(out int index)?index:Frame;
            var frame=new Bitmap(files[n]);
            if(HideCounter){
                using var g=Graphics.FromImage(frame);
                g.FillRectangle(Brushes.Black,1260,917,53,44);
            }
            if(SimulateFlash){
                SimulateFlash=false;
                // Move one icon for one frame. The count stays the same.
                using var g=Graphics.FromImage(frame);
                using var icon=frame.Clone(new Rectangle(408,187,20,20),frame.PixelFormat);
                g.DrawImageUnscaled(icon,687,303);
                g.FillRectangle(Brushes.Black,408,187,20,20);
            }
            if(BookOverlay!=null||ShowBook&&n==16){
                // Replay the R10 book and the new standalone minimap together.
                using var book=new Bitmap(BookOverlay??files[11]);
                using var g=Graphics.FromImage(frame);
                var panel=new Rectangle(0,35,580,742);
                g.DrawImage(book,panel,panel,GraphicsUnit.Pixel);
            }
            if(CoverButtons&&n is 6 or 7 or 14){
                // Simulate a tooltip hiding the world-space book button. The
                // manual fallback must still work without the extra evidence.
                var page=n switch{6=>new Point(654,330),7=>new Point(1041,236),_=>new Point(949,718)};
                using var g=Graphics.FromImage(frame);
                g.FillRectangle(Brushes.Black,page.X-18,page.Y-18,36,36);
            }
            return frame;
        }
    }
    internal static void TestExpedition(string folder,string[] files,Action<DigOverlay,string>? capture=null,string? siteBook=null)
    {
        static void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);}
        static void Pump(Func<bool> done){
            long deadline=Environment.TickCount64+10000;
            while(!done()){
                Application.DoEvents();Thread.Sleep(16);
                Check(Environment.TickCount64<deadline,"Expedition flow timed out");
            }
        }
        using var mock=new Form{FormBorderStyle=FormBorderStyle.None,Opacity=.01,ShowInTaskbar=false,
            StartPosition=FormStartPosition.Manual,Location=capture==null?new(-3000,0):Point.Empty,ClientSize=new(1919,1079)};
        mock.Show();Application.DoEvents();
        using var app=new Dashboard(true,new Prices(folder)){Opacity=.01,ShowInTaskbar=false};
        app.Show();Application.DoEvents();
        app.digOverlay.Opacity=app.badges.Opacity=app.tip.Opacity=.01;
        var source=new Replay(mock.Handle,files);
        app.Source=source;app.lastGame=mock.Handle;app.active=true;
        app.deskMode=false;app.ExpeditionHelp.Checked=true;
        app.mapBound=app.confirmBound=app.scanRegistered=app.clearRegistered=true;
        void Key(int key,int frame){
            source.Frame=frame;app.OnShortcut(key);Pump(()=>!app.scanning);
        }
        var box=Game.Bounds(mock.Handle);
        void TickFrame(int frame){
            source.Frame=frame;app.trackDue=0;app.TickDig(box);Pump(()=>!app.trackingBusy);
        }
        void ToggleTab(){
            source.Tab=true;app.TickDig(box);
            Check(!app.digOverlay.Visible,"TAB did not hide the helper immediately");
            source.Tab=false;app.TickDig(box);
        }
        if(files.Length==3&&capture==null){
            source.SimulateFlash=true;
            foreach(int n in new[]{0,0,0})source.Sequence.Enqueue(n);
            Key(MapKeyId,0);
            Check(source.Sequence.Count==0&&app.dig.Draft is {} stable&&
                stable.Of(Landmark.Remnant).Length==14&&stable.Of(Landmark.Remnant).Any(m=>DigFrame.Distance(new(418,197),m.P)<4)&&
                !stable.Of(Landmark.Remnant).Any(m=>DigFrame.Distance(new(697,313),m.P)<4),"Single-frame ghost or missing stone");
            app.dig.Dismiss();
            Console.WriteLine("PASS F9 third frame resolved a transient swap despite equal stone counts");
            // The third fixture has a simulated contour reaching the left edge.
            Key(MapKeyId,2);Key(AcceptKeyId,2);
            Check(app.dig.Map==null&&app.dig.Partial?.Edges==CutSide.Left,"Stable crop accepted");
            foreach(int n in new[]{0,2,0})source.Sequence.Enqueue(n);
            Key(MapKeyId,0);
            Check(source.Sequence.Count==0&&app.dig.Draft!=null&&app.digOverlay.Stage==DigStage.Review,
                "Transient left edge blocked the map");
            Key(Game.ScanId,0);
            Check(app.dig.Map==null&&app.dig.Draft!=null,"F7 bypassed map approval");
            Key(AcceptKeyId,0);
            Check(app.dig.Stones.Length==14&&app.dig.Remaining==15&&!app.tracking,"Lush Isle confirmation");
            foreach(var p in new Point[]{new(490,445),new(549,509)}){
                var pick=new RecipePick(new(new(45,120,455,41),"",1,false,1,Recipe:true),1,"Test",2,null,3);
                app.dig.Record(app.dig.Map!,[pick],Point.Empty);
                source.Target=Point.Add(box.Location,(Size)p);
                Key(Game.ScanId,0);
                Check(app.dig.LastRead is int id&&DigFrame.Distance(app.dig.Stones[id-1].P,p)<=3,
                    "F7 could not bind pending book at "+p);
            }
            var ids=app.dig.Readings.Keys.ToArray();
            Key(MapKeyId,1);Key(AcceptKeyId,1);
            Check(app.dig.Stones.Length==14&&ids.Length==2&&ids.All(app.dig.Readings.ContainsKey)&&
                app.dig.MissingIds.Count()==12&&!app.tracking,"Shifted rescan lost book IDs");
            app.mapBound=app.confirmBound=app.scanRegistered=app.clearRegistered=false;
            app.Close();mock.Close();
            Console.WriteLine("PASS Lush Isle persistent vs transient left crop, F9, approval, two deferred F7 assignments and rescan");
            return;
        }
        if(files.Length is 1 or 2){
            var pick=new RecipePick(new(new(45,120,455,41),"",1,false,1,Recipe:true),1,"Test",2,null,3);
            void Aim(Point p)=>source.Target=Point.Add(box.Location,(Size)p);
            void SaveBook(int id){
                var p=app.dig.Stones[id-1].P;
                Aim(p);
                app.ReadRemnant(box,app.dig.Map!,[pick],source.Target);
                Check(app.dig.LastRead==id,"Failed book assignment");
                TickFrame(0);
            }
            if(files.Length==2){
                Aim(new(1110,510));Key(MapKeyId,0);Key(AcceptKeyId,0);
                Check(app.dig.Partial?.NeedsChoice==true&&app.dig.Map==null,"Both sites accepted");
                Aim(new(301,239));
            }
            Key(MapKeyId,0);
            Check(app.digOverlay.Stage==DigStage.Review&&app.dig.Draft?.Regular==true&&
                app.dig.Map==null&&!app.tracking,"Normal site bypassed review");
            Key(Game.ScanId,0);
            Check(app.dig.Map==null&&app.dig.Draft!=null,"Premature scan approved site");
            Key(AcceptKeyId,0);TickFrame(0);
            Check(!app.tracking&&app.dig.Readings.Count==0&&app.digOverlay.Stage==DigStage.Ready&&
                app.dig.Plan==null,"Route appeared without books");
            Key(Game.ScanId,0);TickFrame(0);
            Check(!app.tracking&&app.dig.Readings.Count==0&&app.dig.Plan==null,"Empty F7 created a route");
            if(siteBook!=null){
                // With the book over A, only B is visible. Its anchors must not
                // identify or overwrite a stone in A.
                source.BookOverlay=siteBook;Aim(new(735,631));Key(Game.ScanId,0);
                Check(app.dig.PendingBook!=null&&app.dig.Readings.Count==0&&!app.tracking,"Covered A attached to B");
                source.BookOverlay=null;Aim(app.dig.Stones[0].P);Key(Game.ScanId,0);
                Check(app.dig.PendingBook==null&&app.dig.LastRead==1&&app.dig.Readings[1].Options.Length>0,"A book lost");
                Console.WriteLine("PASS covered A, other site rejected, F7 after closing book assigned to A/R1");
            }
            for(int i=siteBook==null?1:2;i<=4;i++){
                SaveBook(i);
                if(i<4)Check(!app.tracking&&app.dig.Plan==null&&app.digOverlay.Stage==DigStage.Ready,"Premature route");
            }
            Check(app.tracking&&app.digOverlay.Stage==DigStage.Route&&app.dig.Plan?.Included.Length==4,"No route after scans");
            int toggles=0;
            app.digOverlay.VisibleChanged+=(_,_)=>toggles++;
            var start=app.digOverlay.ShownAt;
            source.EmptyFrame=true;TickFrame(0);TickFrame(0);source.EmptyFrame=false;TickFrame(0);
            Check(toggles==0&&app.digOverlay.ShownAt==start&&app.digOverlay.Stage==DigStage.Route,"Flicker after brief obstruction");
            source.EmptyFrame=true;TickFrame(0);TickFrame(0);TickFrame(0);
            Check(!app.digOverlay.Visible,"Stale map on prolonged loss");
            source.EmptyFrame=false;TickFrame(0);
            Check(app.digOverlay.Visible&&app.digOverlay.Stage==DigStage.Route&&app.dig.Readings.Count==4,"Tracking did not recover");
            if(files.Length==2){
                var upper=app.dig;
                Check(upper.Map!.Site?.Letter=="A","A not selected");
                Aim(new(735,630));Key(MapKeyId,1);Key(AcceptKeyId,1);TickFrame(1);
                Check(app.dig.Map!.Site?.Letter=="B"&&app.dig.Readings.Count==0&&app.dig.Plan==null,"Books leaked to B");
                SaveBook(2);
                Aim(new(326,224));Key(MapKeyId,0);Key(AcceptKeyId,0);TickFrame(0);
                Check(app.dig==upper&&app.dig.Readings.Count==4&&app.digOverlay.Stage==DigStage.Route,"A lost on switch");
                Aim(new(775,665));Key(MapKeyId,0);Key(Game.ClearId,0);
                Check(app.dig==upper&&app.dig.Readings.Count==4,"F8 accepted a different site");
                Key(MapKeyId,0);Key(AcceptKeyId,0);
                Check(app.dig.Map!.Site?.Letter=="B"&&app.dig.Readings.Keys.SequenceEqual([2])&&!app.tracking,"B lost on switch");
                Console.WriteLine("PASS dual shortcuts, independent A/B books, route gating, switch and cancel");
                return;
            }
            ToggleTab();ToggleTab();TickFrame(0);
            Check(app.digOverlay.Visible&&app.digOverlay.Stage==DigStage.Route,"TAB did not restore normal route");
            Key(Game.ScanId,0);TickFrame(0);
            Check(app.dig.Readings.Count==4&&app.digOverlay.Stage==DigStage.Route&&app.tracking,"Empty F7 lost normal route");
            Key(Game.ClearId,0);ToggleTab();TickFrame(0);
            Check(!app.digOverlay.Visible&&!app.tracking,"F8 failed on normal map");
            Key(MapKeyId,0);Key(AcceptKeyId,0);TickFrame(0);
            Check(app.digOverlay.Stage==DigStage.Route&&app.dig.Stones.Length==4,"Normal map reapproval failed");
            Console.WriteLine("PASS normal F9, approval, F7 gate, TAB, closed book, F8, reapproval");
            return;
        }
        if(capture!=null){
            if(files.Length==17){
                Key(MapKeyId,1);Key(AcceptKeyId,1);
                Key(Game.ScanId,16);
                Check(app.digOverlay.Stage==DigStage.MissingBook&&app.dig.Readings.Count==0&&
                    app.digOverlay.Describe().Any(l=>l.Text.Contains("R10")),"R10 without book was saved or not explained");
                using(var image=new Bitmap(files[16]))
                using(var preview=new DigOverlay{Opacity=.01,BackgroundImageLayout=ImageLayout.None,BackgroundImage=image}){
                    preview.Present(new Rectangle(Point.Empty,image.Size),app.dig,app.digOverlay.Stage,Book.Seed,nearby:10);
                    Application.DoEvents();preview.Refresh();Game.DwmFlush();
                    capture(preview,"R10-closed");preview.Hide();
                }
                source.ShowBook=true;
                Key(Game.ScanId,16);
                Check(app.dig.UsedMini&&app.dig.LastRead==10&&app.dig.Readings[10].Options.Length==5&&
                    app.dig.Readings[10].Options[1].Name=="Rune of Liberation","R10 book and mini alignment");
                source.ShowBook=false;
                Key(Game.ScanId,11);
                Check(!app.dig.UsedMini&&app.dig.LastRead==10&&app.dig.Refreshed&&app.dig.Readings.Count==1,
                    "R10 TAB and minimap disagreed");
                foreach(int id in new[]{6,5,12,8,13,14,1,2,3,4,7,9,11}){
                    int previousCount=app.dig.Readings.Count;
                    Key(Game.ScanId,id+1);
                    Check(app.dig.LastRead==id&&app.dig.PendingBook==null&&app.dig.Readings.Count==previousCount+1,
                        $"Expected R{id}, got R{app.dig.LastRead} at {app.digOverlay.Stage}");
                }
                Check(app.dig.Complete&&app.dig.Readings[5].Options[1].Rune!=app.dig.Readings[6].Options[1].Rune,
                    "Neighbouring books collapsed");
                TickFrame(1);
                Check(app.digOverlay.Stage==DigStage.Route&&app.dig.Plan!=null,"Missing automatic route");
                Console.WriteLine("PASS R10 closed-book hint, 14/14 automatic F7 in mixed order, separate R5/R6 runes, R8/R12/R13 preserved, route shown");
                return;
            }
            if(files.Length==16){
                source.CoverButtons=true;
                void SavePair(int index,string name){
                    using var picture=new Bitmap(files[index]);
                    using var overlay=new DigOverlay{Opacity=.01,BackgroundImageLayout=ImageLayout.None,BackgroundImage=picture};
                    overlay.Present(new Rectangle(Point.Empty,picture.Size),app.dig,app.digOverlay.Stage,Book.Seed,app.digOverlay.ShownOffset);
                    Application.DoEvents();overlay.Refresh();Game.DwmFlush();
                    capture(overlay,name);overlay.Hide();
                }
                Key(MapKeyId,1);
                Key(Game.ScanId,9);
                Check(app.dig.Draft!=null&&app.dig.Map==null&&app.dig.Readings.Count==0&&
                    app.digOverlay.Stage==DigStage.Review,"An early F7 accepted the draft");
                Key(AcceptKeyId,1);
                Check(app.dig.Map!=null&&app.dig.Stones.Length==14,"Explicit map confirmation required");
                Key(Game.ScanId,6); // R5 book, player is closer to R6.
                var waiting=app.dig.PendingBook;
                Console.WriteLine($"F9 -> F7: {app.digOverlay.Stage}, pending={waiting?.Options.Length}, saved={app.dig.Readings.Count}");
                Check(waiting!=null&&app.dig.Readings.Count==0,"Ambiguous R5/R6 assigned automatically");
                Check(app.digOverlay.Stage==DigStage.Pair&&app.badges.Visible,"F7 failed to show R labels alongside the book prices");
                SavePair(6,"Pending");
                app.dig.Click(new Point(354,221));
                Check(waiting!.ClickedRow==2,"Book selection was lost");
                Key(MapKeyId,0);
                Console.WriteLine($"F9 pan: {app.digOverlay.Stage}, pending={app.dig.PendingBook?.Options.Length??0}");
                SavePair(0,"Retry");
                Check(app.dig.Draft!=null&&app.dig.PendingBook==waiting,"F9 dropped the pending R5 book on the same map");
                Key(AcceptKeyId,0);
                Key(Game.ScanId,0);
                Check(app.dig.PendingBook?.ClickedRow==waiting.ClickedRow&&app.dig.Readings.Count==0,"Off-icon F7 lost the book or guessed a stone");
                source.Target=Point.Add(box.Location,(Size)app.dig.Stones[4].P);
                Key(Game.ScanId,0);
                Check(app.dig.LastRead==5&&app.dig.PendingBook==null&&app.dig.Readings.Count==1&&
                    app.dig.Readings[5].ClickedRow==2,"Wrong stone or lost selected reward");
                Console.WriteLine("PASS F9 -> ambiguous F7 -> F9 pan -> off-icon F7 -> R5 F7, row 2 preserved");
                source.Target=Point.Empty;
                Key(Game.ScanId,13); // R12, with a Divine Orb option.
                var r12=app.dig.Readings[12];
                Key(Game.ScanId,14); // R13 cannot be distinguished by proximity.
                Check(app.dig.PendingBook!=null&&app.dig.Readings.Count==2,"Uncertain R13 overwrote R12");
                app.Clear(); // Book dismissed. TAB was closed and then reopened.
                ToggleTab();TickFrame(3);
                Check(!app.digOverlay.Visible&&app.dig.PendingBook!=null,"Pending labels leaked onto the minimap");
                ToggleTab();TickFrame(0);
                Check(app.digOverlay.Visible&&app.digOverlay.Stage==DigStage.Pair,"TAB did not restore the pending book");
                SavePair(0,"Labels");
                Point LabelAt(int id,Point shift){
                    var r=DigOverlay.MapLabels(app.dig.Map!,app.dig.Stones,shift,null).Single(x=>x.Name=="R"+id).Box;
                    return new(box.Left+shift.X+r.Left+r.Width/2,box.Top+shift.Y+r.Top+r.Height/2);
                }
                source.Target=LabelAt(13,Point.Empty);
                Key(Game.ScanId,1);
                Check(app.dig.PendingBook!=null&&app.dig.Readings.Count==2,"Pan reused a stale label");
                using var right=new Bitmap(files[1]);
                var delta=app.dig.Map!.OffsetTo(new Vision(right).ReadDig())!.Value;
                source.Target=LabelAt(13,delta);
                Key(Game.ScanId,1);
                Check(app.dig.LastRead==13&&app.dig.Readings.Count==3&&app.dig.Readings[12]==r12&&
                    app.dig.Readings[5].ClickedRow==2,"Label F7 failed to protect R12 and R5");
                Console.WriteLine("PASS TAB hide/restore, stale label rejected, R13 assigned from the moved label, R12 unchanged");
                source.Target=Point.Empty;
                Key(Game.ScanId,7);
                Check(app.dig.PendingBook!=null,"Expected a pending R6");
                Key(MapKeyId,3); // No full map. Keep the book, do not approve an old draft.
                Check(app.dig.PendingBook!=null&&app.digOverlay.Stage==DigStage.Error,"Failed F9 lost the pending book");
                Key(MapKeyId,1);Key(AcceptKeyId,1);
                Check(app.dig.PendingBook!=null&&app.digOverlay.Stage==DigStage.Pair,"Shift+F9 lost the pending book");
                Key(Game.ClearId,1);
                Check(app.dig.PendingBook==null&&app.dig.Readings.Count==3&&!app.digOverlay.Visible,"F8 changed approved readings");
                Console.WriteLine("PASS failed F9, Shift+F9, F8 preserved confirmed stones");
                Key(Game.ScanId,6);
                Check(app.dig.PendingBook!=null&&app.digOverlay.Stage==DigStage.Pair,"Missing open-book labels");
                source.Target=LabelAt(5,app.digOverlay.ShownOffset);
                Key(Game.ScanId,6);
                Check(app.dig.LastRead==5&&app.dig.Readings.Count==3&&app.dig.Readings[5].ClickedRow==2&&
                    app.dig.PendingBook==null,"Could not point at R5 with the book and TAB open");
                Console.WriteLine("PASS R5 F7 from the label without closing the book or pressing F9");
                source.Target=Point.Empty;
                Key(Game.ScanId,9);
                var r8=app.dig.Readings[8];
                app.dig.Readings.Remove(13);
                Key(Game.ScanId,14);
                Check(app.dig.PendingBook!=null,"R13 needs confirmation");
                source.Target=LabelAt(8,app.digOverlay.ShownOffset);
                Key(Game.ScanId,14);
                Check(app.dig.Readings[8]==r8&&app.dig.PendingBook?.Id==8&&app.digOverlay.Stage==DigStage.Pair,"R8 was replaced");
                source.Target=LabelAt(13,app.digOverlay.ShownOffset);
                Key(Game.ScanId,14);
                Check(app.dig.LastRead==13&&app.dig.Readings[8]==r8&&app.dig.PendingBook==null,"Could not redirect the book to R13");
                Console.WriteLine("PASS approval required before F7, R8 protected, R13 rebound from the same book");
                return;
            }
            var pick=new RecipePick(new(new(45,120,455,41),"",1,false,1,Recipe:true),1,"Test",3,null,9);
            DigFrame? original=null;
            for(int i=0;i<2;i++){
                using var picture=new Bitmap(files[i]);
                using var preview=new DigOverlay{Opacity=.01,BackgroundImageLayout=ImageLayout.None,BackgroundImage=picture};
                Key(MapKeyId,i);
                preview.Present(new Rectangle(Point.Empty,picture.Size),app.dig,app.digOverlay.Stage,Book.Seed);
                Application.DoEvents();preview.Refresh();Game.DwmFlush();
                Console.WriteLine($"F9 {app.digOverlay.Stage}, charges={app.dig.Draft?.Remaining}, stones={app.dig.Draft?.Of(Landmark.Remnant).Length}");
                capture(preview,i==0?"F9":"F9-pan");preview.Hide();
                Check(app.digOverlay.Stage==DigStage.Review&&app.dig.Draft?.Remaining==18,"18 charges not recognized");
                var view=app.dig.Draft!;
                Check(view.Of(Landmark.Remnant).Length==14,"Duplicate after pan");
                Check(view.Of(Landmark.Violet).Length==2&&view.Of(Landmark.Golden).Length==1&&view.Of(Landmark.Light).Length==1,
                    "Unclassified icons missing after pan");
                Check(DigOverlay.MapLabels(view,app.dig.ReviewOrder(view),default,null).Count()==view.Marks.Count(m=>m.Kind!=Landmark.Player),
                    "Hidden labels in new map");
                Key(AcceptKeyId,i);
                Check(app.digOverlay.Stage==DigStage.Ready&&app.dig.Initial==18&&app.dig.Remaining==18&&app.dig.Stones.Length==14,"18 charges, 14 Remnants");
                if(i==0){
                    original=view;
                    Check(app.dig.Record(view,[pick],app.dig.Stones[0].P)==1,"First R");
                }else{
                    var shift=original!.OffsetTo(view)??throw new InvalidOperationException("Pan not matched");
                    Check(Expedition.Number(original).Zip(app.dig.Stones).All(pair=>
                        DigFrame.Distance(Point.Add(pair.First.P,(Size)shift),pair.Second.P)<5),"R numbers drifted");
                    Check(app.dig.Readings.Count==1&&app.dig.Readings[1].Pick==pick,"Record lost after pan");
                    var scan=new Vision(picture).ReadDig();
                    var id=app.dig.Identify(scan,Point.Empty);
                    Check(id>0&&DigFrame.Distance(app.dig.Stones[id-1].P,new(172,151))<4,"Panned player cross");
                    Console.WriteLine($"PASS all 14 positions after pan {shift}, matched player to R{id}");
                }
            }
            Key(Game.ScanId,1);
            Check(app.digOverlay.Stage==DigStage.Ready&&app.dig.Readings.Count==1,"Map-only F7 did not show progress");
            Key(MapKeyId,2);Key(AcceptKeyId,2);
            Check(app.dig.Initial==15&&app.dig.Stones.Length==9&&app.dig.Readings.Count==0,"Different layout reused readings");
            if(files.Length==5){
                Key(Game.ScanId,3);
                Check(app.dig.PendingBook!=null&&app.dig.Readings.Count==0,"A different map accepted this minimap");
                Key(MapKeyId,1);
                Check(app.dig.Draft?.Remaining==18&&app.dig.PendingBook!=null,"Draft changed the active session");
                ToggleTab();
                TickFrame(3);
                Check(!app.digOverlay.Visible&&app.dig.Draft!=null,"Preview stayed up or lost map on TAB close");
                Key(Game.ScanId,3);
                Check(app.dig.Draft!=null&&app.dig.Readings.Count==0&&app.digOverlay.Stage==DigStage.AwaitingApproval,
                    "Mini bypassed confirmation");
                Key(AcceptKeyId,3);
                Check(app.dig.Draft!=null,"Accepted a hidden map from the reminder");
                ToggleTab();TickFrame(1);Key(AcceptKeyId,1);
                Check(app.dig.Map?.Remaining==18&&app.dig.PendingBook==null,"New map did not clear the old book");
                for(int i=3;i<=4;i++){
                    using var photo=new Bitmap(files[i]);
                    var mini=new Vision(photo).ReadDig();
                    var reference=app.dig.Draft??app.dig.Map!;
                    Check(reference.OffsetTo(mini)==null&&reference.BookMiniOffset(mini)!=null,"Corner map confused with TAB");
                    Key(Game.ScanId,i);
                    int id=app.dig.LastRead??0;
                    Console.WriteLine($"F7 mini {i} R{id}, {app.digOverlay.Stage}, {app.session.Slots.Length} rows");
                    Check(app.dig.UsedMini&&id>0&&app.dig.Readings.Count==1&&app.dig.Refreshed==(i==4)&&
                        app.dig.Readings[id].Options.Length==4&&app.badges.Visible&&app.digOverlay.Stage==DigStage.Reward&&
                        DigFrame.Distance(app.dig.Stones[id-1].P,new(208,196))<=4,"Wrong book or wrong stone on closed TAB");
                    TickFrame(i);
                    Check(app.digOverlay.Visible&&app.digOverlay.Stage==DigStage.Reward,"F7 result hidden in open book");
                    using var preview=new DigOverlay{Opacity=.01,BackgroundImageLayout=ImageLayout.None,BackgroundImage=photo};
                    preview.Present(new Rectangle(Point.Empty,photo.Size),app.dig,app.digOverlay.Stage,app.data);
                    Application.DoEvents();preview.Refresh();Game.DwmFlush();capture(preview,"F7-mini-"+i);preview.Hide();
                }
                Key(MapKeyId,0);Key(AcceptKeyId,0);
                Check(app.dig.Readings.Count==1&&app.dig.Stones.Length==14,"Lost mini reading on pan");
                Console.WriteLine("PASS both F7 books with TAB closed, one matched stone retained after F9 pan");
            }
            Console.WriteLine("PASS two F9 and Shift+F9 views, 18 charges, 14 Remnants, clean transition to different layout");
            app.mapBound=app.confirmBound=app.scanRegistered=app.clearRegistered=false;
            app.Close();mock.Close();return;
        }
        Key(MapKeyId,15);
        Check(app.digOverlay.Stage==DigStage.Error,"Minimap accepted");
        ToggleTab();
        source.Frame=0;app.OnShortcut(MapKeyId);
        ToggleTab();Pump(()=>!app.scanning);
        Check(!app.digOverlay.Visible&&app.dig.Draft==null,"Cancelled scan painted over closed TAB");
        source.Sequence.Enqueue(15);
        source.Sequence.Enqueue(0);
        source.Sequence.Enqueue(0);
        Key(MapKeyId,0);
        Check(source.Sequence.Count==0&&app.digOverlay.Stage==DigStage.Review&&app.dig.Draft?.Remaining==15,
            "Did not recover when TAB became visible");
        Key(Game.ClearId,0);
        Console.WriteLine("PASS transient TAB opening recovered on the third frame");
        Key(MapKeyId,14);
        Check(app.digOverlay.Stage==DigStage.Incomplete&&app.dig.Partial?.Cut.HasFlag(CutSide.Bottom)==true,"Missing clipped state");
        Key(AcceptKeyId,14);
        Check(app.digOverlay.Stage==DigStage.Incomplete,"Incomplete map warning lost");
        Check(app.dig.Map==null&&app.dig.Draft==null,"Confirmed an incomplete map");
        TickFrame(15);
        Check(!app.digOverlay.Visible,"Incomplete overlay stayed visible on TAB close");
        Key(Game.ScanId,5);
        Check(app.dig.Map==null&&app.dig.Readings.Count==0,"F7 accepted an incomplete map");
        Key(MapKeyId,0);
        Check(app.digOverlay.Stage==DigStage.Review&&app.dig.Map==null,"Map review");
        app.TrackMap(mock.Handle,box);
        ToggleTab();Pump(()=>!app.trackingBusy);
        Key(AcceptKeyId,15);
        Check(!app.digOverlay.Visible&&app.dig.Map==null&&app.dig.Draft!=null,"Hidden review reappeared or was confirmed");
        TickFrame(15);TickFrame(1);
        Check(app.digOverlay.Visible&&app.digOverlay.Stage==DigStage.Review,"Preview did not resume after a pan");
        Key(MapKeyId,1);Key(AcceptKeyId,1);
        Check(app.dig.Stones.Length==9&&app.digOverlay.Stage==DigStage.Ready,"Approval");
        TickFrame(16);
        Check(!app.digOverlay.Visible&&app.dig.Stones.Length==9,"Ready panel stayed visible over corner map");
        TickFrame(0);
        Check(app.digOverlay.Visible&&app.digOverlay.Stage==DigStage.Ready,"Lost approved map on TAB close");
        var pending=new RecipePick(new(new(45,120,455,41),"",1,false,1,Recipe:true),1,"Test",3,null,9);
        Check(app.dig.Record(new([],15,1920),[pending],Point.Empty)==0&&app.dig.PendingBook!=null,"Ambiguous reading discarded");
        Key(Game.ScanId,1);
        Check(app.dig.PendingBook!=null&&app.dig.Readings.Count==0,"Assigned the pending book without pointing");
        source.Target=Point.Add(box.Location,(Size)app.dig.Stones[2].P);
        Key(Game.ScanId,1);
        Check(app.dig.LastRead==3&&app.dig.Readings.Count==1&&app.dig.PendingBook==null&&app.digOverlay.Stage==DigStage.Assigned,"Manual F7 recovery failed");
        source.Target=Point.Empty;
        app.dig.Readings.Clear();
        Console.WriteLine("PASS TAB close during F9, incomplete / review / ready, shifted resume, pending book assignment");
        source.Cancel=true;
        Key(Game.ScanId,5);
        Check(!app.badges.Visible&&app.dig.Readings.Count==0,"F7 proceeded after dismiss");
        source.Cancel=false;
        for(int i=5;i<=13;i++){
            Key(Game.ScanId,i);
            if(i is 9 or 10){
                Check(app.dig.PendingBook!=null&&app.dig.LastRead==null&&app.badges.Visible,"Obscured player auto-assigned");
                source.Target=Point.Add(box.Location,(Size)app.dig.Stones[i-5].P);
                Key(Game.ScanId,1);
                source.Target=Point.Empty;
                Check(app.dig.LastRead==i-4&&app.digOverlay.Stage==DigStage.Assigned,"Manual correction of obscured stone failed");
                continue;
            }
            Check(app.dig.LastRead==i-4&&app.badges.Visible&&app.digOverlay.Stage==DigStage.Reward,$"F7 dual read {i}, last={app.dig.LastRead}, status={app.Status}, panel={app.digOverlay.Stage}, visible={app.badges.Visible}, {app.dig.Map?.Marks.Length} marks");
            if(i==5){
                TickFrame(15);
                Check(!app.digOverlay.Visible&&app.dig.Readings.Count==1,"Unfinished F7 panel on closed TAB");
            }
            if(i==6){
                Key(Game.ClearId,6);
                Check(!app.badges.Visible&&!app.digOverlay.Visible&&app.dig.Readings.Count==2,"Clear deleted map");
                ToggleTab();TickFrame(1);
                Check(!app.digOverlay.Visible&&!app.tracking,"TAB resumed the helper after F8");
            }
        }
        source.Frame=3;
        app.TrackMap(mock.Handle,Game.Bounds(mock.Handle));Pump(()=>!app.trackingBusy);
        Check(app.digOverlay.Stage==DigStage.Route&&app.dig.Remaining==14&&app.dig.Plan!=null,"Route not shown");
        var initialPlan=app.dig.Plan!;
        // A shortcut may arrive before the first paint.
        app.dig.Plan=initialPlan with{Decisions=Enumerable.Range(1,40)
            .Select(i=>initialPlan.Decisions[0] with{Id=i}).ToArray()};
        app.digOverlay.Present(box,app.dig,DigStage.Route,app.data);
        int pages=app.digOverlay.PageCount;
        Check(pages>1,"Long decision list has no pages");
        for(int i=1;i<=pages;i++){
            Key(AcceptKeyId,3);
            Check(app.digOverlay.DecisionPage==i%pages&&app.digOverlay.Visible&&app.dig.Complete&&
                app.digOverlay.Stage==DigStage.Route,"Paging triggered map approval or lost readings");
        }
        Key(AcceptKeyId,3);
        app.dig.Plan=initialPlan;
        app.digOverlay.Present(box,app.dig,DigStage.Route,app.data);
        Check(app.digOverlay.DecisionPage==0&&app.digOverlay.PageCount==1,"Old decision page persisted");
        Console.WriteLine("PASS confirm shortcut pages through 40 decisions, wraps and resets on replan");
        void CheckRoute(string path){
            TickFrame(3);
            Check(app.tracking&&app.digOverlay.Visible&&app.digOverlay.Stage==DigStage.Route&&
                app.digOverlay.VisiblePlan?.Steps.Length>0&&app.dig.Placed.Count==1&&app.dig.Readings.Count==9,
                path+" lost route or books, stage "+app.digOverlay.Stage);
        }
        source.PriceFrame=true;Key(Game.ScanId,3);source.PriceFrame=false;
        Check(app.badges.Visible&&app.session.Slots.Any(h=>h.Trial)&&app.tracking,"Ordinary F7 disabled tracking");
        app.HandleAnge(ActionKind.Clear);
        CheckRoute("Price dismissal");
        source.PriceFrame=true;Key(Game.ScanId,3);source.PriceFrame=false;
        Key(Game.ClearId,3);
        Check(!app.badges.Visible&&!app.guidePaused,"First F8 paused instead of clearing prices");
        CheckRoute("F8 after prices");
        source.EmptyFrame=true;Key(Game.ScanId,3);source.EmptyFrame=false;
        CheckRoute("Empty F7");
        source.FailNext=true;Key(Game.ScanId,3);CheckRoute("Failed F7");
        source.Cancel=true;Key(Game.ScanId,3);source.Cancel=false;
        CheckRoute("Cancelled F7");
        Key(Game.ScanId,3);
        Check(app.digOverlay.VisiblePlan==initialPlan&&app.digOverlay.Visible,"Map F7 interrupted route");
        Key(Game.ScanId,9);
        Check(app.dig.PendingBook!=null&&app.dig.CanRoute&&app.dig.Plan==initialPlan,"Unmatched price lost last plan");
        CheckRoute("Unmatched F7 followed by book close");
        Key(Game.ClearId,3);CheckRoute("Dismiss pending refresh");
        Check(app.dig.PendingBook==null&&app.dig.Plan==initialPlan,"Pending refresh changed plan");
        source.FailNext=true;Key(MapKeyId,3);CheckRoute("Failed F9");
        source.Frame=3;app.OnShortcut(MapKeyId);ToggleTab();Pump(()=>!app.scanning);
        ToggleTab();CheckRoute("TAB during F9");
        Key(MapKeyId,3);Key(Game.ClearId,3);CheckRoute("F8 cancel review");
        source.Frame=3;app.OnShortcut(Game.ScanId);ToggleTab();ToggleTab();Pump(()=>!app.scanning);
        CheckRoute("Rapid TAB during F7");
        source.HideCounter=true;
        for(int i=0;i<4;i++)TickFrame(3);
        Check(app.digOverlay.Visible&&app.digOverlay.Stage==DigStage.Lost&&app.digOverlay.VisiblePlan==initialPlan&&
            app.digOverlay.Trail.SequenceEqual(app.dig.Placed),"Covered counter removed future points");
        ToggleTab();ToggleTab();TickFrame(4);
        Check(app.digOverlay.Visible&&app.digOverlay.VisiblePlan==initialPlan&&app.digOverlay.ShownOffset==app.dig.Offset,
            "Lost plan not restored on panned TAB");
        source.HideCounter=false;CheckRoute("Recovered counter");
        var baseline=app.digOverlay.ShownOffset;
        var lockedPlan=app.digOverlay.VisiblePlan;
        var history=app.digOverlay.Trail.ToArray();
        foreach(var delta in new Point[]{new(10,-6),new(18,-14),new(26,-8),new(8,6),Point.Empty}){
            source.Pan=delta;
            app.trackDue=app.Now+5000;app.motionDue=0;
            app.TickDig(box);Pump(()=>!app.motionBusy);
            var expected=Point.Add(baseline,(Size)delta);
            Check(app.digOverlay.PinsAligned&&DigFrame.Distance(app.digOverlay.ShownOffset,expected)<=3&&
                lockedPlan==app.digOverlay.VisiblePlan&&app.digOverlay.Trail.SequenceEqual(history),
                $"Motion replay expected {expected}, saw {app.digOverlay.ShownOffset}");
        }
        app.trackDue=app.Now+5000;app.motionDue=0;app.TickDig(box);
        ToggleTab();Pump(()=>!app.motionBusy);
        Check(!app.digOverlay.Visible,"Late probe reopened TAB");
        ToggleTab();CheckRoute("TAB during map movement");
        Console.WriteLine("PASS Five map translations preserve guide, numbering and history. TAB cancels late samples.");
        Console.WriteLine("PASS F7 price, empty, unmatched, failed, dismissed, F8 return, F9 cancel, rapid TAB, covered counter and pan");
        // Simulate a different book at R8 before reading the real one again.
        var placed=app.dig.Placed.ToArray();
        var originalR8=app.dig.Readings[8].Pick;
        var previousR4=app.dig.Readings[4];
        app.dig.Readings[8]=new(8,[originalR8 with{Rune="Test",Chaos=0}]){ClickedRow=originalR8.Row};
        Key(Game.ScanId,12);
        Check(app.dig.PendingBook?.Id==8&&app.dig.Readings[8].Pick.Rune=="Test"&&app.tracking&&
            app.dig.Plan==initialPlan,"Changed book overwrote R8 or blocked committed route");
        Key(AcceptKeyId,12);
        Check(app.digOverlay.Stage==DigStage.Reward&&app.dig.Refreshed&&app.dig.RewardChanged&&app.dig.LastRead==8&&
            app.dig.Readings.Count==9&&app.dig.Readings[8].ClickedRow==null&&app.dig.Readings[8].Pick.Rune==originalR8.Rune&&
            app.dig.Readings[4]==previousR4&&app.dig.Plan==null&&app.tracking,"F7 did not update the changed book");
        Check(app.digOverlay.Describe().Any(line=>line.Text.Contains("yenilendi")||line.Text.Contains("refreshed")),"Missing refresh feedback");
        source.Frame=3;app.TrackMap(mock.Handle,Game.Bounds(mock.Handle));Pump(()=>!app.trackingBusy);
        Check(app.digOverlay.Stage==DigStage.Route&&app.dig.Plan!=null&&app.dig.Remaining==14&&
            placed.SequenceEqual(app.dig.Placed),"Refresh failed to replan from previous placement");
        Key(Game.ScanId,12);
        Check(app.dig.Refreshed&&!app.dig.RewardChanged&&app.dig.Readings.Count==9,"Unchanged F7 refresh");
        source.Frame=3;app.TrackMap(mock.Handle,Game.Bounds(mock.Handle));Pump(()=>!app.trackingBusy);
        Console.WriteLine("PASS F7 changed and unchanged R8, retained placements, route recalculated");
        var current=app.dig.Map! with{Remaining=14};
        var zero=current with{Remaining=0};
        var undo=current with{Remaining=15};
        Check(!app.ConfirmDigCount(zero)&&app.ConfirmDigCount(current)&&!app.ConfirmDigCount(zero),"False end on unstable counter");
        Check(!app.ConfirmDigCount(undo)&&app.ConfirmDigCount(undo),"Undo confirmation");
        Check(!app.ConfirmDigCount(zero)&&app.ConfirmDigCount(zero),"Final counter confirmation");
        var before=app.data;
        app.data=before with{Chaos=before.Chaos*2};
        var saved=app.dig.Readings[4].Pick.Chaos;
        var lockedPath=app.dig.Plan!.Steps.ToArray();
        app.RefreshExpeditionPrices();
        Check(app.dig.Plan?.Steps.SequenceEqual(lockedPath)==true&&app.dig.Readings[4].Pick.Chaos==saved*2&&app.digOverlay.VisiblePlan!=null,
            "Price update changed the fixed guide");
        app.data=before;app.RefreshExpeditionPrices();
        app.TrackMap(mock.Handle,Game.Bounds(mock.Handle));Pump(()=>!app.trackingBusy);
        Check(app.dig.Plan!=null&&app.dig.Readings[4].Pick.Chaos==saved,"Price recovery");
        source.Frame=15;app.TrackMap(mock.Handle,Game.Bounds(mock.Handle));Pump(()=>!app.trackingBusy);
        Check(!app.digOverlay.Visible&&app.dig.Remaining==14&&app.dig.Complete,
            $"Hidden TAB state={app.digOverlay.Stage}, counter={app.dig.Remaining}");
        app.lostFrames=MaxHiddenChecks-1;TickFrame(17);TickFrame(3);
        Check(!app.digOverlay.Visible&&app.dig.Readings.Count==9,"Hidden scans never paused");
        app.hiddenRetry=0;TickFrame(3);
        Check(app.tracking&&app.digOverlay.Visible&&app.digOverlay.Trail.Count==1,"Automatic retry lost the trail");
        source.FailNext=true;TickFrame(3);
        Check(!app.digOverlay.Visible&&app.dig.Placed.Count==1&&app.dig.Initial==15,"Capture error cleared trail");
        TickFrame(4);
        Check(app.digOverlay.Visible&&app.digOverlay.Trail.Count==1&&app.dig.Remaining==14,"Capture retry failed");
        ToggleTab();
        source.Frame=3;app.TrackMap(mock.Handle,Game.Bounds(mock.Handle));Pump(()=>!app.trackingBusy);
        Check(app.digOverlay.Visible&&app.digOverlay.Stage==DigStage.Route&&app.dig.Remaining==14,"Tracking did not recover");
        Key(Game.ClearId,3);
        ToggleTab();TickFrame(3);
        Check(!app.tracking&&app.dig.Complete&&!app.digOverlay.Visible,"F8 lost progress or reactivated");
        Key(Game.ClearId,15);TickFrame(15);
        Check(app.tracking&&!app.guidePaused&&!app.digOverlay.Visible,"F8 resumed over minimap");
        CheckRoute("F8 resume without F9");
        app.TrackMap(mock.Handle,box);Key(Game.ClearId,3);Pump(()=>!app.trackingBusy);
        Check(app.guidePaused&&!app.tracking&&!app.digOverlay.Visible,"Late tracking result overrode F8");
        Console.WriteLine("PASS deliberate F8 pause, mini hidden, F8 resume without rescan, stale result cancelled");
        Key(MapKeyId,4);
        Check(app.digOverlay.Stage==DigStage.Review&&app.digOverlay.Trail.Count==1,"Same-map review hid placement");
        Key(AcceptKeyId,4);
        Check(app.tracking&&app.dig.Complete,"Failed to resume");
        TickFrame(4);
        Check(app.dig.Initial==15&&app.dig.Remaining==14&&app.digOverlay.Trail.Count==1&&
            app.digOverlay.Visible&&app.digOverlay.Stage==DigStage.Route,"F9 reset placed sequence");
        ToggleTab();TickFrame(15);ToggleTab();TickFrame(3);
        Check(app.digOverlay.Trail.SequenceEqual(app.dig.Placed)&&app.dig.Placed.Count==1&&
            app.digOverlay.Visible&&app.digOverlay.Stage==DigStage.Route,"TAB reset placed sequence");
        app.mapBound=app.confirmBound=app.scanRegistered=app.clearRegistered=false;
        app.ExpeditionHelp.Checked=false;
        Check(app.dig.Map==null&&!app.tracking&&!app.digOverlay.Visible,"Failed to turn off");
        app.scanRegistered=true;
        Key(Game.ScanId,12);
        Check(app.badges.Visible&&!app.digOverlay.Visible,"Normal prices broken");
        app.scanRegistered=false;
        app.Close();mock.Close();
        Console.WriteLine("PASS F9 retry, Shift+F9, seven automatic and two explicit F7 reads, F8, tracking, resume, opt-out, normal prices");
    }
}
