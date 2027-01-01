namespace Kisiler;

static partial class ExpeditionChecks
{
    internal static void RedOverlap(string full,string pan,string circled,Action<DigOverlay,string> save)
    {
        Ui.English=false;
        using var image=new Bitmap(full);
        using var shifted=new Bitmap(pan);
        using var marked=new Bitmap(circled);
        var first=new Vision(image).ReadDig(survey:true);
        CheckLush(first,"Lush Isle");
        var reader=new Vision(shifted);
        var frame=reader.ReadDig(survey:true);
        var offset=first.OffsetTo(frame)??throw new Exception("Unaligned maps");
        var stone=new Point(245,239);
        var target=Point.Add(stone,(Size)offset);
        Require(DigFrame.Distance(target,new(678,621))<=2,"Wrong map translation");
        void CheckIcons(DigFrame test,string name)
        {
            Require(test.Of(Landmark.Unique).Count(m=>DigFrame.Distance(new(685,619),m.P)<=3)==1&&
                test.Of(Landmark.Remnant).Count(m=>DigFrame.Distance(target,m.P)<=3)==1,
                name+" failed to separate the red reward and stone");
            Require(test.Of(Landmark.Remnant).All(m=>LushStones.Any(s=>
                DigFrame.Distance(m.P,Point.Add(s,(Size)offset))<=4)),name+" unexpected stone");
        }
        CheckIcons(frame,"Original");
        CheckIcons(new Vision(marked).ReadDig(survey:true),"Circled");
        // Both symbols must survive F9 even with the blue stone in front.
        Require(first.Of(Landmark.Unique).Count(m=>DigFrame.Distance(m.P,new(252,237))<=2)==1,"Hidden red chest");
        var fresh=new Expedition();fresh.Review(first);
        Require(fresh.Accept(),"Initial approval");
        var targetId=Array.FindIndex(fresh.Stones,s=>DigFrame.Distance(s.P,stone)<3)+1;
        Require(targetId>0&&fresh.Identify(reader.ReadBookMap(first,[]),target,true,true)==targetId,
            "F7 could not verify the newly occluded target");
        using var hidden=new Bitmap(shifted);
        using(var g=Graphics.FromImage(hidden)){
            g.FillRectangle(Brushes.Black,665,610,13,22);
            g.FillRectangle(Brushes.Black,678,625,5,7);
        }
        var negative=new Vision(hidden);
        var redOnly=negative.ReadDig(survey:true);
        Require(redOnly.Of(Landmark.Unique).Any(m=>DigFrame.Distance(m.P,target)<10)&&
            !redOnly.Of(Landmark.Remnant).Any(m=>DigFrame.Distance(m.P,target)<10)&&
            fresh.Identify(negative.ReadBookMap(first,[]),target,true,true)==0,"Red reward alone became a stone");
        // The old R13 label covers the counter. Only for the tracking replay,
        // restore the unobscured HUD region from the same 15-charge session.
        using var background=new Bitmap(shifted);
        using(var g=Graphics.FromImage(background)){
            var hud=new Rectangle(1244,910,92,46);
            g.DrawImage(image,hud,hud,GraphicsUnit.Pixel);
        }
        var recapture=new Vision(background);
        var current=recapture.ReadDig(review:true).Verify(recapture.ReadDig(survey:true))!;
        Require(current.Remaining==15,"Obscured counter fixture");
        // Replay the red-on-top ordering in the unclipped TAB view too.
        using var whole=new Bitmap(image);
        using(var g=Graphics.FromImage(whole)){
            var region=new Rectangle(661,604,36,32);
            g.DrawImage(shifted,new Rectangle(229,223,36,32),region,GraphicsUnit.Pixel);
        }
        var fullReader=new Vision(whole);
        var initial=fullReader.ReadDig(review:true).Verify(fullReader.ReadDig(survey:true))!;
        CheckLush(initial,"Red in front, first F9");
        var start=new Expedition();start.Review(initial);
        Require(start.Accept()&&start.Identify(fullReader.ReadBookMap(initial,[]),stone,true,true)==targetId,
            "New session did not accept or identify overlapped stone");
        using(var review=new DigOverlay{Opacity=.01,BackgroundImage=whole,BackgroundImageLayout=ImageLayout.Stretch}){
            start.Review(initial);
            review.Present(new Rectangle(Point.Empty,whole.Size),start,DigStage.Review,Book.Seed);
            Application.DoEvents();review.Refresh();Game.DwmFlush();save(review,"fresh");
        }
        // Seed the already approved 13-stone state, preserving the order in the screenshot.
        var run=new Expedition();
        run.Review(first with{Marks=first.Marks.Where(m=>m.Kind!=Landmark.Remnant||DigFrame.Distance(m.P,stone)>3).ToArray()});
        Require(run.Accept()&&run.Stones.Length==13,"Seed 13");
        var pick=new RecipePick(new(new(45,120,455,41),"",1,false,1,Recipe:true),1,"Test",2,null,3);
        foreach(int id in new[]{5,6,7})
            Require(run.Record(run.Map!,[pick],run.Stones[id-1].P)==id,"Seed R"+id);
        var prior=run.Stones.ToArray();
        run.Review(current);
        Require(run.Accept(),"Approve shifted view");
        Require(run.Stones.Length==14&&DigFrame.Distance(run.Stones[13].P,target)<3&&
            prior.Select((s,i)=>DigFrame.Distance(Point.Add(s.P,(Size)offset),run.Stones[i].P)).All(d=>d<=2)&&
            run.Readings.Keys.Order().SequenceEqual([5,6,7]),"New overlap changed IDs or books");
        Require(DigOverlay.MapLabels(first,fresh.Stones,offset,null)
            .All(l=>!l.Box.IntersectsWith(new Rectangle(first.Width/2+300-offset.X,919-offset.Y,55,41))),
            "Panned label covers charge counter");
        using var overlay=new DigOverlay{Opacity=.01,BackgroundImage=background,BackgroundImageLayout=ImageLayout.Stretch};
        overlay.Present(new Rectangle(Point.Empty,shifted.Size),run,DigStage.Ready,Book.Seed);
        Application.DoEvents();overlay.Refresh();Game.DwmFlush();save(overlay,"ready");
        overlay.Hide();
        Require(run.Identify(reader.ReadBookMap(run.Map!,[]),target,true,true)==14,"Reapproved F7 mismatch");
        // Simulate reversing the icon order again by returning to the first view.
        var old=run.Snapshot();
        old.Review(first);Require(old.Accept()&&old.Stones.Length==14&&old.Readings.Keys.Order().SequenceEqual([5,6,7])&&
            DigFrame.Distance(old.Stones[13].P,stone)<3,"Lost books or renumbered after reapproval");
        Console.WriteLine("PASS F9 overlap, 13 + R14, stable R5-R7, F7 both layer orders, negative red-only control");
        foreach(int h in new[]{900,768,720}){
            using var scaled=new Bitmap(shifted,new Size(h==768?1366:h*16/9,h));
            CheckIcons(new Vision(scaled).ReadDig(survey:true),h+"p");
        }
        Console.WriteLine("PASS two user frames plus scaled red overlap at 720p, 768p and 900p");
    }
}
