namespace Kisiler;

sealed partial class Dashboard
{
    long motionDue,motionFallback,sampleOrder,positionOrder,movingUntil;
    bool motionBusy;
    int motionMisses;
    readonly Vision.FrameBuffer motionPixels=new();
    void ResetMotion()
    {
        motionDue=motionFallback=movingUntil=0;motionMisses=0;
        positionOrder=++sampleOrder;
    }
    async void FollowMap(IntPtr h,Rectangle box,DigFrame map)
    {
        if(motionBusy)return;
        var probe=MotionProbe.Create(map,digOverlay.ShownOffset,digOverlay.Trail,box.Size);
        if(probe==null){motionDue=motionFallback=Now+500;trackDue=Math.Min(trackDue,Now+100);return;}
        long sample=++sampleOrder;
        motionBusy=true;
        motionDue=Now+(Now<movingUntil?24:58);
        try{
            Point? position=await Task.Run(()=>{
                try{
                    using var image=Source.ReadRegion(h,box,probe.Region);
                    return new Vision(image,reuse:motionPixels,mapScale:probe.Scale).Locate(probe);
                }finally{motionPixels.Clear();}
            });
            if(IsDisposed||sample<=positionOrder||tabHidden||!digOverlay.Visible||!ReferenceEquals(map,digOverlay.AnchorMap)||
                Source.Focused()!=h||Game.Bounds(h)!=box)return;
            if(position is not Point next){
                // A tooltip or a fast pan may invalidate the local search.
                // Request the full map rather than extrapolating a location.
                trackDue=0;
                if(Now<movingUntil)digOverlay.ProjectPins(null);
                if(++motionMisses>=2){
                    motionMisses=0;motionDue=motionFallback=Now+500;
                }
                return;
            }
            positionOrder=sample;motionMisses=0;motionFallback=0;
            if(DigFrame.Distance(next,digOverlay.ShownOffset)>1.5){
                movingUntil=Now+400;motionDue=Math.Min(motionDue,Now+24);
            }
            digOverlay.ProjectPins(next);
            if(ReferenceEquals(map,dig.Map))dig.Offset=digOverlay.ShownOffset;
        }catch(Exception){
            if(!IsDisposed&&sample>positionOrder){trackDue=0;motionDue=Now+300;}
        }finally{motionBusy=false;}
    }
}

// A probe measures a translation from the approved map, never from a
// previous delta. It cannot change the site's identity or advance the route.
sealed record MotionProbe(Rectangle Region,double Scale,Marker[] Anchors,Point Offset)
{
    internal static MotionProbe? Create(DigFrame map,Point offset,IReadOnlyList<Point> trail,Size size)
    {
        if(size.Width<560||size.Height<400)return null;
        double scale=Math.Min(size.Height/1080d,size.Width/1350d);
        int S(int n)=>(int)Math.Round(n*scale);
        Point Project(Point p)=>new(S(p.X+offset.X),S(p.Y+offset.Y));
        var candidates=map.Marks.Where(m=>m.Kind is Landmark.Remnant or Landmark.Detonator or
            Landmark.Currency or Landmark.Rare or Landmark.Special or Landmark.Mystery)
            .Where(m=>!trail.Any(p=>DigFrame.Distance(p,m.P)<9))
            .Concat(trail.Select(p=>new Marker(Landmark.Bomb,p)))
            .Where(m=>{
                var p=Project(m.P);
                return p.X>S(15)&&p.Y>S(50)&&p.X<size.Width-S(15)&&p.Y<size.Height-S(28)&&
                    !(p.X>size.Width-S(315)&&p.Y<S(310));
            }).ToArray();
        if(candidates.Length<3)return null;
        Rectangle best=default;
        int high=0;
        var screen=candidates.Select(m=>Project(m.P)).ToArray();
        foreach(var p in screen){
            var region=new Rectangle(Math.Clamp(p.X-280,0,size.Width-560),Math.Clamp(p.Y-200,0,size.Height-400),560,400);
            var interior=Rectangle.Inflate(region,-26,-26);
            int score=0;
            for(int i=0;i<candidates.Length;i++)
                if(interior.Contains(screen[i]))score+=candidates[i].Kind==Landmark.Remnant?3:2;
            if(score>high){high=score;best=region;}
        }
        var visible=candidates.Where(m=>Rectangle.Inflate(best,-12,-12).Contains(Project(m.P)))
            .OrderBy(m=>m.Kind==Landmark.Remnant?0:m.Kind==Landmark.Bomb?2:1).Take(14).ToArray();
        return visible.Length>=3?new(best,scale,visible,offset):null;
    }
}

