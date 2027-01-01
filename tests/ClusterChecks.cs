namespace Kisiler;
sealed partial class Dashboard
{
    internal static void TestUniqueBook(string folder,string book,string geometry,Action<Form,string> capture)
    {
        static void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);}
        var site=System.Text.Json.JsonSerializer.Deserialize<SavedSite>(File.ReadAllText(geometry))!;
        var map=new DigFrame(site.Marks,site.Initial,site.Width){Area=site.Area};
        Expedition Fresh()=>Expedition.Restore(map,site.Order,site.Initial,[],[],1,[],null);
        using var mock=new Form{ShowInTaskbar=false,Opacity=.01,StartPosition=FormStartPosition.Manual,
            FormBorderStyle=FormBorderStyle.None,Location=Point.Empty,ClientSize=new(1919,1079)};
        mock.Show();Application.DoEvents();
        var prices=new Prices(folder);
        using var app=new Dashboard(true,prices){ShowInTaskbar=false,Opacity=.01};
        app.Show();Application.DoEvents();
        app.data=Book.Seed;
        app.Source=new Replay(mock.Handle,[book]);app.active=true;app.lastGame=mock.Handle;
        app.tip.Opacity=app.badges.Opacity=app.digOverlay.Opacity=.01;
        app.ExpeditionHelp.Checked=true;
        app.dig=Fresh();
        app.desk=new ExpeditionWindow(app){Opacity=.01,ShowInTaskbar=false};
        app.ShowDesk();
        var planner=app.desk;
        app.scanRegistered=app.clearRegistered=app.mapBound=app.confirmBound=true;
        app.OnShortcut(Game.ScanId);
        long end=Environment.TickCount64+18000;
        while(app.scanning||app.Planning){
            Application.DoEvents();Thread.Sleep(8);
            Check(Environment.TickCount64<end,"Book scan timed out");
        }
        Application.DoEvents();
        var hits=app.session.Slots.Where(h=>h.Recipe).ToArray();
        using var image=new Bitmap(book);
        var picks=RecipePick.Read(new Vision(image,app.data),hits,app.data);
        Console.WriteLine(string.Join(" / ",picks.Select(p=>$"{p.Name} qty={p.Hit.Quantity} waves={p.Waves} rune={p.Rune}")));
        Console.WriteLine($"Desk {app.DeskMessage} mini={app.dig.UsedMini} pending={app.dig.PendingBook!=null}");
        capture(planner,"scan");
        Check(app.badges.Visible&&hits.Length==3&&hits.All(h=>h.HasBadge),"Price overlay");
        Check(picks.Select(p=>p.Name).SequenceEqual(["Unique Ring","Unique Belt","Unique Amulet"])&&
            picks.All(p=>p.Hit.Quantity==1&&p.Waves==3&&p.Chaos==null),"Unique book recognition");
        Check(app.dig.UsedMini&&app.dig.Readings.Keys.SequenceEqual([1])&&app.dig.PendingBook==null,"Expected R1");
        Console.WriteLine("PASS F7 quantity-free Unique book, no made-up price");
        void ScanAgain(){
            app.OnShortcut(Game.ScanId);
            long stop=Environment.TickCount64+12000;
            while(app.scanning||app.Planning){
                Application.DoEvents();Thread.Sleep(8);
                Check(Environment.TickCount64<stop,"F7 retry timed out");
            }
            Application.DoEvents();
        }
        var first=app.lastNote;
        Check(first.Value.Contains("R1 ")&&first.Value.Contains("1/15")&&first.Value.Contains("kaydedildi"),"New book notice");
        Check(hits.All(h=>Badges.RewardPrice(h,app.data,out _)=="Sabit fiyat yok"),"Random Unique quote");
        ScanAgain();
        var refreshed=app.lastNote;
        Check(refreshed.Value.Contains("R1 güncellendi")&&app.dig.Readings.Count==1&&app.dig.Refreshed,"Refresh notice");
        app.dig=Fresh();
        app.ReadDeskBook(image,Game.Bounds(mock.Handle),new DigFrame([],15,map.Width),picks,hits,Point.Empty,app.data);
        Check(app.dig.PendingBook!=null,"Missing pending book");
        app.dig.PendingBook!.ClickedRow=2;
        ScanAgain();
        Check(app.dig.LastRead==1&&app.dig.PendingBook==null&&app.dig.Readings[1].ClickedRow==2&&
            app.dig.Readings.Count==1&&app.Notes.Images.ContainsKey(1),"F7 retry lost the selected reward or photo");
        Console.WriteLine("PASS pending book -> fresh F7 on open book -> R1, selection kept and refresh distinguished");
        if(site.Books is [{Id:1}]){
            var restored=site.Restore(app.data);
            var current=restored.Session;
            var original=current.Readings[1];
            var choice=original.ClickedRow;
            var reference=current.Map!;
            // A cropped screenshot can omit the last row or column of the
            // client area. Exercise both sizes without resampling the text.
            foreach(var offset in new[]{Point.Empty,new Point(1,0),new Point(0,1),new Point(1,1)}){
                using var client=new Bitmap(1920,1080);
                using(var g=Graphics.FromImage(client))g.DrawImageUnscaled(image,offset);
                var scan=new Vision(client,app.data);
                var rows=RecipePick.Read(scan,scan.Scan(),app.data);
                var view=scan.ReadBookMap(reference,rows,restored.Note.Map);
                int id=current.Record(view,rows,Point.Empty);
                Console.WriteLine($"1920x1080 {offset} R{id} rows={rows.Length} bars={view.Strips.Length} refreshed={current.Refreshed} changed={current.RewardChanged}");
                Check(id==1&&current.Refreshed&&!current.RewardChanged&&current.PendingBook==null&&
                    current.Readings.Count==1&&current.Readings[1].ClickedRow==choice,"R1 refresh on full client");
            }
            Console.WriteLine("PASS restored R1, unchanged rows and choice at all four crop offsets");
        }
        if(site.Picture?.Contours!=null){
            var vision=new Vision(image,app.data);
            var seen=vision.ReadBookMap(map,picks);
            var delta=map.BookMiniOffset(seen)!.Value;
            var icon=Point.Add(site.Order[0].P,(Size)delta);
            var sparse=seen with{Marks=seen.Marks.Where(m=>DigFrame.Distance(m.P,icon)<=4).ToArray()};
            Console.WriteLine($"R1 {icon}, sparse {sparse.Marks.Length}, strips {string.Join(",",sparse.Strips)}");
            Check(Fresh().Identify(sparse,Point.Empty,true)==0,"Single icon without contour");
            var found=vision.MatchBookContours(map,sparse,site.Picture);
            var displaced=site.Picture with{Bounds=site.Picture.Bounds with{X=site.Picture.Bounds.X+61,Y=site.Picture.Bounds.Y+49}};
            Check(vision.MatchBookContours(map,sparse,displaced).BookRegistration==null,"Wrong background accepted");
            var mismatch=map with{Area="Different"};
            Check(Expedition.Restore(mismatch,site.Order,site.Initial,[],[],1,[],null).Identify(found,Point.Empty,true)==0,
                "Reused book registration on another map");
            Check(Fresh().Identify(found,Point.Empty,true)==1,"R1 map linework");
            Check(Fresh().Identify(found with{Strips=[]},Point.Empty,true)==0,"Contours without bar");
            Check(vision.MatchBookContours(map,sparse with{Strips=[]},site.Picture).BookRegistration==null,"Missing strip");
            // Also run the full scanner after blocking the nearby icon pixels
            // in a throwaway test frame, including the fast-to-full scan fallback.
            using var partialFrame=new Bitmap(image);
            using(var mask=Graphics.FromImage(partialFrame)){
                double s=image.Height/1080d;
                foreach(var m in seen.Marks.Where(m=>m.Kind!=Landmark.Player&&m.X>map.Width-277&&m.Y<270&&DigFrame.Distance(m.P,icon)>5))
                    mask.FillRectangle(Brushes.Black,(int)Math.Round(m.X*s)-9,(int)Math.Round(m.Y*s)-9,19,19);
            }
            var reader=new Vision(partialFrame,app.data);
            var newPicks=RecipePick.Read(reader,reader.Scan(),app.data);
            var rescanned=reader.ReadBookMap(map,newPicks,site.Picture);
            Check(rescanned.BookRegistration!=null&&Fresh().Record(rescanned,newPicks,Point.Empty)==1,"Sparse screenshot end-to-end");
            Console.WriteLine("PASS covered neighbours through full screenshot reader and R1 record");
            Console.WriteLine("PASS single icon + saved contours + matching world strip");
        }

        app.dig=Fresh();
        app.ReadDeskBook(image,Game.Bounds(mock.Handle),new DigFrame([],15,map.Width),picks,hits,Point.Empty,app.data);
        Check(app.dig.PendingBook!=null&&app.dig.Readings.Count==0&&app.Notes.Waiting!=null,"No manual fallback");
        capture(planner,"waiting");
        void Click(string key){
            var b=planner.controlsByName[key];
            Check(b.Visible&&b.Enabled,"No button "+key);b.PerformClick();Application.DoEvents();
        }
        var photo=app.Notes.Waiting;
        var unread=picks.Select(p=>p with{Hit=p.Hit with{Quantity=null}}).ToArray();
        app.ReadDeskBook(image,Game.Bounds(mock.Handle),map,unread,hits,site.Order[1].P,app.data);
        Check(ReferenceEquals(photo,app.Notes.Waiting)&&app.dig.PendingBook!.Matches(picks),"Lost waiting photo after failed scan");
        var point=Point.Round(planner.canvas.ToView(app.dig.Stones[7].P));
        RepaintChecks.SendMessage(planner.canvas.Handle,0x201,1,(point.Y<<16)|(point.X&0xffff));
        RepaintChecks.SendMessage(planner.canvas.Handle,0x202,0,(point.Y<<16)|(point.X&0xffff));
        Check(app.SelectedStone==8,"Select R8 on planner map");
        capture(planner,"selected");
        var normal=planner.ClientSize;
        planner.ClientSize=new(738,497);capture(planner,"narrow");planner.ClientSize=normal;
        Click("assign");
        Check(app.dig.Readings.ContainsKey(8)&&app.dig.PendingBook==null&&app.Notes.Images.ContainsKey(8),"Assign");
        Click("move");planner.rows.SelectedIndex=12;
        RepaintChecks.SendMessage(planner.rows.Handle,0x100,(IntPtr)Keys.Enter,0);
        Check(app.SelectedStone==13,"Select R13 with Enter");
        Click("assign");
        Check(app.dig.Readings.Keys.SequenceEqual([13])&&app.Notes.Images.Keys.SequenceEqual([13]),"Reassign");
        capture(planner,"assigned");
        app.SaveDesk();app.journalTask.GetAwaiter().GetResult();
        var saved=DeskJournal.Read(DeskJournal.PathFor(prices,app.data),app.data.League)!.Current.Restore(app.data);
        Check(saved.Session.Readings[13].Options.All(p=>p.Hit.Quantity==1&&p.Chaos==null)&&saved.Note.Images.ContainsKey(13),"Restore");
        Console.WriteLine("PASS manual R8, correction to R13 and saved book photo");
        var deferred=Fresh();
        Check(deferred.Record(new([],15,map.Width),picks,Point.Empty)==0&&deferred.PendingBook!=null,"Pending");
        Check(deferred.Record(map,picks,Point.Empty,true)==0&&deferred.PendingBook!=null,"Unpointed F7");
        Check(deferred.Record(map,picks,site.Order[7].P,true)==8&&deferred.PendingBook==null,"TAB + F7");
        Console.WriteLine("PASS deferred F7 on TAB accepts pointed R8 only");
    }
    internal static void TestCluster(string folder,string map,string[] books,Action<Form,string> capture,string? field=null,string? panel=null)
    {
        static void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);}
        static void Wait(Func<bool> done){
            long end=Environment.TickCount64+18000;
            while(!done()){
                Application.DoEvents();Thread.Sleep(8);
                Check(Environment.TickCount64<end,"Cluster test timed out");
            }
            Application.DoEvents();
        }
        using var mock=new Form{ShowInTaskbar=false,Opacity=.01,StartPosition=FormStartPosition.Manual,
            FormBorderStyle=FormBorderStyle.None,Location=Point.Empty,ClientSize=new(1919,1079)};
        mock.Show();Application.DoEvents();
        using var app=new Dashboard(true,new Prices(folder)){ShowInTaskbar=false,Opacity=.01};
        app.Show();Application.DoEvents();
        app.data=Book.Seed;
        var replay=new Replay(mock.Handle,[..books,map,field??map]);
        app.Source=replay;app.active=true;app.lastGame=mock.Handle;
        app.tip.Opacity=app.badges.Opacity=app.digOverlay.Opacity=.01;
        app.ExpeditionHelp.Checked=true;
        app.desk=new ExpeditionWindow(app){Opacity=.01,ShowInTaskbar=false};
        app.ShowDesk();
        var planner=app.desk;
        app.scanRegistered=app.clearRegistered=app.mapBound=app.confirmBound=true;
        void Key(int key,int frame){
            replay.Frame=frame;app.OnShortcut(key);
            Wait(()=>!app.scanning&&!app.Planning&&!app.watching);
        }
        void FivePrices(string stage){
            Check(app.badges.Visible&&app.session.Slots.Count(h=>h.Recipe&&h.HasBadge)==5,
                stage+" expected five price badges, got "+app.session.Slots.Length);
            Console.WriteLine("PASS F7 "+stage+" 5 book prices");
        }
        Key(Game.ScanId,2);
        FivePrices("before first map");
        Key(Game.ClearId,2);
        Key(MapKeyId,books.Length);
        var draft=app.dig.Draft??throw new InvalidOperationException(app.DeskMessage);
        var pair=draft.Of(Landmark.Currency).Where(m=>m.X>1250).OrderBy(m=>m.X).ToArray();
        Check(draft.Remaining==15&&app.BoardStones.Length==14&&DigFrame.Distance(app.BoardStones[12].P,new(1278,296))<2,"R13 or budget changed");
        Check(pair.Length==2&&DigFrame.Distance(pair[0].P,new(1268,291))<2&&DigFrame.Distance(pair[1].P,new(1289,297))<2
            &&draft.Of(Landmark.Currency).Length==9&&draft.Of(Landmark.Rare).Length==3,"R13 flanking rewards");
        var canvas=planner.canvas;
        var fixedItems=draft.Marks.Where(m=>MapSymbols.Order.Contains(m.Kind)).ToArray();
        Check(fixedItems.Length==26&&draft.Of(Landmark.Unique).Length==6&&draft.Of(Landmark.Light) is [{X:1039,Y:475}]
            &&draft.Of(Landmark.Special).Length==3&&draft.Of(Landmark.Mystery).Length==1&&draft.Of(Landmark.Waystone).Length==3,"Other targets");
        void CheckView(string label){
            capture(planner,label);
            foreach(var m in label=="zoomed"?pair:fixedItems){
                var p=Point.Round(canvas.ToView(m.P));
                bool found=false;
                for(int y=p.Y-62;y<=p.Y+62&&!found;y++)
                for(int x=p.X-62;x<=p.X+62&&!found;x++)
                    found=canvas.RewardAt(new(x,y))==m;
                Check(found,"Hidden "+m+" in "+label);
            }
            Check(canvas.RewardAt(Point.Round(canvas.ToView(app.BoardStones[12].P)))==null,"Diamond stole R13");
        }
        planner.ClientSize=new(1919,1009);CheckView("preview");
        var pos=Point.Round(canvas.ToView(draft.Of(Landmark.Light).Single().P));
        RepaintChecks.SendMessage(canvas.Handle,0x201,1,(pos.Y<<16)|pos.X);
        RepaintChecks.SendMessage(canvas.Handle,0x202,0,(pos.Y<<16)|pos.X);
        Check(planner.Targets&&planner.rows.Items.Count==26&&planner.Picked?.Kind==Landmark.Light,"Entrance click");
        capture(planner,"isaretler");
        planner.rows.SelectedIndex=1;
        Check(planner.Picked?.Kind==Landmark.Unique,"Target list");
        planner.controlsByName["marks"].PerformClick();
        Check(!planner.Targets&&planner.rows.Items.Count==14&&app.dig.Draft==draft,"Back to review");
        void Shortcut(Keys key){
            var input=Message.Create(planner.Handle,0x100,(IntPtr)key,0);
            Check(planner.PreProcessMessage(ref input),"Shortcut not handled "+key);
        }
        Shortcut(Keys.M);Check(planner.Targets,"M target navigation");
        Shortcut(Keys.Escape);Check(!planner.Targets&&app.dig.Draft==draft,"Esc cancelled map instead of list");
        planner.ClientSize=new(738,497);CheckView("narrow");
        planner.controlsByName["marks"].PerformClick();capture(planner,"dar");planner.controlsByName["marks"].PerformClick();
        canvas.Zoom(3);canvas.EnsureVisible(app.BoardStones[12].P);CheckView("zoomed");
        canvas.Loot=false;canvas.FitMap();canvas.Refresh();
        Check(canvas.RewardAt(Point.Round(canvas.ToView(pair[0].P)))==null,"Hidden layer intercepts mouse");
        canvas.Loot=true;canvas.Refresh();
        Console.WriteLine("PASS Stagnant Basin 14 Remnants, 15 charges, 9 Currency, 3 Rare, R13 + 2 rewards, narrow and zoom");
        planner.Location=Point.Empty;planner.TopMost=true;
        Key(Game.ScanId,2);
        FivePrices("in preview");
        Check(!planner.Visible&&app.coveredByPrices&&app.dig.Readings.Count==0&&draft==app.dig.Draft,"Pinned planner covered the book or stored a draft reading");
        using(var image=new Bitmap(books[2])){
            using var backdrop=image.Clone(app.badges.Bounds,image.PixelFormat);
            app.badges.BackgroundImage=backdrop;
            try{capture(app.badges,"prices");}finally{app.badges.BackgroundImage=null;}
            using var preview=new Preview(image,app.session.Slots,app.data,true){Opacity=.01,ShowInTaskbar=false};
            preview.Show();capture(preview,"book-prices");
        }
        Key(Game.ScanId,2);FivePrices("repeated F7");
        Check(!planner.Visible&&app.coveredByPrices&&app.scannedBookMap==null,"Repeat scan covered prices or armed previous map");
        Key(Game.ClearId,2);
        Check(!app.badges.Visible&&planner.Visible&&planner.TopMost&&draft==app.dig.Draft,"F8 lost pinned window or draft");
        planner.Location=new(885,60);
        Key(Game.ScanId,2);
        Check(planner.Visible&&!app.coveredByPrices&&app.badges.Visible,"Unobstructed planner disappeared");
        Key(Game.ClearId,2);planner.Location=Point.Empty;
        Key(Game.ScanId,2);
        Key(MapKeyId,books.Length);
        Check(planner.Visible&&!app.badges.Visible&&app.dig.Draft!.Of(Landmark.Currency).Length==9,"Repeated F9 after F7");
        planner.TopMost=false;
        Key(AcceptKeyId,books.Length);
        Key(Game.ScanId,2);
        FivePrices("on unrelated map");
        Key(Game.ClearId,2);
        Key(MapKeyId,1);Key(AcceptKeyId,1);Key(Game.ScanId,2);
        FivePrices("on matching map");
        Check(app.dig.Readings.ContainsKey(1)&&app.dig.Readings.Count==1&&app.scannedBookMap==app.dig.Map,"Book not assigned");
        Key(Game.ClearId,2);
        replay.PriceFrame=true;Key(Game.ScanId,2);replay.PriceFrame=false;
        Check(app.badges.Visible&&app.session.Slots.Any(s=>s.Trial)&&app.dig.Readings.Count==1,"Ordinary F7");
        Key(Game.ClearId,2);
        Check(!app.badges.Visible&&app.dig.Readings.Count==1,"F8 removed a stone");
        if(field!=null&&panel!=null){
            Key(Game.ScanId,books.Length+1);
            Check(FieldNote.Parse(default,app.dig.PendingField).Kind==FieldKind.Radius&&app.dig.Fields.Length==0&&app.dig.Readings.Count==1,
                "F7 must read the visible ground panel, without saving the wrong point. "+app.DeskMessage);
            var where=app.dig.Map!.Of(Landmark.Special).First().P;
            planner.SelectStone(0);planner.controlsByName["effect"].PerformClick();
            Check(planner.ChoosingPoint,"No location selection");
            Shortcut(Keys.Escape);Check(!planner.ChoosingPoint&&app.dig.Fields.Length==0,"Cancel placement");
            using var sample=new Bitmap(panel);
            var read=FieldReader.Read(sample);
            using(var dialog=new FieldEditor(where,null,read){Opacity=.01,ShowInTaskbar=false}){
                dialog.Show();capture(dialog,"etki");
                Check(dialog.Value is {Percent:25,Kind:FieldKind.Artifacts},"Confirm panel");
                var input=dialog.Controls.OfType<TextBox>().Single();
                var effect=dialog.Controls.OfType<ComboBox>().Single();
                var amount=dialog.Controls.OfType<NumericUpDown>().Single();
                void EnterText(string s){
                    input.Focus();input.Text=s;effect.Focus();Application.DoEvents();
                }
                EnterText("Monsters are Immune to Cold Damage\r\nRunic Monsters are Duplicated");
                Check(dialog.Value is {Kind:FieldKind.DuplicateRunic,Percent:0}&&!amount.Enabled&&
                    dialog.Controls.OfType<Panel>().SelectMany(panel=>panel.Controls.OfType<System.Windows.Forms.Label>()).Any(l=>l.Text.Contains("Risk")),"Risk or duplicate modifier absent");
                capture(dialog,"bagisiklik");
                EnterText("50% increased number of Rare Monsters");
                Check(dialog.Value is {Kind:FieldKind.RareCount,Percent:50}&&amount.Enabled,"Numeric bonus after duplication");
                effect.SelectedIndex=(int)FieldKind.RunicFlag;
                Check(!amount.Enabled&&dialog.Value is {Kind:FieldKind.RunicFlag,Percent:0},"Flag required a number");
                capture(dialog,"runik-bayrak");
                EnterText("Monsters have 20% increased Effectiveness");
                Check(amount.Enabled&&dialog.Value is {Kind:FieldKind.Effectiveness,Percent:20},"Monster effectiveness");
                EnterText("Unknown effect");
                Check(dialog.Value is {Kind:FieldKind.Other,Percent:0},"Carried stale reward to unknown tooltip");
                EnterText(read);
                Check(dialog.Value is {Percent:25,Kind:FieldKind.Artifacts},"Original text could not be restored");
                Console.WriteLine("PASS edit immunity, duplicate, rare count, unknown effect and original text");
            }
            void Confirm(string button){
                planner.BeginInvoke(()=>{
                    var dialog=Application.OpenForms.OfType<FieldEditor>().Single();
                    dialog.Opacity=.01;
                    dialog.Controls.OfType<Button>().Single(b=>b.Text==button).PerformClick();
                });
                if(button=="Sil")planner.EditField(where);
                else{
                    canvas.FitMap();canvas.Refresh();
                    Point? target=null;
                    for(int y=0;y<canvas.Height&&target==null;y++)
                    for(int x=0;x<canvas.Width;x++)
                        if(canvas.RewardAt(new(x,y))?.P==where){target=new(x,y);break;}
                    if(target is not Point pt)throw new Exception("Unreachable special marker");
                    RepaintChecks.SendMessage(canvas.Handle,0x204,2,(pt.Y<<16)|pt.X);
                }
                Application.DoEvents();
                Check(planner.Enabled&&planner.ActiveTool==null,"Effect editor did not close");
            }
            Confirm("Doğrula ve kaydet");
            Check(app.dig.Fields is [{Kind:FieldKind.Radius}]&&planner.Picked?.P==where&&planner.Targets,"Target binding");
            capture(planner,"kayit");
            Confirm("Sil");Check(app.dig.Fields.Length==0&&app.dig.Readings.Count==1,"Remove effect only");
            Console.WriteLine("PASS ground F7, confirm position, saved point, removal and book preservation");
        }
        Console.WriteLine("PASS pinned window, F8 restore, repeated F9, saved stone and ordinary prices");
        app.mapBound=app.confirmBound=app.scanRegistered=app.clearRegistered=false;
        TestOverlapShapes(map,draft,books[1]);
    }
    static void TestOverlapShapes(string path,DigFrame reference,string secondMap)
    {
        using var image=new Bitmap(path);
        // Cover real samples with an unrelated icon from the same screenshot.
        // Leave an isolated copy as a control for phantom neighbours.
        using var scene=new Bitmap(1920,1080);
        List<(Point Center,Landmark Kind)> expected=[];
        using var second=new Bitmap(secondMap);
        var more=new Vision(second,Book.Seed).ReadDig(survey:true);
        static string Describe(DigFrame f)=>string.Join(" ",f.Marks.GroupBy(m=>m.Kind).OrderBy(g=>g.Key).Select(g=>g.Key+"="+g.Count()));
        Console.WriteLine("Other Basin "+Describe(more));
        Console.WriteLine("Basin "+Describe(reference));
        var kinds=new[]{Landmark.Currency,Landmark.Rare,Landmark.Unique,Landmark.Waystone,
            Landmark.Special,Landmark.Light,Landmark.Mystery,Landmark.Remnant,Landmark.Golden,Landmark.Violet};
        var samples=kinds.Select(k=>k is Landmark.Golden or Landmark.Violet?
            more.Of(k).First():reference.Of(k).First(m=>m.X<1200)).ToArray();
        void Stamp(Graphics g,Marker m,Point center){
            var source=m.Kind is Landmark.Golden or Landmark.Violet?second:image;
            int x=(int)Math.Round(m.X*source.Height/1080d),y=(int)Math.Round(m.Y*source.Height/1080d);
            using var stamp=source.Clone(new Rectangle(x-6,y-6,13,13),source.PixelFormat);
            g.DrawImageUnscaled(stamp,center.X-6,center.Y-6);
            expected.Add((center,m.Kind));
        }
        using(var g=Graphics.FromImage(scene)){
            g.Clear(Color.FromArgb(32,28,25));
            void Icon(Marker m,Point center)=>Stamp(g,m,center);
            var stone=reference.Of(Landmark.Remnant).First(m=>m.X==822);
            int row=0;
            foreach(var icon in samples.Take(8)){
                int y=200+row++*75;
                Icon(icon,new(265,y));
                int col=0;
                foreach(Point offset in new Point[]{new(-10,0),new(10,0),new(0,-10),new(0,10),new(8,5),new(-8,-5)}){
                    int x=450+col++*190;
                    Icon(icon,new(x+offset.X,y+offset.Y));
                    Icon(stone,new(x,y));
                }
                // Reverse the layering. A reward may cover a Remnant too.
                Icon(stone,new(1610,y));Icon(icon,new(1620,y));
            }
        }
        var vision=new Vision(scene,Book.Seed);
        foreach(bool survey in new[]{false,true}){
            long start=Environment.TickCount64;
            var result=vision.ReadDig(survey:survey);
            var missing=expected.Where(m=>!result.Marks.Any(n=>n.Kind==m.Kind&&DigFrame.Distance(n.P,m.Center)<2)).ToArray();
            var extra=result.Marks.Where(n=>!expected.Any(m=>m.Kind==n.Kind&&DigFrame.Distance(n.P,m.Center)<2)).ToArray();
            Console.WriteLine($"partial={survey} {Environment.TickCount64-start} ms {expected.Count-missing.Length}/{expected.Count}, extra {extra.Length}");
            if(survey&&(missing.Length!=0||extra.Length!=0||result.Marks.Length!=expected.Count))
                throw new InvalidOperationException("Overlap regression. Missing "+string.Join(" ",missing)+", unexpected "+string.Join(" ",extra.Select(m=>m.ToString())));
        }
        Console.WriteLine("PASS 8 symbol types, 6 overlap directions, reverse layering, control samples and no phantom points");
        // Test every foreground/background combination of the ten static
        // symbols. Two batches keep each survey below the 120-marker cap.
        for(int batch=0;batch<2;batch++){
            expected.Clear();
            using(var g=Graphics.FromImage(scene)){
                g.Clear(Color.FromArgb(32,28,25));
                for(int row=0;row<5;row++)
                for(int col=0;col<samples.Length;col++){
                    int x=215+col*137,y=182+row*140;
                    Stamp(g,samples[row+5*batch],new(x-10,y));
                    Stamp(g,samples[col],new(x,y));
                }
            }
            var result=new Vision(scene,Book.Seed).ReadDig(survey:true);
            var lost=expected.Where(e=>!result.Marks.Any(m=>m.Kind==e.Kind&&DigFrame.Distance(m.P,e.Center)<2)).ToArray();
            if(lost.Length!=0||result.Marks.Length!=expected.Count)
                throw new InvalidOperationException($"Pairs {batch+1} {result.Marks.Length} marks. Missing "+string.Join(" ",lost));
        }
        Console.WriteLine("PASS 100 ordered pairs of static symbols at 10 px separation, both points recovered");
        foreach(int height in new[]{720,768,900,1079,1440}){
            using var resized=new Bitmap(image,(int)Math.Round(image.Width*(double)height/image.Height),height);
            var frame=new Vision(resized,Book.Seed).ReadDig(survey:true);
            var targets=reference.Marks.Where(m=>MapSymbols.Order.Contains(m.Kind)).ToArray();
            if(frame.Marks.Count(m=>MapSymbols.Order.Contains(m.Kind))!=targets.Length||
                targets.Any(m=>!frame.Of(m.Kind).Any(a=>DigFrame.Distance(a.P,m.P)<3)))
                throw new InvalidOperationException(height+"p "+Describe(frame));
            Console.WriteLine("PASS "+height+"p 26 static symbols and no duplicates");
            var cluster=frame.Marks.Where(m=>m.X>1250&&m.Y<340).OrderBy(m=>m.X).ToArray();
            if(cluster is not [{Kind:Landmark.Currency},{Kind:Landmark.Remnant},{Kind:Landmark.Currency}]||
                DigFrame.Distance(cluster[0].P,new(1268,291))>2||DigFrame.Distance(cluster[1].P,new(1278,296))>2||
                DigFrame.Distance(cluster[2].P,new(1289,297))>2)throw new InvalidOperationException(height+"p R13 cluster");
            Console.WriteLine($"PASS {height}p R13 group "+string.Join(" ",cluster.Select(m=>$"{m.Kind}@{m.X},{m.Y}")));
        }
    }
}
