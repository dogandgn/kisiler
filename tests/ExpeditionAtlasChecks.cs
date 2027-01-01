namespace Kisiler;

// No personal screenshots are embedded in the application. The five clips
// retain the same pixel pitch as the original 1080p TAB overlay.
static class ExpeditionAtlasChecks
{
    static void Check(bool ok,string message)
    {
        if(!ok)throw new InvalidOperationException(message);
    }

    static void Geometry()
    {
        var a=new DigFrame([new(Landmark.Detonator,new(100,150)),new(Landmark.Remnant,new(224,225)),
            new(Landmark.Rare,new(287,155)),new(Landmark.Special,new(365,189)),
            new(Landmark.Currency,new(657,290))],15,1920){Area="Test",Boundaries=[new(243,426)]};
        var b=a with{Marks=a.Marks.Select(m=>m with{P=new(m.X+48,m.Y+56)}).ToArray(),
            Boundaries=[new(293,481),new(732,734)]};
        var verified=b.Verify(a);
        Check(verified?.Boundaries is [{X:293,Y:481}],"Transient boundary or wrong shift");
        Check((b with{Remaining=14}).Verify(a)==null,"Mixed charge counts");
        Check((b with{Area="Other"}).Verify(a)==null,"Different maps");
        var e=new Expedition();
        var unreadable=a with{Remaining=null};
        e.Review(unreadable.Verify(unreadable)!);
        Check(e.Partial!=null&&!e.Accept(),"Missing charge count must show an unconfirmed preview");
        e.Dismiss();
        foreach(var delta in new Size[]{new(1150,280),new(450,550),new(-40,-30)}){
            var moved=a with{Marks=a.Marks.Select(m=>m with{P=Point.Add(m.P,delta)}).ToArray()};
            Check(moved.Valid&&a.OffsetTo(moved)==(Point)delta,"Translated map not recognized");
        }
        var corner=a with {Marks=[a.Marks[0] with{P=new(1710,215)},..a.Marks[1..]]};
        Check(corner.Valid&&corner.Verify(corner)!=null,"TAB with Detonator in the right corner");
        e.Review(a with{Cut=CutSide.Right});
        Check(!e.Accept()&&e.Partial?.Edges==CutSide.Right,"Accepted an open crop");
        var shorter=b with{Marks=b.Marks[..^1],Boundaries=[]};
        e.Review(shorter);
        Check(e.Draft?.Of(Landmark.Currency) is [{X:705,Y:346}]&&e.Draft.Boundaries.Length==0,
            "Hidden icon was lost or cleared frontier persisted");
        Check(e.Accept(),"Aligned retry failed");
        var pick=new RecipePick(new(new(45,120,455,41),"",1,false,1,Recipe:true),1,"Test",3,null,9);
        Check(e.Record(b,[pick],b.Marks[1].P)==1,"Record before discovery");
        e.Review(b with{Marks=[..b.Marks,new(Landmark.Remnant,new(160,225))]});
        Check(e.Accept()&&e.Stones.Length==2&&!e.Complete&&e.MissingIds.SequenceEqual([2])&&e.Readings[1].Pick==pick,
            "New Remnant did not extend the approved map");
        var pan=a with{Marks=a.Marks[..^1].Select(m=>m with{P=new(m.X+1320,m.Y)}).ToArray()};
        Check(pan.Merge(a).Of(Landmark.Currency) is [{X:1977,Y:290}],"Off-screen icon lost after pan");
        using var blank=new Bitmap(1920,1080);
        var v=new Vision(blank);
        Check(v.Survey([]) is {Boundaries.Length:0,Cut:CutSide.None}&&!v.ReadDig(review:true).Valid,"Empty frame");
        using(var g=Graphics.FromImage(blank)){
            using var p=new Pen(Color.FromArgb(47,104,137),2);
            g.DrawLine(p,400,210,470,231);
        }
        Check(new Vision(blank).Survey([]).Boundaries.Length==0,"Isolated blue stroke");
        Console.WriteLine("PASS empty, blue noise, changed area, pan, occlusion, cleared boundary, new Remnant");
    }

