namespace Kisiler;

static partial class ExpeditionChecks
{
    // Compare coordinates, not just counts. Never infer the desired number
    // of Remnants in the actual matcher from the examples in this test.
    internal static void Visibility(string[] paths)
    {
        int missing=0,extra=0,expected=0,triggers=0,absent=0,fake=0;
        int[] counts=[4,8,14,14,14,9],charges=[5,5,18,15,15,15];
        int pointed=0;
        for(int i=0;i<paths.Length;i++){
            using var source=new Bitmap(paths[i]);
            var native=new Vision(source).ReadDig(survey:true);
            Point[] centers=i switch {
                0=>[new(463,395),new(568,402),new(517,403),new(460,437),new(606,437)],
                1=>[new(300,238),new(361,252),new(315,268),new(351,274),new(631,624),new(736,631),new(685,634),new(628,666),new(327,226),new(774,666)],
                2=>[new(698,210),new(690,241),new(733,258),new(622,339),new(866,340),new(841,364),new(904,400),new(987,454),new(941,504),new(1153,535),new(956,595),new(1284,607),new(1242,613),new(1226,648),new(633,288)],
                3=>[..LushStones,new(633,476)],
                4=>[new(1089,186),new(1017,219),new(917,227),new(984,246),new(1202,335),new(1210,398),new(1161,432),new(1180,484),new(1220,497),new(1471,532),new(1171,551),new(1054,576),new(1375,599),new(1167,696),new(1304,464)],
                5=>[new(933,168),new(1084,225),new(890,231),new(948,262),new(1130,344),new(1188,545),new(1402,545),new(1513,592),new(1212,610),new(875,165)],
                _=>throw new ArgumentException("Unknown reference image")
            };
            var stones=centers.Take(counts[i]).Select(p=>new Marker(Landmark.Remnant,p)).ToArray();
            var starts=centers.Skip(counts[i]).Select(p=>new Marker(Landmark.Detonator,p)).ToArray();
            Require(centers.Length==counts[i]+(i==1?2:1),"Source "+i);
            Console.WriteLine("Source "+i);
            var sessions=starts.Select(trigger=>{
                var local=native.SelectSite(trigger.P);
                var app=new Expedition();
                app.Review(local.Verify(local)!);
                Require(app.Accept(),"Reference approval");
                return app;
            }).ToArray();
            // A previously approved coordinate alone must not validate a
            // second F7 when the stone is now completely obscured.
            using(var hidden=new Bitmap(source)){
                using(var g=Graphics.FromImage(hidden)){
                    foreach(var app in sessions){
                        var p=app.Stones[0].P;
                        g.FillRectangle(Brushes.Black,p.X-11,p.Y-11,22,22);
                        g.FillRectangle(Brushes.DeepSkyBlue,p.X-2,p.Y-2,4,4);
                    }
                }
                var obscured=new Vision(hidden);
                foreach(var app in sessions){
                    var current=obscured.ReadBookMap(app.Map!,[]);
                    Require(app.Identify(current,app.Stones[0].P,book:true,pointOnly:true)==0&&
                        app.Identify(current,app.Stones[1].P,book:true,pointOnly:true)==2,
                        "Hidden stone accepted or neighbour lost");
                }
            }
            foreach(string variant in new[]{"native","shadow","mist","blur","overlap","shift","wide"}){
                var box=new Rectangle(0,0,source.Width,source.Height);
                using var image=new Bitmap(source.Width+(variant=="wide"?640:0),source.Height);
                int dx=(image.Width-source.Width)/2;
                using(var g=Graphics.FromImage(image)){
                    g.Clear(Color.Black);
                    g.DrawImageUnscaled(source,dx,0);
                    if(variant is "shadow" or "mist"){
                        using var shade=new SolidBrush(Color.FromArgb(85,variant=="shadow"?Color.Black:Color.White));
                        g.FillRectangle(shade,0,0,box.Width,880);
                    }else if(variant=="blur"){
                        using var half=new Bitmap(source,1536,864);
                        g.DrawImage(half,new Rectangle(0,0,box.Width,880),0,0,half.Width,880f*half.Height/box.Height,GraphicsUnit.Pixel);
                    }else if(variant=="overlap"){
                        foreach(var m in stones){
                            int x=(int)Math.Round(m.X*source.Height/1080d),y=(int)Math.Round(m.Y*source.Height/1080d);
                            g.FillRectangle(Brushes.Black,x-7,y-6,14,3);
                        }
                    }else if(variant=="shift"){
                        g.FillRectangle(Brushes.Black,0,0,box.Width,880);
                        g.DrawImage(source,new Rectangle(47,24,box.Width,856),0,0,box.Width,856,GraphicsUnit.Pixel);
                        dx=47;
                    }
                }
                var scan=new Vision(image);
                var frame=scan.ReadDig(survey:true);
                Require(frame.Edges==CutSide.None&&frame.Remaining==charges[i]&&
                    (i!=1||frame.LeftCount==5),$"{variant} edges={frame.Edges}, remaining={frame.Remaining}");
                var delta=new Size(dx,variant=="shift"?24:0);
                void Check(Marker[] known,Landmark kind,ref int missed,ref int added){
                    var pts=frame.Of(kind).ToList();
                    var lost=known.Where(s=>pts.RemoveAll(m=>DigFrame.Distance(m.P,Point.Add(s.P,delta))<=3)==0).ToList();
                    if(lost.Count!=0||pts.Count!=0)
                        Console.WriteLine($"{variant} {kind} lost={string.Join(" ",lost.Select(m=>m.P))} extra={string.Join(" ",pts.Select(m=>m.P))}");
                    missed+=lost.Count;added+=pts.Count;
                }
                Check(stones,Landmark.Remnant,ref missing,ref extra);expected+=stones.Length;
                Check(starts,Landmark.Detonator,ref absent,ref fake);triggers+=starts.Length;
                foreach(var app in sessions){
                    var current=scan.ReadBookMap(app.Map!,[]);
                    for(int n=0;n<app.Stones.Length;n++){
                        var p=Point.Add(app.Stones[n].P,delta);
                        int id=app.Identify(current,p,book:true,pointOnly:true);
                        if(id!=n+1)Console.WriteLine($"{variant} F7 {app.Map!.Site?.Letter} R{n+1} -> {id} at {p}");
                        else pointed++;
                    }
                }
            }
        }
        Console.WriteLine($"Detected {expected-missing}/{expected} stones, {extra} extra, {triggers-absent}/{triggers} triggers, {fake} extra, {pointed} F7 targets");
        Require(missing+extra+absent+fake==0&&pointed==expected,"Visibility or F7");
        Console.WriteLine("PASS contrast, overlap, blur, pan, wide, position, F7 targeting and hidden-stone rejection");
    }
}
