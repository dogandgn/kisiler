namespace Kisiler;

sealed partial class Dashboard
{
    internal static void TestCay(string folder,string tab,string book,string journal,Action<Form,string> capture)
    {
        static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        Ui.English=false;
        var site=DeskJournal.Read(journal,Book.Seed.League)!.Current;
        var (e,n)=site.Restore(Book.Seed);
        Check(e.Map!.Area=="Scorched Cay"&&e.Stones.Length==7,"Scorched Cay fixture");
        using var picture=new Bitmap(tab);
        var survey=new Vision(picture).ReadDig(survey:true);
        var shift=e.Map.OffsetTo(survey)??throw new Exception("TAB shift");
        var projected=e.Stones.Select(m=>Point.Add(m.P,(Size)shift)).ToArray();
        Console.WriteLine($"TAB {shift} R6={projected[5]} R7={projected[6]}");
        Check(projected.All(p=>survey.Of(Landmark.Remnant).Any(s=>DigFrame.Distance(p,s.P)<=4)),"Missing TAB marker");
        using var screen=new Bitmap(book);
        var v=new Vision(screen,Book.Seed);
        var rows=RecipePick.Read(v,v.Scan(),Book.Seed);
        var view=v.ReadBookMap(e.Map,rows,n.Map);
        Console.WriteLine(string.Join(" / ",rows.Select(p=>$"{p.Name} x{p.Hit.Quantity} {p.Waves} {p.Rune}")));
        Console.WriteLine($"Strips={string.Join(',',view.Strips)} R{e.Identify(view,Point.Empty,true)}");
        using var mock=new Form{ShowInTaskbar=false,Opacity=.01,StartPosition=FormStartPosition.Manual,
            FormBorderStyle=FormBorderStyle.None,Location=Point.Empty,ClientSize=screen.Size};
        mock.Show();Application.DoEvents();
        var prices=new Prices(folder);
        using var a=new Dashboard(true,prices){ShowInTaskbar=false,Opacity=.01};
        a.Show();Application.DoEvents();a.data=Book.Seed;
        a.Source=new Replay(mock.Handle,[book]);a.active=true;a.lastGame=mock.Handle;
        a.tip.Opacity=a.badges.Opacity=a.digOverlay.Opacity=.01;
        a.ExpeditionHelp.Checked=true;a.dig=e;a.notes[e]=n;
        a.desk=new ExpeditionWindow(a){Opacity=.01,ShowInTaskbar=false};
        a.ShowDesk();a.scanRegistered=a.clearRegistered=a.mapBound=a.confirmBound=true;
        var w=a.desk;w.ClientSize=new(1199,775);w.SelectStone(5);Application.DoEvents();
        var canvas=w.canvas;
        var r6=e.Stones[5].P;
        var chest=site.Marks.Single(m=>m.Kind==Landmark.Mystery&&DigFrame.Distance(m.P,r6)<9);
        void CheckMap(string stage,bool zoom=false){
            canvas.FitMap();
            if(zoom)canvas.Zoom(5,Point.Round(canvas.ToView(r6)));
            canvas.Refresh();capture(w,stage);
            var stone=Point.Round(canvas.ToView(r6));
            var pin=Point.Round(canvas.ToView(chest.P));
            Check(canvas.At(stone)==6&&canvas.RewardAt(stone)==null,stage+" R6 intercepted");
            Check(zoom?canvas.RewardAt(pin)==chest:canvas.RewardAt(new(stone.X-14,stone.Y+2))==chest,
                stage+" close chest is not selectable");
            Check(e.Stones[5].P==r6&&e.Map.Marks.Contains(chest),stage+" altered map coordinates");
            Console.WriteLine($"{stage} R6={stone} chest={pin}");
        }
        CheckMap("map");
        var kept=e.Readings.ToArray();
        void Scan(){
            a.OnShortcut(Game.ScanId);
            long end=Environment.TickCount64+15000;
            while(a.scanning||a.Planning){
                Application.DoEvents();Thread.Sleep(8);
                Check(Environment.TickCount64<end,"F7 timeout");
            }
            Application.DoEvents();
            Console.WriteLine($"F7 {a.DeskMessage} count={e.Readings.Count} pending={e.PendingBook?.Id}");
        }
        Scan();CheckMap("scan");
        Check(e.LastRead==6&&e.Readings.Count==6&&e.PendingBook==null,"Expected automatic R6");
        Check(a.badges.Visible&&e.Readings[6].Options.Length>=8,"Visible book rows");
        string[] skills=["Conductive Runes","Repulsion","Frostflame Nova","Fragments Of The Past","Eternal March","Detonate Living"];
        var options=e.Readings[6].Options;
        Check(options.Take(6).Select(o=>o.Name).SequenceEqual(skills.Select(s=>s+" (Level 20)"))&&
            options.Take(6).All(o=>o.Waves==4&&o.Rune=="Life")&&options[6].Name=="Verisium Pile"&&
            options[6].Chaos==null&&options[7].Name=="Concussive Runes"&&
            options.Take(8).All(o=>o.Hit.Quantity==1),"Incorrect skill, level, rune, pile or support");
        Scan();
        Check(e.LastRead==6&&e.Refreshed&&e.PendingBook==null&&e.Readings.Count==6&&
            kept.All(p=>ReferenceEquals(e.Readings[p.Key],p.Value)),"Repeated F7 modified another book");
        Check(DeskJournal.Read(DeskJournal.PathFor(prices,Book.Seed),Book.Seed.League)!.Current.Books.Length==6,"F7 persistence");
        CheckMap("zoom",true);
        w.ClientSize=new(820,540);Application.DoEvents();
        CheckMap("narrow");
        void Click(Point p){
            RepaintChecks.SendMessage(canvas.Handle,0x201,1,(p.Y<<16)|p.X);
            RepaintChecks.SendMessage(canvas.Handle,0x202,0,(p.Y<<16)|p.X);
            Application.DoEvents();canvas.Refresh();
        }
        var narrow=Point.Round(canvas.ToView(r6));
        Click(new(narrow.X-14,narrow.Y+2));
        Check(w.Picked==chest&&w.Targets,"Click did not open the chest");
        Click(Point.Round(canvas.ToView(r6)));
        Check(!w.Targets&&a.SelectedStone==6,"Chest prevented selecting R6");
        for(int i=0;i<7;i++)RepaintChecks.SendMessage(canvas.Handle,0x100,(int)Keys.Right,0);
        RepaintChecks.SendMessage(canvas.Handle,0x100,(int)Keys.Enter,0);
        Check(a.SelectedStone==7,"Keyboard selection after R6");
        canvas.Loot=false;canvas.Refresh();
        Check(canvas.At(Point.Round(canvas.ToView(r6)))==6&&
            canvas.RewardAt(Point.Round(canvas.ToView(chest.P)))==null,"Hidden layer intercepted R6");
        RewardChecks.Run();
        Console.WriteLine("PASS Scorched Cay F7, R6, repeated scan, retained R1–R5, persisted book");
    }
}