    internal static void Run(string full,string close,Action<DigOverlay,string> save)
    {
        Geometry();
        var files=File.ReadAllLines(close);
        Check(files.Length==5,"Expected five native-resolution crops");
        DigFrame? reference=null;
        // Remnant, Detonator, Currency, Rare, red, X, star, ?, placed
        int[][] counts=[[9,1,10,3,4,3,2,3,1],[2,0,4,1,1,1,1,2,0],[3,0,1,0,2,2,0,0,0],
            [0,0,0,0,0,0,0,0,0],[5,1,2,2,1,0,1,1,0]];
        var kinds=new[]{Landmark.Remnant,Landmark.Detonator,Landmark.Currency,Landmark.Rare,Landmark.Unique,
            Landmark.Special,Landmark.Waystone,Landmark.Mystery,Landmark.Bomb};
        var fullFiles=File.ReadAllLines(full);
        using var source=new Bitmap(fullFiles[3]);
        var placed=new Vision(source).ReadDig(review:true);
        for(int i=0;i<files.Length;i++){
            using var clip=new Bitmap(files[i]);
            using var surface=new Bitmap(1920,1080);
            int dx=(1920-clip.Width)/2,dy=(1080-clip.Height)/2;
            using(var g=Graphics.FromImage(surface))g.DrawImageUnscaled(clip,dx,dy);
            var v=new Vision(surface);
            var frame=v.ReadDig();
            var survey=v.Survey(frame.Marks);
            for(int j=0;j<kinds.Length;j++)
                Check(frame.Of(kinds[j]).Length==counts[i][j],$"Crop {i+1} {kinds[j]} expected {counts[i][j]} got {frame.Of(kinds[j]).Length}");
            Check(!frame.Valid,"Approved a clip with no game counter");
            if(i==0){
                reference=frame;
                Check(survey.Boundaries.Any(p=>DigFrame.Distance(p,new(dx+409,dy+568))<12),"Missed blue border in full view");
                Check(frame.Of(Landmark.Unique).Any(m=>DigFrame.Distance(m.P,new(dx+884,dy+609))<=3),"Missing red beside R9");
                Check(placed.OffsetTo(frame)!=null,"No alignment to full view");
            }
            if(i is 1 or 2 or 4){
                var offset=reference!.OffsetTo(frame);
                Check(offset!=null,"Crop registration "+i);
                foreach(var m in frame.Marks){
                    Check(reference.Of(m.Kind).Any(k=>DigFrame.Distance(m.P,Point.Add(k.P,(Size)offset!.Value))<=4),
                        $"Wrong landmark in crop {i+1} at {m.P}");
                }
            }
            if(i==3)Check(survey.Boundaries.Length==1&&DigFrame.Distance(survey.Boundaries[0],new(dx+22,dy+17))<6,
                "Blue frontier fragment");
            Console.WriteLine($"PASS crop {i+1}, {frame.Marks.Length} markers, {survey.Boundaries.Length} possible boundaries");
        }
        for(int i=0;i<5;i++){
            using var image=new Bitmap(fullFiles[i]);
            var vision=new Vision(image);
            var frame=vision.ReadDig(review:true);
            var shift=reference!.OffsetTo(frame)??throw new InvalidOperationException("Full frame alignment "+i);
            foreach(var m in reference.Marks.Where(m=>m.Kind!=Landmark.Player&&(m.Kind!=Landmark.Bomb||i>=3)))
                Check(frame.Of(m.Kind).Any(k=>DigFrame.Distance(k.P,Point.Add(m.P,(Size)shift))<=4),
                    $"Position mismatch in full view {i+1} for {m.Kind} at {m.P}");
            var session=new Expedition();
            var paired=frame.Verify(vision.ReadDig(survey:true))??throw new InvalidOperationException("Pair rejected "+i);
            session.Review(paired);
            Check(i==4?session.Partial!=null:session.Draft!=null,"Wrong clipping verdict "+i);
            foreach(bool english in new[]{true,false}){
                Ui.English=english;
                var labels=DigOverlay.MapLabels(paired,i==4?[]:Expedition.Number(paired),default,null).ToArray();
                Check(labels.Length==paired.Marks.Count(m=>m.Kind!=Landmark.Player),$"Missing label in view {i+1}, English={english}");
                Check(labels.All(l=>!paired.Marks.Any(m=>l.Box.Contains(m.P))),"Covered map marker");
                Check(labels.All(l=>!labels.Any(r=>r.Symbol!=l.Symbol&&l.Box.IntersectsWith(r.Box))),"Labels overlap");
            }
            using var layer=new DigOverlay{Opacity=.01,BackgroundImageLayout=ImageLayout.None,BackgroundImage=image};
            Ui.English=false;
            layer.Present(new Rectangle(Point.Empty,image.Size),session,i==4?DigStage.Incomplete:DigStage.Review,Book.Seed);
            Application.DoEvents();layer.Refresh();Game.DwmFlush();
            save(layer,"View-"+(i+1));layer.Hide();
        }
        Console.WriteLine("PASS compared all nine Remnants and 25 reward/special markers in five TAB views");
    }
}
