namespace Kisiler;
sealed partial class Dashboard
{
    internal static void TestDesk(string folder,string[] paths,string pair,string lush,string[] nine,string twelve,Action<Form,string> capture)
    {
        Control.CheckForIllegalCrossThreadCalls=true;
        static void Require(bool ok,string label){if(!ok)throw new InvalidOperationException(label);}
        static void Wait(Func<bool> done){
            long end=Environment.TickCount64+15000;
            while(!done()){
                Application.DoEvents();Thread.Sleep(8);
                Require(Environment.TickCount64<end,"Desk timeout");
            }
            Application.DoEvents();
        }
        using var mock=new Form{ShowInTaskbar=false,Opacity=.01,StartPosition=FormStartPosition.Manual,
            FormBorderStyle=FormBorderStyle.None,Location=Point.Empty,ClientSize=new(1919,1079)};
        mock.Show();Application.DoEvents();
        var prices=new Prices(folder);
        using var a=new Dashboard(true,prices){ShowInTaskbar=false,Opacity=.01};
        a.Show();Application.DoEvents();
        a.data=Book.Seed;
        int next=paths.Length+2;
        var source=new Replay(mock.Handle,[..paths,pair,lush,..nine,twelve]);
        a.Source=source;a.active=true;a.lastGame=mock.Handle;a.scanRegistered=a.clearRegistered=a.mapBound=a.confirmBound=true;
        a.tip.Opacity=a.badges.Opacity=a.digOverlay.Opacity=.01;
        void Send(int key,int frame){
            source.Frame=frame;a.OnShortcut(key);Wait(()=>!a.scanning&&!a.Planning);
            Require(!a.digOverlay.Visible,"Unexpected map overlay");
        }
        Require(!a.ExpeditionHelp.Checked,"Help off at first start");
        source.PriceFrame=true;Send(Game.ScanId,0);source.PriceFrame=false;
        Require(a.badges.Visible&&a.desk==null,"Ordinary prices");
        a.ExpeditionHelp.Checked=true;
        a.mapBound=a.confirmBound=true;
        a.desk=new ExpeditionWindow(a){Opacity=.01,ShowInTaskbar=false};
        a.ShowDesk();
        var w=a.desk;
        var project=w.controlsByName["project"];var layer=a.digOverlay;
        var bounds=Game.Bounds(mock.Handle);
        void TabFrame(int index){
            source.Frame=index;a.trackDue=a.watchDue=0;a.TickDig(bounds);
            Wait(()=>!a.watching&&!a.Planning&&!a.motionBusy);
        }
        void Projected(string label){
            Require(layer.Visible&&layer.RouteOnly&&layer.PinsAligned&&layer.PanelBounds.IsEmpty&&layer.PageCount==1&&
                ReferenceEquals(layer.VisiblePlan,a.dig.Plan)&&layer.Trail.SequenceEqual(a.dig.Placed),
                $"{label} shown={layer.Visible} placed={a.dig.Placed.Count}, trail={layer.Trail.Count}, active={a.ProjectDesk}, plan={a.dig.Plan?.Steps.Length}, shownPlan={layer.VisiblePlan?.Steps.Length}");
        }
        void Painted(string file,string name){
            using var image=new Bitmap(file);
            layer.BackgroundImage=image;layer.BackgroundImageLayout=ImageLayout.None;
            try{capture(layer,name);}finally{layer.BackgroundImage=null;}
        }
        void Button(string key){var b=w.controlsByName[key];Require(b.Visible&&b.Enabled,"No button "+key);b.PerformClick();Wait(()=>!a.Planning);}
        void Save(string name)=>capture(w,name);
        void GuideTest(bool narrow=false){
            var state=(a.dig.Plan,a.dig.Map,a.dig.Draft,a.dig.PendingBook,a.SelectedStone,a.dig.Placed.Count,a.dig.Readings.Count);
            var hotkeys=Shortcuts.Current;
            var en=Ui.English;
            var button=w.controlsByName["guide"];
            Require(button.Visible&&button.Enabled&&button.AccessibleName!.Length>5,"Missing guide");
            button.PerformClick();
            var guide=w.Guide??throw new Exception("No guide");
            guide.Opacity=.01;
            Application.DoEvents();
            Require(w.Enabled&&a.Enabled&&w.ActiveTool==null&&guide.Visible,"Guide locked planner");
            button.PerformClick();Require(guide==w.Guide,"Duplicate guide");
            void Key(Keys key){
                FarmChecks.WaitForPlainInput();
                var msg=Message.Create(guide.Handle,0x100,(nint)key,0);
                Require(guide.PreProcessMessage(ref msg),"Guide key "+key);Application.DoEvents();
            }
            var panel=(Panel)guide.Controls["instructions"]!;
            if(narrow){
                guide.ClientSize=new(362,330);
                Shortcuts.Current=new(Keys.Control|Keys.F3,Keys.F6,Keys.F2,Keys.Shift|Keys.F2);
                Ui.English=true;w.Sync();
                string contents=string.Join(" ",panel.Controls.Cast<Control>().Select(c=>c.Text));
                Require(contents.Contains("Ctrl+F3")&&contents.Contains("Shift+F2")&&!contents.Contains("F7"),"Stale hotkeys");
            }
            for(int i=0;i<3;i++){
                var topic=(Button)guide.Controls["topic"+i]!;
                topic.Focus();topic.PerformClick();Application.DoEvents();
                Require(panel.AccessibleName==topic.Text&&!panel.HorizontalScroll.Visible&&panel.AutoScrollPosition.Y==0,"Guide topic");
                capture(guide,(narrow?"guide-small-":"guide-")+i);
                if(narrow){
                    Key(Keys.End);Require(panel.AutoScrollPosition.Y<0&&panel.Controls.Cast<Control>().Max(c=>c.Bottom)<=panel.ClientSize.Height,"Last tip unreachable");
                    capture(guide,"guide-end-"+i);
                    Key(Keys.Home);
                }
            }
            Key(Keys.Escape);Require(w.Guide==null&&w.Visible,"Esc did not return to planner");
            Ui.English=en;Shortcuts.Current=hotkeys;w.Sync();
            var f1=Message.Create(w.Handle,0x100,(nint)Keys.F1,0);
            Require(w.PreProcessMessage(ref f1)&&w.Guide!=null,"F1 did not open help");
            ((Button)w.Guide!.Controls["close"]!).PerformClick();
            Require(w.Guide==null&&state==(a.dig.Plan,a.dig.Map,a.dig.Draft,a.dig.PendingBook,a.SelectedStone,a.dig.Placed.Count,a.dig.Readings.Count),"Changed game state");
            Console.WriteLine("PASS modeless planner guide, 3 topics, keyboard, close, route retained, narrow="+narrow);
        }
        w.ClientSize=new(1170,768);Save("empty");
        GuideTest();
        a.ToggleDeskRoute();Require(!project.Visible&&!a.ProjectDesk,"No route button before approval");
        source.EmptyFrame=true;a.OnShortcut(MapKeyId);
        Require(w.controlsByName["guide"].Enabled&&w.controlsByName["guide"].Visible,"Guide unavailable while scanning");
        Require(a.scanning&&a.DeskMessage.Contains("okunuyor")&&!project.Visible&&!layer.Visible,"Loading showed route");
        Wait(()=>!a.scanning);source.EmptyFrame=false;
        Require(a.Board==null&&a.DeskMessage.Length>0,"Empty scan");Save("retry");
        Send(MapKeyId,paths.Length+1);Require(a.dig.Draft!=null,"Lush preview "+a.DeskMessage);
        Console.WriteLine("Lush "+string.Join(" ",a.Board!.Marks.GroupBy(m=>m.Kind).Select(g=>g.Key+"="+g.Count())));
        Console.WriteLine(string.Join(" ",a.Board!.Marks.Where(m=>m.Kind is Landmark.Unique or Landmark.Light or Landmark.Remnant).Select(m=>$"{m.Kind}@{m.X},{m.Y}")));
        Require(a.Board.Of(Landmark.Unique).Any(m=>DigFrame.Distance(m.P,new(252,238))<3)&&
            a.Board.Of(Landmark.Light).Any(m=>DigFrame.Distance(m.P,new(548,669))<3),"Lush Isle red and cave");
        Save("lush");Send(Game.ClearId,paths.Length+1);Require(w.Visible&&a.dig.Draft!=null,"F8 dismissed review");
        void Layer(int i){
            Button("layers");Require(w.layers.Items.Count==7,"Layers");
            w.layers.Items[i].PerformClick();w.layers.Close();Application.DoEvents();
        }
        Layer(1);Require(!w.canvas.Texture,"Texture layer");Save("outline");Layer(1);
        Layer(0);Require(w.canvas.Original,"Original");Layer(0);Button("cancel");
        Require(a.Board==null,"Cancelled preview left a phantom map");
        Send(MapKeyId,paths.Length+1);Button("accept");
        Require(!project.Visible,"Projection before books");
        void Transfer(bool enabled){
            Require(w.controlsByName["atlas"].Enabled,"Passive tree unavailable");
            Require(a.ApplyProfile(enabled?FarmProfile.Default:AtlasTree.Allocate(FarmProfile.Default,5,2)),"Could not save transfer setting");
            Wait(()=>!a.Planning);
            Require(a.dig.DisableTransfer!=enabled,"Switch did not take effect");
        }
        Transfer(false);Require(!project.Visible&&a.dig.Plan==null,"Atlas setting bypassed book checks");Transfer(true);
        var expected=ExpeditionChecks.WithTwelve(a.dig);a.DeskChanged();Wait(()=>!a.Planning);
        var future=a.dig.Plan!;
        var coordinates=future.Steps.Select(s=>w.canvas.ToView(s.Center)).ToArray();
        for(int frame=0;frame<3;frame++){
            source.Frame=next+nine.Length;a.watchDue=0;a.TickDesk(Game.Bounds(mock.Handle));
            Wait(()=>!a.watching&&!a.Planning);
            Require(a.dig.Plan==future&&a.dig.Placed.Count==12&&coordinates.Length==3&&
                coordinates.SequenceEqual(future.Steps.Select(s=>w.canvas.ToView(s.Center))),"Lost 13–15 on hidden count");
        }
        Require(a.AwaitingPlacement,"Missing previous-position notice");
        Save("twelve");Console.WriteLine("PASS Lush Isle fixed 12 + 3 under obscured HUD, simulated placement history");
        Require(project.Visible&&!layer.Visible&&!a.ProjectDesk,"Auto-enabled in-game guide");
        project.Focus();
        FarmChecks.WaitForPlainInput();
        RepaintChecks.SendMessage(project.Handle,0x100,(IntPtr)Keys.Space,0);
        RepaintChecks.SendMessage(project.Handle,0x101,(IntPtr)Keys.Space,0);
        Require(a.ProjectDesk&&project.Text=="Haritada gizle"&&!layer.Visible,"Space or early paint");
        TabFrame(next+nine.Length);
        Projected("No route while count covered");
        Require(layer.ShownOffset==expected&&layer.Trail.Count==12&&layer.VisiblePlan?.Steps.Length==3,"Missing 13–15 on TAB");
        Save("project-on");
        source.Tab=true;a.TickDig(bounds);source.Tab=false;
        Require(!layer.Visible&&a.ProjectDesk,"TAB close failed");
        source.EmptyFrame=true;TabFrame(1);source.EmptyFrame=false;
        Require(!layer.Visible&&a.dig.Plan==future,"No map still drew a route");
        Button("watch");w.Hide();TabFrame(paths.Length+1);
        Projected("No projection with hidden planner or tracking off");
        Require(layer.ShownOffset==Point.Empty,"Wrong origin");
        Painted(lush,"map-12");
        a.ShowDesk();Button("project");Button("watch");
        Require(!layer.Visible&&!a.ProjectDesk&&future==a.dig.Plan&&a.dig.Placed.Count==12,"Hiding lost the plan");
        Button("project");TabFrame(next+nine.Length);
        Projected("Could not resume after TAB");
        Console.WriteLine("PASS opt-in via Space, TAB close and restore, hidden planner, 12 blue + 3 remaining, hidden HUD, off without reset");
        Send(MapKeyId,paths.Length);
        Require(!project.Visible&&!a.ProjectDesk,"Projection in preview");
        Require(a.CanSwitch,"Double map "+a.DeskMessage);Save("choose");
        Button("a");Button("accept");Require(a.dig.Stones.Length==4&&a.dig.Map?.Site?.Selected==0,"A");
        var first=a.dig;
        Button("b");Button("accept");Require(a.dig.Stones.Length==4&&a.dig.Map?.Site?.Selected==1,"B");Save("site-b");
        Button("a");Require(first==a.dig,"Area switch");
        void FillSite(int index){
            var e=a.dig;
            var pick=new RecipePick(new(new(45,120,455,41),"",1,false,1,Recipe:true),1,"Test",2,"Bond",3);
            foreach(var stone in e.Stones)Require(e.Record(e.Map!,[pick],stone.P)>0,"Site book");
            a.DeskChanged();Wait(()=>!a.Planning);
            Require(project.Visible&&!a.ProjectDesk&&!layer.Visible,"Other area opted into projection");
            Button("project");TabFrame(paths.Length);Projected("Regular site "+index);
            Require(layer.AnchorMap?.Site?.Selected==index&&layer.VisiblePlan?.Steps.Length is >0 and <=5,"Mixed areas");
            Painted(pair,"map-site-"+index);
        }
        FillSite(0);
        Button("b");Require(!layer.Visible&&!project.Visible,"A leaked into B");FillSite(1);
        Button("project");Button("a");TabFrame(paths.Length);Projected("Did not restore A");
        Button("b");TabFrame(paths.Length);Require(!layer.Visible&&!a.ProjectDesk,"B display preference lost");
        Button("a");
        Console.WriteLine("PASS Rockpools 4+4, separate A/B route visibility and charge budgets with test books");
        a.SaveDesk();a.journalTask.GetAwaiter().GetResult();
        var dual=DeskJournal.Read(DeskJournal.PathFor(prices,a.data),a.data.League)!;
        Require(dual.Current.Restore(a.data).Session.Map?.Site?.Selected==0&&dual.Other?.Restore(a.data).Session.Map?.Site?.Selected==1,"Saved pair");
        Console.WriteLine("PASS prices without Help, empty/error, Lush, both sites, independent sessions");
        Send(MapKeyId,1);Require(a.dig.Draft!=null&&a.BoardStones.Length==14,"Grand preview "+a.DeskMessage);
        Save("preview");Send(Game.ScanId,2);Require(a.dig.Draft!=null,"No approval gate");
        Require(a.BackgroundMap?.Contours?.Length>100,"No TAB contour image");
        w.SelectStone(4);Require(w.rows.SelectedIndex==3,"Preview selection");
        Send(AcceptKeyId,1);Require(a.dig.Map!=null&&a.dig.Stones.Length==14,"14 stones");
        for(int i=2;i<paths.Length;i++){
            // With unobstructed strips the game supplies enough evidence for
            // automatic R5. Hide that cue here to exercise the manual path.
            source.CoverButtons=i==6;
            Send(Game.ScanId,i);
            source.CoverButtons=false;
            if(i==6){
                var pending=a.dig.PendingBook;
                var prompt=a.lastNote;
                Require(pending!=null&&prompt.Value.Contains(Shortcuts.Current.ClearName)&&prompt.Value.Contains("TAB"),"R5 prompt "+prompt.Value+" / "+a.DeskMessage);
                w.Hide();Send(Game.ClearId,i);
                Require(w.Visible&&a.dig.PendingBook==pending&&a.Notes.Waiting!=null,"F8 lost the book");
                Send(Game.ScanId,1);
                Require(a.dig.PendingBook==pending&&a.dig.Readings.Count==4,"Guessed an unpointed stone");
                source.Target=Point.Add(bounds.Location,(Size)a.dig.Stones[4].P);
                Send(Game.ScanId,1);source.Target=Point.Empty;
                Require(a.dig.LastRead==5&&a.dig.PendingBook==null&&a.Notes.Images.ContainsKey(5),"TAB binding");
                Console.WriteLine("PASS planner F8, empty TAB pointer, R5 via F7 on the map");
                a.dig.Readings.Remove(5);a.Notes.Images.Remove(5);
                source.CoverButtons=true;Send(Game.ScanId,6);source.CoverButtons=false;
                w.Refresh();Application.DoEvents();
                var icon=w.canvas.PointToScreen(Point.Round(w.canvas.ToView(a.dig.Stones[4].P)));
                Require(!w.PointBook(w.PointToScreen(new(5,5)))&&w.PointBook(icon)&&a.dig.LastRead==5&&
                    a.dig.PendingBook==null&&a.Notes.Images.ContainsKey(5),"Planner pointer failed to bind R5");
                Console.WriteLine("PASS planner map pointer assigns R5 only when the stone is under the cursor");
            }
            if(a.dig.PendingBook!=null){w.SelectStone(i-1);Button("assign");}
            Require(a.dig.Readings.ContainsKey(i-1),"Wrong book "+(i-1));
            if(i==5){
                Save("reading");w.SelectStone(0);Button("filter");Save("missing");Button("filter");
                w.SelectStone(1);Button("move");w.SelectStone(5);Button("assign");
                Require(!a.dig.Readings.ContainsKey(1)&&a.dig.Readings.ContainsKey(5),"Reassign");
                w.SelectStone(5);Button("move");w.SelectStone(1);Button("assign");
            }
            if(i<paths.Length-1)Require(a.dig.Plan==null&&!project.Visible,"Early plan or map toggle");
        }
        Require(a.dig.Plan?.Steps.Length>0&&a.Notes.Images.Count==14,"No plan or saved books");
        // Verisium can change the recipes and their lengths on an occupied stone.
        // Replay the original R5 screenshot as the new book after a simulated reroll.
        var correct=a.dig.Readings[5];
        var priorPick=correct.Options[0] with{Name="Previous recipe",Waves=correct.Options[0].Waves+2,Rune="Power"};
        var previousBook=new DigReading(5,[priorPick]){ClickedRow=1};
        var initialPlan=a.dig.Plan;
        var neighbour=a.dig.Readings[6];
        var previousSize=w.ClientSize;
        a.dig.Readings[5]=previousBook;
        source.CoverButtons=true;Send(Game.ScanId,6);source.CoverButtons=false;
        Require(a.dig.PendingBook?.Id==0&&a.dig.Readings[5]==previousBook,"Covered book overwrote a stone");
        Send(AcceptKeyId,6);
        Require(a.dig.PendingBook?.Id==0&&a.dig.Readings[5]==previousBook&&a.dig.Plan==initialPlan,"Unpointed approval overwrote R5");
        var pendingPhoto=a.Notes.Waiting;
        w.Hide();
        source.Target=Point.Add(bounds.Location,(Size)a.dig.Stones[4].P);
        Send(Game.ScanId,1);source.Target=Point.Empty;
        a.ShowDesk();Application.DoEvents();
        Require(a.dig.PendingBook?.Id==5&&a.dig.Readings[5]==previousBook&&a.dig.Plan==initialPlan,"Pointing overwrote a saved stone");
        Save("reroll");
        var promptR5=a.lastNote;
        var notice=promptR5.Value;
        Console.WriteLine($"R5 pending={a.dig.PendingBook?.Id} message={notice} display={w.rows.Items[0]}");
        Require(w.rows.Items[0]!.ToString()!.Contains(correct.Options[0].Name)&&
            w.controlsByName["assign"].Text.Contains("R5"),"Stale recipe or unnamed update action");
        Send(AcceptKeyId,1);
        Require(a.dig.LastRead==5&&a.dig.PendingBook==null&&a.dig.Readings[5].Matches(correct.Options)&&
            a.dig.Readings[5].ClickedRow==null&&a.dig.Readings[6]==neighbour&&a.dig.Readings.Count==14&&
            pendingPhoto!=null&&a.Notes.Images[5]==pendingPhoto&&a.Notes.Waiting==null&&a.dig.Plan!=null&&
            !ReferenceEquals(a.dig.Plan,initialPlan),"Pointed R5 could not confirm the changed book or recalculate");
        Require(notice.Contains("R5")&&notice.Contains(Shortcuts.Current.ConfirmName),"No on-screen confirmation instruction");
        Console.WriteLine("PASS Verisium change, pointer on occupied TAB icon, confirm, clear stale row, new photo and route");
        // Same recipes, different wave count only. A second F7 over the
        // open book must not erase a verified target or confirm it by itself.
        var rolled=a.dig.Readings[5];
        var waveOnly=rolled with{Options=rolled.Options.Select(p=>p with{Waves=p.Waves+1}).ToArray()};
        a.dig.Readings[5]=waveOnly;
        var committed=a.dig.Plan;
        waveOnly.PlacedRow=1;
        Send(Game.ScanId,6);
        Send(AcceptKeyId,6);
        Require(a.dig.PendingBook?.Id==5&&!w.controlsByName["assign"].Enabled&&
            a.dig.Readings[5]==waveOnly&&a.dig.Plan==committed,"A placed stone was overwritten");
        Button("discard");waveOnly.PlacedRow=null;
        Send(Game.ScanId,6);
        Require(a.dig.PendingBook?.Id==5,"R5 not recognised from its own open book");
        Send(Game.ScanId,6);
        Require(a.dig.PendingBook?.Id==5&&a.dig.Readings[5]==waveOnly,"Repeated open-book F7 lost the pending R5");
        w.ClientSize=new(738,497);Save("reroll-small");
        Ui.English=true;w.Sync();Save("reroll-en");Ui.English=false;w.Sync();
        w.ClientSize=previousSize;
        w.rows.SelectedIndex=1;RepaintChecks.SendMessage(w.rows.Handle,0x100,(IntPtr)Keys.Enter,0);
        Require(a.dig.PendingBook?.ClickedRow==2&&waveOnly.ClickedRow==null&&a.dig.Plan==committed,"Pending row changed the old route");
        Button("discard");
        Require(a.dig.PendingBook==null&&a.dig.Plan==committed&&a.dig.Readings[5]==waveOnly&&a.Notes.Waiting==null,"Cancel damaged old book");
        Send(Game.ScanId,6);
        w.SelectStone(0);w.Refresh();Application.DoEvents();
        var fifth=Point.Round(w.canvas.ToView(a.dig.Stones[4].P));
        Mouse(0x201,fifth,1);Mouse(0x202,fifth);
        Require(a.SelectedStone==5&&w.controlsByName["assign"].Enabled,"Mouse did not select occupied R5");
        Button("assign");
        Require(a.dig.Readings[5].Matches(correct.Options)&&a.dig.Plan!=null&&!ReferenceEquals(a.dig.Plan,committed)
            &&a.dig.PendingBook==null&&a.dig.Readings[6]==neighbour,"Named update button did not apply new waves");
        Console.WriteLine("PASS wave-only refresh, repeated F7, preview, cancel, narrow TR/EN and mouse update on planner");
        w.SelectStone(0);Save("route");
        for(int round=0;round<3;round++){
            w.ClientSize=new(738,497);w.Refresh();Application.DoEvents();
            w.ClientSize=new(1170,768);w.Refresh();Application.DoEvents();
        }
        var currentPlan=a.dig.Plan;
        Button("marks");Require(w.Targets&&w.MapItems.Any(m=>MapSymbols.Step(a.dig,m.P)>0),"No route coverage for secondary targets");
        Save("route-list");Button("marks");Require(a.dig.Plan==currentPlan,"Inspecting changed the plan");
        Require(project.Visible&&!a.ProjectDesk,"Projection carried over to new map");
        Button("project");TabFrame(1);Projected("Grand preview");
        Painted(paths[1],"map-route");Save("route-on");
        source.Pan=new(19,12);a.motionDue=0;a.trackDue=a.Now+1500;
        a.TickDig(bounds);Wait(()=>!a.motionBusy);
        Require(DigFrame.Distance(layer.ShownOffset,source.Pan)<=2,"Lost fast motion on planner TAB");
        source.Pan=Point.Empty;TabFrame(1);
        var original=a.dig.Plan;
        TabFrame(0);Projected("Pan");
        Require(layer.ShownOffset!=Point.Empty&&ReferenceEquals(original,a.dig.Plan),"Pan replanned or no translation");
        Painted(paths[0],"map-pan");
        TabFrame(2);Require(!layer.Visible&&a.ProjectDesk,"Drew on a book");
        TabFrame(5);Require(!layer.Visible,"Mini map accepted as TAB");
        TabFrame(1);Projected("No return after book");
        TabFrame(paths.Length+1);Require(!layer.Visible,"Projection appeared on unrelated map");
        source.FailNext=true;TabFrame(1);Require(!layer.Visible&&a.dig.Plan==original,"Capture failure");
        TabFrame(1);Projected("No return after capture failure");
        a.trackDue=0;a.TickDig(bounds);
        Require(a.watching,"Missing asynchronous capture");Button("project");Wait(()=>!a.watching);
        Require(!layer.Visible&&!a.ProjectDesk&&a.dig.Plan==original,"Delayed capture revived hidden layer");
        Console.WriteLine("PASS route-only Grand, map motion, book, mismatch, failed capture, switch off during capture");
        void Key(Keys key)=>RepaintChecks.SendMessage(w.canvas.Handle,0x100,(IntPtr)key,0);
        void Mouse(int msg,Point p,int flags=0)=>RepaintChecks.SendMessage(w.canvas.Handle,msg,flags,(p.Y<<16)|(p.X&0xffff));
        w.canvas.Focus();Key(Keys.Right);Key(Keys.Enter);Require(a.SelectedStone==1,"Keyboard selection");
        Button("back");Button("plus");Button("minus");Button("fit");Application.DoEvents();
        var sixth=Point.Round(w.canvas.ToView(a.dig.Stones[5].P));
        Mouse(0x201,sixth,1);Mouse(0x202,sixth);Require(a.SelectedStone==6,"Mouse selection");
        Save("detail");
        w.ClientSize=new(738,497);Save("narrow");
        Ui.English=true;w.Sync();Save("english");Ui.English=false;w.Sync();
        w.rows.SelectedIndex=0;RepaintChecks.SendMessage(w.rows.Handle,0x100,(IntPtr)Keys.Enter,0);Wait(()=>!a.Planning);
        Require(a.dig.Readings[6].ClickedRow==1,"Manual reward row");
        Button("recommended");Require(a.dig.Readings[6].ClickedRow==null,"Automatic reward row");
        w.BeginInvoke(new Action(()=>{
            var photo=Application.OpenForms.Cast<Form>().Single(f=>f.Text=="R6");
            Require(photo.BackgroundImage?.Width>=400,"Book image");photo.Opacity=.01;
            capture(photo,"book");photo.Close();
        }));
        Button("photo");
        Button("compact");Save("compact");GuideTest(true);Button("project");TabFrame(1);Projected("Compact projection");
        Button("project");Button("compact");w.ClientSize=new(1170,768);
        Button("back");
        Require(a.Notes.Alternative==null,"Alternative calculated before comparison");
        var compare=a.PrepareComparison();Wait(()=>compare.IsCompleted);compare.GetAwaiter().GetResult();
        Button("alternative");
        Require(a.Notes.More,"Missing alternative");Button("alternative");
        var plan=a.dig.Plan!;
        var path=plan.Steps.Select(s=>s.Center).ToArray();
        var broken=path.ToArray();broken[0]=new Point(0,0);
        Require(DigPlanner.Evaluate(a.dig,broken,[],[])==null,"Accepted impossible edit");
        var edited=DigPlanner.Evaluate(a.dig,path,[],[]);
        Require(edited!=null&&edited.Included.Order().SequenceEqual(plan.Included.Order()),"Replay geometry");
        a.EditDesk(edited!);Button("undo");Require(a.dig.Plan==plan,"Undo");
        var last=Point.Round(w.canvas.ToView(path[^1]));
        var penultimate=Point.Round(w.canvas.ToView(path[^2]));
        void Drag(Point end){
            FarmChecks.WaitForPlainInput();
            Mouse(0x201,last,1);Mouse(0x200,end,1);Mouse(0x202,end);Application.DoEvents();
        }
        Drag(new(7,6));Require(a.dig.Plan==plan&&a.Notes.Undo==null,"Invalid drag moved step");
        Drag(new((last.X*2+penultimate.X)/3,(last.Y*2+penultimate.Y)/3));
        Require(a.Notes.Undo==plan&&a.dig.Plan!.Steps[^1].Center!=path[^1],"No mouse edit");
        Save("drag");
        Button("watch");Button("project");TabFrame(1);Projected("Manual drag ignored");
        Button("project");Button("watch");
        a.journalTask.GetAwaiter().GetResult();
        var manual=DeskJournal.Read(DeskJournal.PathFor(prices,a.data),a.data.League)!.Current.Restore(a.data);
        Require(manual.Note.Edited&&manual.Session.Plan!.Steps.Select(s=>s.Center).SequenceEqual(a.dig.Plan!.Steps.Select(s=>s.Center)),"Saved edits");
        var movedPlan=a.dig.Plan!;
        Button("undo");Require(a.dig.Plan==plan,"Mouse undo");
        a.EditDesk(movedPlan);
        Transfer(false);
        a.journalTask.GetAwaiter().GetResult();
        var restored=DeskJournal.Read(DeskJournal.PathFor(prices,a.data),a.data.League)!.Current.RestoreFor(a.data,a.Profile);
        Require(restored.Session.DisableTransfer&&restored.Note.Edited&&
            restored.Session.Plan!.Steps.Select(s=>s.Center).SequenceEqual(manual.Session.Plan!.Steps.Select(s=>s.Center))&&
            restored.Session.Plan.Decisions.All(d=>d.Supplies==null&&d.BoostedWaves==0),"Saved Atlas choice or manual edits");
        Transfer(true);
        Console.WriteLine("PASS Atlas menu, pre-book gate, saved setting and original drag geometry");
        Button("undo");Require(a.dig.Plan!.Steps.Select(s=>s.Center).SequenceEqual(path),"Undo after Atlas switch");
        Button("plan");Require(a.dig.Plan!=null,"Replanning");
        w.SelectStone(2);Button("include");Require(a.Notes.Include.Contains(2)&&a.dig.Plan!.Included.Contains(2),"Required R2");
        Button("skip");Require(!a.Notes.Include.Contains(2)&&!a.dig.Plan!.Included.Contains(2),"Excluded R2");
        Button("skip");Button("back");
        Console.WriteLine("PASS keyboard selection, zoom, click, valid and rejected drag, undo, include and exclude");
        Button("project");TabFrame(1);Projected("Before F7");
        Send(Game.ScanId,2);
        Require(a.badges.Visible&&a.session.Slots.Any(s=>s.Recipe),"No F7 price overlay for book");
        TabFrame(2);Require(!layer.Visible&&a.badges.Visible,"Route covered the open book");
        TabFrame(1);Projected("Book close did not restore the guide");
        Require(!a.badges.Visible&&a.session.Slots.Length==0,"Stale prices on TAB");
        var keep=a.dig.Plan;source.PriceFrame=true;Send(Game.ScanId,1);source.PriceFrame=false;
        Require(keep==a.dig.Plan&&a.dig.Readings.Count==14,"Lost guide on F7");
        Send(Game.ClearId,1);Require(keep==a.dig.Plan,"Clear lost route");
        TabFrame(1);Projected("Lost TAB guide on F7/F8");a.Clear();
        a.RefreshDeskPrices();Wait(()=>!a.Planning);
        Require(a.dig.Plan!=null&&a.Notes.Images.Count==14,"Repricing erased route");
        w.Hide();Send(Game.ClearId,1);Require(w.Visible&&a.dig.Plan!=null,"F8 did not reopen route");
        Console.WriteLine("PASS 14 books, 14 crops, missing filter, reassign, route gate, alternative, safe edit, compact and price lookup");
        a.SaveDesk();a.journalTask.GetAwaiter().GetResult();
        using var b=new Dashboard(true,prices){Opacity=.01,ShowInTaskbar=false};
        b.data=Book.Seed;
        Require(!b.ExpeditionHelp.Checked&&!b.UseDesk&&b.dig.Map==null&&b.desk==null,"Saved map enabled help on restart");
        b.ExpeditionHelp.Checked=true;Wait(()=>!b.Planning);
        Console.WriteLine("PASS new session starts with help off, explicit activation loads the saved map");
        Require(!b.Notes.ShowOnMap&&b.dig.Readings.Count==14&&b.Notes.Images.Count==14&&b.dig.Plan!=null&&b.Notes.Map!=null,
            "Restore "+b.DeskMessage);
        Send(MapKeyId,next+1);Button("accept");
        Require(a.dig.Stones.Length==9&&a.dig.Readings.Count==0,"New map kept unrelated books");
        for(int i=5;i<=13;i++){
            Send(Game.ScanId,next+i);
            if(a.dig.PendingBook!=null){w.SelectStone(i-4);Button("assign");}
        }
        Require(a.dig.Plan!=null&&a.dig.Readings.Count==9,"Nine-book run");
        void Tick(int frame){
            source.Frame=next+frame;a.watchDue=0;a.TickDesk(Game.Bounds(mock.Handle));Wait(()=>!a.watching&&!a.Planning);
        }
        w.SelectStone(0);var stable=a.BackgroundMap;
        Button("watch");Tick(3);Require(a.dig.Placed.Count==0,"Tracking switch");
        Button("watch");Button("project");TabFrame(next+3);Projected("Placement not drawn");Button("project");
        Require(a.dig.Placed.Count==1&&a.dig.Remaining==14&&a.dig.Plan?.Steps.Length>0,"Placement and route");
        var guide=a.dig.Plan;source.HideCounter=true;Tick(4);source.HideCounter=false;Tick(15);
        Require(a.dig.Plan==guide&&a.dig.Placed.Count==1&&ReferenceEquals(a.BackgroundMap,stable),"Counter or TAB loss moved map");
        Save("progress");
        a.journalTask.GetAwaiter().GetResult();
        var saved=DeskJournal.Read(DeskJournal.PathFor(prices,a.data),a.data.League)!.Current.Restore(a.data);
        Require(saved.Session.Placed.SequenceEqual(a.dig.Placed)&&saved.Session.Remaining==14,"Missing progress after reload");
        Console.WriteLine("PASS new map, nine books, placement, hidden counter, TAB, saved trail and fixed background");
        a.DeskSwitch.PerformClick();Require(!w.Visible&&!a.UseDesk,"Cannot switch to overlay");
        a.DeskSwitch.PerformClick();Require(w.Visible&&a.UseDesk&&a.dig.Placed.Count==1,"Mode switch lost history");
        Button("project");TabFrame(next+3);Projected("After restoring planner");
        a.ExpeditionHelp.Checked=false;
        Require(!w.Visible&&!layer.Visible,"Help still visible");
        source.PriceFrame=true;Send(Game.ScanId,0);source.PriceFrame=false;
        Require(a.badges.Visible&&a.dig.Map==null,"Normal mode altered");
        Directory.CreateDirectory(prices.Folder);var journal=DeskJournal.PathFor(prices,a.data);File.WriteAllText(journal,"[broken");
        a.ExpeditionHelp.Checked=true;Require(a.dig.Map==null&&a.DeskMessage.Length>0,"Broken file accepted");
        a.RefreshDeskPrices();a.journalTask.GetAwaiter().GetResult();
        Require(File.ReadAllText(journal)=="[broken","Overwrote file without a new map");
        a.NewBoard();a.journalTask.GetAwaiter().GetResult();Require(!File.Exists(journal),"New map didn't clear file");
        a.ExpeditionHelp.Checked=false;
        Console.WriteLine("PASS disk restore, manual recipe, book view, mode switch, ordinary prices, corrupt save and explicit reset");
    }
}