sealed partial class Vision
{
    // Look for the known symbols in a small neighbourhood. Normalised
    // contrast gives the same test on light sand and on dark stone.
    internal Point? Locate(MotionProbe probe)
    {
        var gray=buffer?.Gray??new byte[rgb.Length];
        for(int i=0;i<rgb.Length;i++){
            int p=rgb[i];gray[i]=(byte)(((p>>16&255)+2*G(p)+(p&255))>>2);
        }
        int r=S(6),stride=r*2+1;
        int[] offsets=Enumerable.Range(0,scale<.93?stride*stride:169).Select(i=>
            scale<.93?(i/stride-r)*W+i%stride-r:
            (int)Math.Round((i/13-6)*scale)*W+(int)Math.Round((i%13-6)*scale)).ToArray();
        List<Point> votes=[];
        foreach(var m in probe.Anchors){
            int cx=S(m.X+probe.Offset.X)-probe.Region.Left,cy=S(m.Y+probe.Offset.Y)-probe.Region.Top;
            double best=.77;Point? peak=null;
            foreach(var descriptor in Marks.Value){
                if(descriptor.Kind!=m.Kind)continue;
                var sig=scale<.93?Project(descriptor,r):descriptor;
                var v=sig.V;
                int hi=offsets[Array.IndexOf(v,v.Max())],lo=offsets[Array.IndexOf(v,v.Min())];
                int left=Math.Max(r,cx-S(40)),right=Math.Min(W-r,cx+S(40)+1);
                for(int y=Math.Max(r,cy-S(32)),end=Math.Min(H-r,cy+S(32)+1);y<end;y++)
                for(int x=left,k=y*W+left;x<right;x++,k++){
                    if(gray[k+hi]-gray[k+lo]<64)continue;
                    int col=rgb[k+hi];
                    if(m.Kind==Landmark.Remnant&&((col&255)<120||(col&255)<(col>>16&255)+11))continue;
                    int sum=0,sq=0,dot=0;
                    for(int j=0;j<offsets.Length;j++){
                        int a=gray[k+offsets[j]];sum+=a;sq+=a*a;dot+=a*v[j];
                    }
                    double variance=sq-(double)sum*sum/v.Length;
                    if(variance<118*v.Length)continue;
                    double score=(dot-(double)sum*sig.Sum/v.Length)/Math.Sqrt(variance*sig.Energy);
                    if(score<=best)continue;
                    best=score;peak=new Point((int)Math.Round((probe.Region.X+x)/scale)-m.X,
                        (int)Math.Round((probe.Region.Y+y)/scale)-m.Y);
                }
            }
            if(peak is Point delta)votes.Add(delta);
        }
        if(votes.Count<3)return null;
        bool Near(Point a,Point b)=>Math.Abs(a.X-b.X)<=2&&Math.Abs(a.Y-b.Y)<=2;
        var majority=votes.Select(p=>votes.Where(q=>Near(p,q)).ToArray()).MaxBy(a=>a.Length)!;
        if(majority.Length<3||majority.Length*2<=votes.Count)return null;
        int mid=majority.Length/2;
        return new(majority.Select(p=>p.X).Order().ElementAt(mid),majority.Select(p=>p.Y).Order().ElementAt(mid));
    }
}
