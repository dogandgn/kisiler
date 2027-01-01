namespace Kisiler;

static partial class ExpeditionChecks
{
    internal static void Scaled(string[] paths)
    {
        Require(paths.Length>=3,"Supply single, double and Grand TAB frames");
        for(int i=0;i<paths.Length;i++){
            string path=paths[i];
            using var full=new Bitmap(path);
            int expected=i switch{0=>4,1=>8,2=>14,_=>path.Contains("dual")?8:4};
            bool dual=expected==8;
            int count=expected==14?18:5;
            var baseline=new Vision(full).ReadDig();
            foreach(int h in full.Height==720?new[]{720}:new[]{720,768,900,1079}){
                using var scaled=h==full.Height?new Bitmap(full):new Bitmap(full,new Size(h==768?1366:h*16/9,h));
                var v=new Vision(scaled);
                var frame=v.ReadDig(survey:true);
                var stones=frame.Of(Landmark.Remnant);
                if(stones.Length!=expected)
                    foreach(var extra in stones.Where(s=>!baseline.Of(Landmark.Remnant).Any(m=>DigFrame.Distance(s.P,m.P)<=3)))
                        Console.WriteLine($"Unexpected {extra} at {h}p");
                string info=$"{Path.GetFileName(path)} {h}p {stones.Length}R {frame.Triggers().Length}D counters={frame.LeftCount}/{frame.Remaining}";
                Require(frame.LeftCount==(dual?5:null)&&frame.Remaining==count&&frame.Triggers().Length==(dual?2:1)&&
                    stones.Length==expected&&stones.All(s=>baseline.Of(Landmark.Remnant).Any(m=>DigFrame.Distance(s.P,m.P)<=3)),info);
                var tracking=v.ReadDig(tracking:true);
                foreach(var start in frame.Triggers()){
                    var a=frame.SelectSite(start);
                    var b=tracking.SelectSite(start);
                    var confirmed=b.Verify(a);
                    Require(confirmed?.Valid==true&&confirmed.Regular==(count==5)&&confirmed.Remaining==count&&
                        confirmed.Of(Landmark.Remnant).Length==(dual?4:expected),info+" verification");
                    var live=v.ReadCurrent(confirmed!,true,count);
                    Require(confirmed!.OffsetTo(live) is Point d&&DigFrame.Distance(Point.Empty,d)<=3&&live.Remaining==count,
                        info+" tracking");
                }
                Console.WriteLine("PASS "+info);
            }
        }
        using var blank=new Bitmap(1280,720);
        var empty=new Vision(blank).ReadDig();
        Require(!empty.Valid&&!empty.Surveyable&&empty.Remaining==null&&empty.LeftCount==null,"Empty map accepted");
        Console.WriteLine("PASS blank display cannot present a route");
    }
}
