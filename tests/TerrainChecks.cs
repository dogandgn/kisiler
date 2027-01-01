using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Diagnostics;

namespace Kisiler;

static class TerrainChecks
{
    // Keep the counter and HUD unchanged. Alter only the map region.
    static Bitmap Transform(Bitmap input,string variant)
    {
        var bmp=new Bitmap(input);
        if(variant=="soft"){
            using var downsized=new Bitmap(input,input.Width*4/5,input.Height*4/5);
            using var g=Graphics.FromImage(bmp);
            g.SetClip(new Rectangle(0,0,bmp.Width,880));
            g.DrawImage(downsized,0,0,bmp.Width,bmp.Height);
            return bmp;
        }
        var rect=new Rectangle(0,0,input.Width,880);
        var data=bmp.LockBits(rect,ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
        var pixels=new int[rect.Width*rect.Height];
        try{
            Marshal.Copy(data.Scan0,pixels,0,pixels.Length);
            for(int i=0;i<pixels.Length;i++){
                int p=pixels[i],x=i%rect.Width,y=i/rect.Width;
                double t=Math.Clamp((x+y*.45-400)/1050,0,1);
                var (gain,r,g,b)=variant switch{
                    "dark"=>(.48,0,0,0),
                    "haze"=>(.58,100,100,100),
                    "lava"=>(.68,77,35,12),
                    "ice"=>(.67,10,42,79),
                    "mixed"=>(.51+.17*t,(int)(98*t),(int)(85*t),(int)(76*t)),
                    _=>throw new ArgumentException(variant)
                };
                int Channel(int value,int extra)=>Math.Min(255,(int)((value&255)*gain)+extra);
                pixels[i]=unchecked((int)0xff000000)|Channel(p>>16,r)<<16|Channel(p>>8,g)<<8|Channel(p,b);
            }
            Marshal.Copy(pixels,0,data.Scan0,pixels.Length);
        }finally{bmp.UnlockBits(data);}
        return bmp;
    }
    static void Require(bool pass,string message)
    {
        if(!pass)throw new InvalidOperationException(message);
    }
    static Marker[] Targets(DigFrame f)=>f.Marks.Where(m=>m.Kind is not (Landmark.Bomb or Landmark.Player)).ToArray();

    static (Marker[] Miss,Marker[] Extra) Difference(Marker[] expected,Marker[] actual)
    {
        var available=actual.ToList();
        var missed=new List<Marker>();
        foreach(var item in expected){
            int index=available.FindIndex(m=>m.Kind==item.Kind&&DigFrame.Distance(m.P,item.P)<=3);
            if(index<0)missed.Add(item);
            else available.RemoveAt(index);
        }
        return (missed.ToArray(),available.ToArray());
    }
    static string Where(IEnumerable<Marker> list)=>string.Join(" ",list.Select(m=>$"{m.Kind}({m.X},{m.Y})"));

    static void Controls(Bitmap[] screens)
    {
        using var ground=new Bitmap(1920,1080);
        using(var g=Graphics.FromImage(ground)){
            // Actual terrain outside the TAB footprint. No map was drawn here.
            Rectangle[] clips=[new(120,100,280,260),new(1080,480,280,260),new(1200,380,280,260)];
            for(int y=0;y<4;y++)
            for(int x=0;x<7;x++){
                int n=(x+y)%3;
                g.DrawImage(screens[n==2?4:n],new Rectangle(x*280,y*260,280,260),clips[n],GraphicsUnit.Pixel);
            }
        }
        foreach(int h in new[]{720,1080,1440}){
            using var resized=new Bitmap(ground,h*16/9,h);
            var frame=new Vision(resized).ReadDig(survey:true);
            Console.WriteLine($"GROUND {h}: {Where(Targets(frame))}");
            Require(!frame.Valid&&frame.Lighting==null&&Targets(frame).Length==0,
                "A terrain-only image created spurious landmarks");
        }
        using(var g=Graphics.FromImage(ground)){
            g.Clear(Color.FromArgb(200,161,95));
            using var water=new SolidBrush(Color.FromArgb(105,107,149));
            using var pen=new Pen(Color.FromArgb(132,132,175),2);
            using var pale=new Pen(Color.FromArgb(166,154,188),2);
            g.FillEllipse(water,450,350,260,140);
            g.DrawLine(pen,440,530,590,530);
            g.DrawLine(pale,590,530,740,530);
        }
        var picture=DeskPicture.Map(ground,new([new(Landmark.Remnant,new(495,396)),
            new(Landmark.Detonator,new(710,535))],null,1920))!;
        using var outline=picture.TryDecode(true)!;
        int Ink(int x,int y)=>outline.GetPixel(x-picture.Bounds.Left,y-picture.Bounds.Top).A;
        Require(Ink(540,530)>0&&Ink(675,530)>0&&Ink(580,400)==0,"Thin or pale line lost, or water filled");
        Console.WriteLine("PASS terrain controls, pale and saturated TAB strokes, blue mass suppressed");
    }

    // Stagnant Basin followed by the six VisibilityChecks fixtures.
    internal static void Run(string[] files)
    {
        Require(files.Length==7,"Expected seven TAB screenshots");
        using var cache=new Screens(files);
        var frames=cache.Images.Select(source=>new Vision(source).ReadDig(survey:true)).ToArray();
        var refs=frames.Select(Targets).ToArray();
        int[] stones=[14,4,8,14,14,14,9],counts=[41,5,10,41,50,49,35];
        for(int i=0;i<refs.Length;i++){
            Require(frames[i].Of(Landmark.Remnant).Length==stones[i]&&
                frames[i].Of(Landmark.Detonator).Length==(i==2?2:1)&&refs[i].Length==counts[i],
                $"Native map {i}, found {refs[i].Length} markers {Where(refs[i])}");
        }
        Require(frames[5].Of(Landmark.Special).Any(m=>DigFrame.Distance(m.P,new(888,262))<=2),
            "Bright tent obscured the special area");
        Controls(cache.Images);
        // Read the player's actual TAB pixels, then isolate the placement
        // calculation from market updates using equal-valued mock recipes.
        int outlined=0,planned=0,centres=0;
        for(int i=0;i<frames.Length;i++){
            var frame=frames[i];
            var edges=GroundEdges.For(DeskPicture.Map(cache.Images[i],frame));
            Require(edges?.Value!=null,"Failed to decode live contour "+i);
            if(frame.Of(Landmark.Detonator).Length!=1)continue; // paired sites tested in DeskChecks
            var stonesHere=frame.Of(Landmark.Remnant);
            var pick=new RecipePick(new(new(45,120,455,41),"",1,false,1,Recipe:true),1,"Test",3,null,1);
            var e=Expedition.Restore(frame,stonesHere,frame.Remaining!.Value,[],[],1,
                stonesHere.Select((_,j)=>new DigReading(j+1,[pick])),null);
            e.Edges=edges;
            if(Enumerable.Range(0,270).Any(y=>Enumerable.Range(0,480).Any(x=>e.NearEdge(new(x*4,y*4)))))outlined++;
            var route=DigPlanner.Build(e.Snapshot());
            var points=route.Steps.Select(s=>s.Center).ToArray();
            var replay=DigPlanner.Evaluate(e,points,[],[]);
            Require(points.Length>0&&replay!=null&&replay.Value==route.Value&&replay.Waves==route.Waves&&
                DigPlanner.Report(e,route).Edges.SequenceEqual(points.Select((p,j)=>e.NearEdge(p)?j+1:0).Where(n=>n!=0)),
                "Outline plan or replay mismatch "+i);
            planned++;centres+=points.Length;
        }
        Require(outlined==6&&planned==6,"Missing contour data");
        Console.WriteLine($"PASS {planned} real TAB contours routed with test books, {centres} centres replayed");
        int failed=0;
        foreach(int h in new[]{720,768,900,1440}){
            int key=0,total=0,missing=0,extra=0;
            for(int i=0;i<5;i++){
                using var shade=Transform(cache.Images[i],"dark");
                foreach(var img in new[]{cache.Images[i],shade}){
                    using var shot=new Bitmap(img,h==768?1366:h*16/9,h);
                    var read=new Vision(shot).ReadDig(survey:true);
                    var (lost,added)=Difference(refs[i],Targets(read));
                    bool Anchor(Marker m)=>m.Kind is Landmark.Remnant or Landmark.Detonator;
                    key+=refs[i].Count(Anchor);total+=refs[i].Length;
                    missing+=lost.Length;extra+=added.Length;
                    if(lost.Length+added.Length>0)
                        Console.WriteLine($"{i} {h} {(img==shade?"dark":"clear")} lost {Where(lost)} extra {Where(added)}");
                }
            }
            Console.WriteLine($"SCALE {h}: {total-missing}/{total} +{extra}, {key} anchor checks");
            failed+=extra+missing;
        }
        foreach(var variant in new[]{"dark","haze","lava","ice","mixed","soft"}){
            int count=0,lost=0,extra=0;
            var times=new List<double>();
            for(int i=0;i<files.Length;i++){
                var expected=refs[i];
                using var shot=Transform(cache.Images[i],variant);
                var watch=Stopwatch.StartNew();
                var read=new Vision(shot).ReadDig(survey:true);
                times.Add(watch.Elapsed.TotalMilliseconds);
                var (miss,added)=Difference(expected,Targets(read));
                count+=expected.Length;lost+=miss.Length;extra+=added.Length;
                if(miss.Length+added.Length>0)
                    Console.WriteLine($"{i} {variant} missing {Where(miss)} extra {Where(added)}");
                if(read.Remaining!=frames[i].Remaining||read.LeftCount!=frames[i].LeftCount){
                    Console.WriteLine($"Counter changed on map {i} {variant}");
                    failed++;
                }
                if(i==0&&variant is "dark" or "lava"){
                    var scan=new Vision(shot);
                    foreach(var approved in new[]{frames[i],read}){
                        var current=scan.ReadBookMap(approved,[]);
                        Require(approved.OffsetTo(current) is {X:0,Y:0}&&
                            Difference(approved.Of(Landmark.Remnant),current.Of(Landmark.Remnant)) is { Miss.Length:0,Extra.Length:0 },
                            "F7 lost its map in "+variant);
                    }
                }
            }
            failed+=lost+extra;
            Console.WriteLine($"TOTAL {variant} {count-lost}/{count} +{extra} avg {times.Average():F0} ms");
        }
        Require(failed==0,$"Position, type or counter checks failed: {failed}");
        Console.WriteLine("PASS 7 maps, 6 lighting variants and 4 additional resolutions");
    }
    sealed class Screens(string[] files):IDisposable
    {
        internal readonly Bitmap[] Images=files.Select(path=>new Bitmap(path)).ToArray();
        public void Dispose(){foreach(var image in Images)image.Dispose();}
    }
}
