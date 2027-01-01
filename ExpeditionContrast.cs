namespace Kisiler;

sealed partial class Vision
{
    // Resampling blends the outside of the icon with the ground. Require
    // the less affected centre to match the softened reference independently.
    static bool SoftCore(byte[] gray,int k,int[] offsets,Sig sig)
    {
        Profile smooth=new();
        var v=sig.V;
        for(int y=1;y<=11;y++)
        for(int x=1;x<=11;x++){
            int i=y*13+x;
            smooth.Add(gray[k+offsets[i]],(3*v[i]+v[i-13]+v[i+13]+v[i-1]+v[i+1])/7);
        }
        return smooth.Score()>(sig.Kind==Landmark.Unique?.84:.86);
    }

    // A question mark inside a tooltip and gold lettering in the corner
    // can match a chest. Look for continuous dark gutters enclosing text.
    bool CaptionInk(Marker m,byte[] gray)
    {
        int x=S(m.X),y=S(m.Y),dy=S(9)*W,k=y*W;
        int l=Math.Max(0,x-S(27)),r=Math.Min(W-1,x+S(27));
        int dark=0,text=0;
        for(int i=l;i<=r;i++){
            if(gray[k+i-dy]<49&&gray[k+i+dy]<49)dark++;
            if(Math.Abs(i-x)>S(16)&&gray[k+i]>90)text++;
        }
        return dark>=(r-l+1)*.90&&text>=S(4);
    }

    static bool StoneBlue(int p){
        int b=p&255,g=G(p),red=p>>16&255;
        return b>=88&&b-red>=24&&b-g>=8&&g-red>=5&&g>=62;
    }
    // A label, a strip or a chest can erase a whole edge of a Remnant.
    // Match its remaining silhouette, using local contrast instead of a
    // fixed white point. Never promote an isolated blue highlight.
    void FindFaintStones(List<Marker> found,byte[] gray,int[] grid,int left,int right,int top,int bottom)
    {
        if(left>=right||top>=bottom)return;
        int r=grid.Length==169?6:S(6),side=2*r+1;
        int step=S(1),row=step*W;
        var known=found.Where(m=>m.Kind==Landmark.Remnant).Select(m=>new Point(S(m.X),S(m.Y))).ToList();
        var shapes=Marks.Value.Where(m=>m.Kind==Landmark.Remnant)
            .Select(m=>grid.Length==169?m:Project(m,r)).ToArray();
        int flank=S(3),below=S(2)*W;
        for(int y=top;y<bottom;y++){
            for(int x=left,k=y*W+x;x<right;x++,k++){
                bool full=StoneBlue(rgb[k])&&(StoneBlue(rgb[k-step])||StoneBlue(rgb[k+step]))&&
                    (StoneBlue(rgb[k-row])||StoneBlue(rgb[k+row]));
                int cover=0;
                if(!full){
                    int gold=rgb[k-below];
                    if((gold>>16&255)>(gold&255)+54&&G(gold)>(gold&255)+28&&
                       StoneBlue(rgb[k+below])&&StoneBlue(rgb[k+below+step])){
                        double exposed=0;
                        foreach(var shape in shapes)
                            exposed=Math.Max(exposed,PatchScore(gray,k,grid,shape.V,true,faint:true));
                        if(exposed>=.87)
                            found.Add(new(Landmark.Remnant,new((int)Math.Round(x/scale),(int)Math.Round(y/scale)),exposed));
                        continue;
                    }
                    // A cropped side on a tiny icon has too few independent
                    // pixels. Use the explicit chest mask instead.
                    if(side<13||gray[k]+14>Math.Min(gray[k+flank],gray[k-flank]))continue;
                    if(ChestRed(rgb[k+flank])&&StoneBlue(rgb[k-flank]))cover=1;
                    else if(ChestRed(rgb[k-flank])&&StoneBlue(rgb[k+flank]))cover=-1;
                    else continue;
                }
                bool duplicate=false;
                foreach(var p in known){
                    if(Math.Abs(x-p.X)<=r&&Math.Abs(y-p.Y)<=r){duplicate=true;break;}
                }
                if(duplicate)continue;
                int blue=0,neutral=0,low=255,high=0,red=0,highlight=0;
                for(int t=0;t<grid.Length;t+=2){
                    int i=k+grid[t],v=gray[i];
                    if(StoneBlue(rgb[i])){
                        blue++;high=Math.Max(high,v);
                        if(v>125&&(rgb[i]>>16&255)>90)highlight++;
                    }
                    else if(v<gray[k]-22)neutral++;
                    if(ChestRed(rgb[i]))red++;
                    low=Math.Min(low,v);
                }
                if(high-low<56||blue*21<grid.Length)continue;
                // At small sizes an elbow in the cyan map outline can match
                // half a triangle, but it lacks the bright facets of the icon.
                if(side<13&&highlight<3)continue;
                if(full?(neutral*14<grid.Length||gray[k]-low<24):red*32<grid.Length)continue;
                double best=0;
                foreach(var shape in shapes){
                    double match=full?StoneProfile(gray,k,grid,shape.V,side):SideProfile(gray,k,grid,shape.V,side,cover);
                    if(full&&match<.82)match=Math.Max(match,PatchScore(gray,k,grid,shape.V,true,faint:true)-.05);
                    if(match>best)best=match;
                }
                if(best<(full?(scale<.93?.90:.82):.72))continue;
                var center=new Point((int)Math.Round(x/scale),(int)Math.Round(y/scale));
                found.Add(new(Landmark.Remnant,center,best));
            }
        }
    }
    static bool ChestRed(int p){
        int red=p>>16&255;
        int g=G(p);
        return red-g>=45&&red-(p&255)>=50;
    }
    static double SideProfile(byte[] gray,int k,int[] grid,int[] values,int side,int cover)
    {
        Profile visible=new();
        for(int i=side*(side/4);i<grid.Length;i++){
            if((i%side-side/2)*cover>=0)continue;
            visible.Add(gray[k+grid[i]],values[i]);
        }
        return visible.Score();
    }
    static double StoneProfile(byte[] gray,int k,int[] grid,int[] values,int side)
    {
        // Sum once for the whole patch and its four visible regions.
        Span<Profile> parts=stackalloc Profile[5];
        parts.Clear();
        int cut=(side+1)/3;
        for(int i=0;i<grid.Length;i++){
            int a=gray[k+grid[i]],v=values[i],x=i%side,y=i/side;
            parts[0].Add(a,v);
            if(y>=cut)parts[1].Add(a,v);
            if(y<side-cut)parts[2].Add(a,v);
            if(x>=cut)parts[3].Add(a,v);
            if(x<side-cut)parts[4].Add(a,v);
        }
        double score=parts[0].Score();
        for(int i=1;i<parts.Length;i++)score=Math.Max(score,parts[i].Score()-.025);
        return score;
    }
    struct Profile
    {
        int n,x,y,xx,yy,xy;
        internal void Add(int a,int b){n++;x+=a;y+=b;xx+=a*a;yy+=b*b;xy+=a*b;}
        internal readonly double Score(){
            double v=xx-(double)x*x/n,w=yy-(double)y*y/n;
            return v<118*n||w<=0?0:(xy-(double)x*y/n)/Math.Sqrt(v*w);
        }
    }
}
