namespace Kisiler;

static partial class ExpeditionChecks
{
    // Lush Isle. The Checkpoint text crosses the trigger. One stone is
    // underneath a rare chest, another is flush against a currency icon.
    static readonly Point[] LushStones=[new(418,197),new(346,232),new(245,239),new(312,259),
        new(530,348),new(539,410),new(490,445),new(509,496),new(549,509),new(800,545),
        new(499,563),new(382,588),new(705,610),new(496,710)];
    internal static void CheckLush(DigFrame frame,string label,Point pan=default)
    {
        var stones=frame.Of(Landmark.Remnant);
        Require(frame.Valid&&!frame.Regular&&frame.Edges==CutSide.None&&frame.Remaining==15&&
            frame.Triggers() is [var trigger]&&DigFrame.Distance(trigger,new(633+pan.X,476+pan.Y))<=3&&
            stones.Length==14&&LushStones.All(p=>stones.Any(m=>DigFrame.Distance(m.P,Point.Add(p,(Size)pan))<=3)),
            $"{label} got {stones.Length} stones, {frame.Triggers().Length} triggers, {frame.Remaining} charges, {frame.Edges}, contour {frame.Cut}");
    }
    internal static void Trigger(string full,string shifted,Action<DigOverlay,string> save)
    {
        Ui.English=false;
        using var image=new Bitmap(full);
        using var moved=new Bitmap(shifted);
        var basis=new Vision(image).ReadDig(survey:true);
        var reader=new Vision(moved);
        var frame=reader.ReadDig(review:true).Verify(reader.ReadDig(survey:true))??throw new Exception("Unstable TAB");
        var pan=new Point(671,-12);
        Require(basis.OffsetTo(frame)==pan,"Wrong map alignment");
        CheckLush(frame,"Covered trigger",pan);
        var run=new Expedition();run.Review(frame);
        Require(run.Draft!=null&&run.Map==null,"F9 did not stop for confirmation");
        using var overlay=new DigOverlay{Opacity=.01,BackgroundImage=moved,BackgroundImageLayout=ImageLayout.Stretch};
        overlay.Present(new Rectangle(Point.Empty,moved.Size),run,DigStage.Review,Book.Seed);
        Application.DoEvents();overlay.Refresh();Game.DwmFlush();save(overlay,"review");
        overlay.Hide();
        Require(run.Accept()&&run.Remaining==15&&run.MissingIds.Count()==14&&!run.CanRoute,"Shift+F9");
        var order=run.Stones;
        run.Review(basis);
        Require(run.Accept()&&order.Select((s,i)=>DigFrame.Distance(s.P,Point.Add(run.Stones[i].P,(Size)pan))).All(d=>d<=3),
            "Pan changed numbering");
        Console.WriteLine("PASS covered trigger on bright terrain, 14 stones, 15 charges, review, approval and pan");
        foreach(int h in new[]{720,768,900,1440}){
            using var scaled=new Bitmap(moved,new Size(h==768?1366:h*16/9,h));
            CheckLush(new Vision(scaled).ReadDig(survey:true),h+"p",pan);
            using(var g=Graphics.FromImage(scaled)){
                using var outline=new Pen(Color.FromArgb(111,112,140),2);
                g.DrawLine(outline,scaled.Width/2,0,scaled.Width/2+10,h/12);
            }
            Require(new Vision(scaled).ReadDig(survey:true).Cut.HasFlag(CutSide.Top),h+"p top crop missed");
        }
        foreach(var part in new[]{new Rectangle(1296,448,15,9),new Rectangle(1296,464,15,9)}){
            using var missing=new Bitmap(moved);
            using(var g=Graphics.FromImage(missing))g.FillRectangle(Brushes.Black,part);
            var incomplete=new Vision(missing).ReadDig(survey:true);
            Require(incomplete.Triggers().Length==0&&!incomplete.Valid,"Accepted incomplete trigger "+part);
        }
        Console.WriteLine("PASS 720p to 1440p, missing handle and missing shaft rejected");
    }
    internal static void Lush(string path,string annotated,string clipped,Action<DigOverlay,string> save)
    {
        Ui.English=false;
        using var image=new Bitmap(path);
        var reader=new Vision(image);
        var first=reader.ReadDig(survey:true);
        var frame=reader.ReadDig(review:true).Verify(first)??throw new Exception("Lush Isle alignment");
        CheckLush(frame,"native");
        using var other=new Bitmap(annotated);
        var old=new Vision(other).ReadDig(survey:true);
        Require(old.Triggers() is [var trigger]&&DigFrame.Distance(trigger,new(631,469))<=3,"Shifted checkpoint");
        CheckLush(frame.Verify(old)!,"shifted pair");
        var run=new Expedition();run.Review(frame);
        using var overlay=new DigOverlay{Opacity=.01,BackgroundImage=image,BackgroundImageLayout=ImageLayout.Stretch};
        void Show(string label,DigStage stage){
            overlay.Present(new Rectangle(Point.Empty,image.Size),run,stage,Book.Seed);
            Application.DoEvents();overlay.Refresh();Game.DwmFlush();save(overlay,label);
        }
        Show("review",DigStage.Review);
        Require(run.Accept()&&!run.CanRoute&&run.MissingIds.Count()==14,"Unscanned books");
        Show("ready",DigStage.Ready);
        overlay.Hide();
        var scan=reader.ReadBookMap(frame,[]);
        foreach(var stone in run.Stones){
            int id=Array.IndexOf(run.Stones,stone)+1;
            Require(run.Identify(scan,stone.P,book:true,pointOnly:true)==id,"F7 assignment R"+id);
        }
        foreach(int h in new[]{720,768,900}){
            using var scaled=new Bitmap(image,new Size(h==768?1366:h*16/9,h));
            CheckLush(new Vision(scaled).ReadDig(survey:true),h+"p");
        }
        using var emptyBase=new Bitmap(image);
        using(var g=Graphics.FromImage(emptyBase)){
            g.FillRectangle(Brushes.Black,624,477,18,10);
            g.FillRectangle(Brushes.Black,478,443,20,11);
        }
        var masked=new Vision(emptyBase).ReadDig(survey:true);
        Require(!masked.Valid&&masked.Triggers().Length==0&&
            !masked.Of(Landmark.Remnant).Any(m=>DigFrame.Distance(m.P,new(490,445))<=5),
            "Checkpoint text or gold icon alone accepted");
        using var edge=new Bitmap(image);
        using(var g=Graphics.FromImage(edge)){
            using var contour=new Pen(Color.FromArgb(111,112,140),3);
            g.DrawLine(contour,0,630,60,640);
        }
        Require(new Vision(edge).ReadDig(survey:true).Cut.HasFlag(CutSide.Left),"Simulated crop not detected");
        edge.Save(clipped,System.Drawing.Imaging.ImageFormat.Png);
        Console.WriteLine("PASS Lush Isle 14 positions, 15 charges, covered trigger, F7 targets, native and scaled, negative controls");
    }
}
