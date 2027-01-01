namespace Kisiler;

sealed partial class Vision
{
    // When a stone hides the entire left stem, luminance matching alone
    // rejects the visible right edge. Look for the rectangular red frame,
    // central opening and clear outer rim near other known symbols.
    void CoveredRed(List<Marker> marks,int[] offsets,int left,int right,int top,int bottom)
    {
        var candidates=new List<Marker>();
        foreach(var m in marks.Where(m=>m.Kind is not (Landmark.Unique or Landmark.Bomb or Landmark.Player))){
            int cx=S(m.X),cy=S(m.Y),d=S(11);
            for(int y=Math.Max(top,cy-d);y<=Math.Min(bottom-1,cy+d);y++)
            for(int x=Math.Max(left,cx-d);x<=Math.Min(right-1,cx+d);x++){
                var p=new Point((int)Math.Round(x/scale),(int)Math.Round(y/scale));
                if(DigFrame.Distance(p,m.P) is <5 or >11)continue;
                int k=W*y+x;
                bool side=m.Kind==Landmark.Remnant&&Math.Abs(x-cx)>=S(5)&&Math.Abs(y-cy)<=S(4);
                if(scale<.93&&!side)continue;
                if(side&&Math.Abs(scale-1)>.05&&ExposedChestRim(k,x>cx?1:-1))
                    candidates.Add(new(Landmark.Unique,p,.71));
                if(!RedStroke(rgb[k+offsets[2*13+9]])&&!RedStroke(rgb[k+offsets[2*13+3]]))continue;
                int cap=0,foot=0,rhs=0,lhs=0,spill=0,body=0,gap=0,strong=0;
                for(int j=0;j<169;j++){
                    int c=rgb[k+offsets[j]],r=c>>16&255;
                    if(r<70||r*5<9*G(c)||(c&255)>54){
                        if(!side||r<60||r*5<8*G(c)||(c&255)>65)continue;
                    }
                    int u=j%13-6,v=j/13-6;
                    if(Math.Abs(u)>4||v is < -5 or >3){spill++;continue;}
                    body++;
                    if(RedStroke(c))strong++;
                    if(v== -5)cap++;
                    if(v==3)foot++;
                    if(u==4)rhs++;
                    if(u== -4)lhs++;
                    if(u is 1 or 2&&v is >=-3 and <=1&&RedStroke(c))gap++;
                }
                bool softened=side&&spill<=2&&body>=18&&strong>=8&&gap<=2&&
                    (cx<x?rhs:lhs)>=7&&cap>=3&&foot>=3&&cap+foot>=8;
                if(!softened&&(spill>3||body<19||strong<14||gap>4||Math.Max(lhs,rhs)<7||cap<3||foot<3||cap+foot<9))continue;
                candidates.Add(new(Landmark.Unique,p,.70+.001*(body-3*spill+cap+foot+lhs+rhs)));
            }
        }
        foreach(var m in candidates.OrderByDescending(m=>m.Confidence)){
            if(marks.Count>=120)break;
            if(marks.All(a=>DigFrame.Distance(m.P,a.P)>(a.Kind==Landmark.Remnant?4:6)))marks.Add(m);
        }
    }
    // When only one side remains, count actual scanlines, not repeated
    // samples from the 13x13 grid. Require a continuous outer rail, two
    // inward corners, a dim gap and a clear strip outside the red frame.
    bool ExposedChestRim(int k,int direction)
    {
        int extent=S(4),top=-S(5),bottom=S(3),span=bottom-top+1;
        int rail=0,strong=0,cap=0,foot=0,spill=0,gap=0,outer=0;
        for(int y=top-1;y<=bottom+1;y++){
            bool seen=false;
            for(int x=0;x<=extent+2;x++){
                int p=rgb[k+y*W+x*direction],r=p>>16&255;
                if(r<60||r*5<8*G(p)||(p&255)>65)continue;
                if(x>extent)outer++;
                if(x>extent||y<top||y>bottom){if(scale<.8||RedStroke(p))spill++;continue;}
                if(x>=extent-1)seen=true;
                if(RedStroke(p)){
                    strong++;
                    if(x<extent-1&&y>top+1&&y<bottom-1)gap++;
                }
                if(y<=top+1)cap++;
                if(y>=bottom-1)foot++;
            }
            if(seen)rail++;
        }
        return rail>=span-1&&strong>=span-2&&spill<=2&&outer<=(scale>1?span:extent)&&gap<=(scale<.8?1:2)&&
            cap>=extent&&foot>=extent&&cap+foot>=2*extent+2;
    }
    // Full TAB surveys only. Recheck the exposed pixels around each reliably
    // located icon. The mask includes every neighbour, including other rewards.
    // Never infer a player, placement or start from a fragment of a symbol.
    List<Marker> OverlappingMarks(List<Marker> anchors,byte[] gray,int[] grid,int left,int right,int top,int bottom)
    {
        List<Marker> result=[];
        if(anchors.Count==0)return result;
        int radius=grid.Length==169?6:S(6),side=2*radius+1;
        int cover=S(7),reach=cover+S(6),pad=reach+S(6),span=2*pad+1,step=S(3);
        var projected=Marks.Value.Where(s=>s.Kind is not (Landmark.Bomb or Landmark.Detonator or Landmark.Player))
            .Select(s=>side==13?s:Project(s,radius)).ToArray();
        var mask=new bool[span*span];
        var samples=grid.Select(off=>{
            int dy=(int)Math.Round(off/(double)W);
            return dy*span+off-dy*W;
        }).ToArray();
        var visible=new int[grid.Length];
        var centers=anchors.Select(m=>new Point(S(m.X),S(m.Y))).ToArray();
        var triggers=anchors.Where(m=>m.Kind==Landmark.Detonator).Select(m=>new Point(S(m.X),S(m.Y))).ToArray();
        foreach(var center in centers){
            int cx=center.X,cy=center.Y;
            Array.Clear(mask);
            foreach(var other in centers){
                int ox=pad+other.X-cx,oy=pad+other.Y-cy;
                if(ox< -cover||oy< -cover||ox>=span+cover||oy>=span+cover)continue;
                int x0=Math.Max(0,ox-cover),x1=Math.Min(span-1,ox+cover);
                for(int row=Math.Max(0,oy-cover);row<=Math.Min(span-1,oy+cover);row++)
                    Array.Fill(mask,true,row*span+x0,x1-x0+1);
            }
            for(int y=Math.Max(top,cy-reach);y<=Math.Min(bottom-1,cy+reach);y++)
            for(int x=Math.Max(left,cx-reach);x<=Math.Min(right-1,cx+reach);x++){
                int k=y*W+x,mid=(y-cy+pad)*span+x-cx+pad;
                // Even a covered centre can leave one usable side. Avoid
                // re-testing points inside the duplicate suppression radius.
                if(mask[mid]&&(x-cx)*(x-cx)+(y-cy)*(y-cy)<=36*scale*scale)continue;
                // Repeated terrain and dark gaps do not contain a bright icon.
                if(gray[k]<70&&gray[k+step]<70&&gray[k-step]<70&&gray[k+step*W]<70&&gray[k-step*W]<70&&!RedStroke(rgb[k-step]))continue;
                int n=0,sum=0,sq=0,blue=0,gold=0,amber=0,red=0,white=0,cyan=0,violet=0,ochre=0;
                for(int i=0;i<grid.Length;i++){
                    if(mask[mid+samples[i]])continue;
                    int pos=k+grid[i],a=gray[pos],p=rgb[pos],r=p>>16&255,g=G(p),b=p&255;
                    visible[n++]=i;sum+=a;sq+=a*a;
                    if(r>105&&r>b+35&&g>b+13&&g>=82)amber++;
                    if(r>=222&&g>175&&b<140)gold++;
                    if(r>178&&r>b+75&&g>110)ochre++;
                    if(RedStroke(p))red++;
                    if(b>118&&b>r+22&&b>g+9&&g>90)blue++;
                    if(b>155&&g>137&&b>=r)cyan++;
                    if(b>95&&b>g+42&&r>g+17)violet++;
                    if(a>147)white++;
                }
                if(n*20<grid.Length*9||n==grid.Length)continue;
                double energy=sq-sum*(double)sum/n;
                if(energy<230*n)continue;
                double best=0;
                Landmark match=default;
                foreach(var shape in projected){
                    var kind=shape.Kind;
                    bool consistent=kind switch{
                        Landmark.Currency or Landmark.Rare=>amber*6>=n,
                        Landmark.Remnant=>blue*6>=n&&cyan*16>=n,
                        Landmark.Unique=>red*6>=n,
                        Landmark.Special=>cyan*8>=n,
                        Landmark.Violet=>violet*12>=n,
                        Landmark.Golden=>ochre*9>=n,
                        Landmark.Light=>blue*9>=n&&white*17>=n,
                        Landmark.Waystone or Landmark.Mystery=>white*23>=n,
                        _=>false
                    };
                    if(!consistent)continue;
                    int dot=0,sy=0,yy=0;
                    var values=shape.V;
                    for(int j=0;j<n;j++){
                        int i=visible[j],v=values[i];
                        dot+=gray[k+grid[i]]*v;sy+=v;yy+=v*v;
                    }
                    double template=yy-sy*(double)sy/n;
                    if(template<=0)continue;
                    double score=(dot-sum*(double)sy/n)/Math.Sqrt(energy*template);
                    double threshold=side<13?.84:.86;
                    // In a downscaled view a brass part of the Detonator
                    // and the shade of its housing resemble half a chest.
                    if(side<13&&kind is Landmark.Currency or Landmark.Rare)
                        foreach(var t in triggers)
                            if(Math.Abs(t.X-x)<=reach&&Math.Abs(t.Y-y)<=reach)threshold=.89;
                    // The dark red chest has lower luminance contrast. Only
                    // relax its cut-off when the exposed red strokes occupy
                    // the body, with a clear outer rim and dark opening.
                    if(kind==Landmark.Unique&&side==13&&red*4>=n&&score>=.75){
                        int spill=0;
                        for(int j=0;j<n;j++){
                            int i=visible[j],u=i%13,v=i/13;
                            if((u<2||u>10||v<1||v>9||u is 7 or 8&&v is >=3 and <=7)
                                &&RedStroke(rgb[k+grid[i]]))spill++;
                        }
                        if(spill*9<=red)threshold=.75;
                    }
                    if(n*3<grid.Length*2)threshold+=.035;
                    if(score<Math.Max(threshold,best))continue;
                    best=score;
                    match=kind is Landmark.Currency or Landmark.Rare?
                        (gold*11>=n?Landmark.Rare:Landmark.Currency):kind;
                }
                if(best>0)result.Add(new(match,new((int)Math.Round(x/scale),(int)Math.Round(y/scale)),best));
            }
        }
        return result;
    }
}
