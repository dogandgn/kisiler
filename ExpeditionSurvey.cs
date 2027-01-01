namespace Kisiler;

[Flags]
enum CutSide { None=0,Left=1,Top=2,Right=4,Bottom=8 }

readonly record struct MapSurvey(Point[] Boundaries,CutSide Cut);

sealed partial class Vision
{
    // Only run during map review. The colour of a single blue pixel says very
    // little over game terrain. Look for a narrow blue run attached to a longer
    // lavender TAB contour, outside icons. Keep evidence separate from loot.
    internal MapSurvey Survey(IReadOnlyList<Marker> marks)
    {
        int w=(int)Math.Round(W/scale);
        var field=new byte[W*H];
        int margin=Math.Max(3,S(4));
        for(int y=margin;y<H-margin;y++){
            for(int k=y*W+margin,end=(y+1)*W-margin;k<end;k++){
                int p=rgb[k],b=p&255,g=G(p),r=p>>16&255;
                if(b<91||b>178||b-g<13||b-g>48||b-r<10)continue;
                if(b-r>=52&&g-r>=20&&b>=111&&g is >=83 and <=141)field[k]=2;
                else if(Math.Abs(r-g)<18&&b<164)field[k]=1;
            }
        }
        foreach(var m in marks){
            int l=Math.Max(0,S(m.X-9)),r=Math.Min(W,S(m.X+10));
            for(int y=Math.Max(0,S(m.Y-9));y<Math.Min(H,S(m.Y+10))&&r>l;y++)
                Array.Clear(field,y*W+l,r-l);
        }
        var sites=marks.Where(m=>m.Kind!=Landmark.Player&&!(m.X>w-305&&m.Y<300)).ToArray();
        var hints=new List<(Point center,int support)>();
        var queue=new List<int>(2048);
        var edge=CutSide.None;
        int reach=Math.Clamp(S(2),1,margin);
        void Visit(int root,byte color)
        {
            queue.Clear();queue.Add(root);field[root]=0;
            for(int i=0;i<queue.Count;i++){
                int k=queue[i];
                for(int v=k-reach*W;v<=k+reach*W;v+=W)
                    for(int j=v-reach;j<=v+reach;j++){
                        if(field[j]!=color)continue;
                        field[j]=0;queue.Add(j);
                    }
            }
        }
        // Inspect blue components before consuming the neighbouring map outline.
        for(int k=0;k<field.Length;k++){
            if(field[k]!=2)continue;
            Visit(k,2);
            if(queue.Count<Math.Max(7,12*scale*scale))continue;
            int x0=W,x1=0,y0=H,y1=0;
            foreach(int n in queue){
                int x=n%W,y=n/W;
                x0=Math.Min(x0,x);x1=Math.Max(x1,x);y0=Math.Min(y0,y);y1=Math.Max(y1,y);
            }
            int span=Math.Max(x1-x0,y1-y0);
            if(span<S(9)||queue.Count>3.5*(span+1)*scale)continue;
            int cx=(x0+x1)/2,cy=(y0+y1)/2;
            var center=new Point((int)Math.Round(cx/scale),(int)Math.Round(cy/scale));
            if(!NearMap(center)||center.Y<94&&center.X<510||center.Y>883&&(center.X<530||center.X>w-670))continue;
            // A blue flame or a fissure near a wall is not a frontier. Require
            // map-coloured strokes to continue beyond both sides of the run.
            int pad=S(18),support=0,nearby=0,before=0,after=0;
            bool horizontal=x1-x0>=y1-y0;
            for(int y=Math.Max(y0-pad,0);y<=Math.Min(H-1,y1+pad);y++){
                for(int x=Math.Max(0,x0-pad);x<=Math.Min(W-1,x1+pad);x++){
                    if(field[y*W+x]!=1)continue;
                    support++;
                    if(horizontal?x<x0:y<y0)before++;
                    if(horizontal?x>x1:y>y1)after++;
                    if(x>=x0-reach&&x<=x1+reach&&y>=y0-reach&&y<=y1+reach)nearby++;
                }
            }
            int blue=0,core=0;
            foreach(int n in queue){
                int c=rgb[n];
                if((c&255) is >=124 and <=158&&G(c) is >=95 and <=125&&G(c)-(c>>16&255)>=31){
                    blue++;
                    if((c&255)-(c>>16&255)>=84)core++;
                }
            }
            if(support>=27*scale*scale&&nearby>=4*scale&&blue>=Math.Max(4,7*scale*scale)
                &&core>=Math.Max(2,4*scale*scale)&&Math.Min(before,after)>=6*scale*scale)
                hints.Add((center,Math.Min(blue,S(24))+Math.Min(Math.Min(before,after),S(16))));
        }
        bool NearMap(Point p)=>sites.Length==0||sites.Any(m=>DigFrame.Distance(p,m.P)<255);
        // A contour can run out of frame before the first reward icon does.
        // Ignore isolated UI strokes, including the skill bar and the minimap.
        for(int k=0;k<field.Length;k++){
            if(field[k]!=1)continue;
            int x=k%W,y=k/W;
            if(x>S(12)&&x<W-S(12)&&y>S(12)&&y<H-S(22))continue;
            Visit(k,1);
            if(queue.Count<45*scale*scale)continue;
            Point p=new((int)Math.Round(x/scale),(int)Math.Round(y/scale));
            if(!NearMap(p)||p.X<520&&p.Y<88||p.X>w-305&&p.Y<300||p.Y>900&&(p.X<500||p.X>w-550))continue;
            // A short patch of blue terrain just inside the top margin can
            // look like a clipped contour. Require contact or a longer line.
            if(p.Y is >8 and <=13 && p.X>13 && p.X<w-13 &&
               !queue.Any(i=>Math.Abs(i%W-x)>=S(32)||i/W-y>=S(32)))continue;
            if(p.X<=13)edge|=CutSide.Left;
            if(p.X>=w-13)edge|=CutSide.Right;
            if(p.Y<=13){
                // A centred 16:9 HUD on an ultrawide monitor can move buff
                // frames outside the usual top-left exclusion. Ignore only
                // their compact outlines, never an actual crossing.
                if(p.Y>8&&p.X<520+Math.Max(0,w-1920)/2&&
                   queue.All(i=>i/W<S(80)&&Math.Abs(i%W-x)<S(60)))continue;
                edge|=CutSide.Top;
            }
            if(p.Y>=1057)edge|=CutSide.Bottom;
        }
        var points=new List<Point>();
        foreach(var (p,_) in hints.OrderByDescending(h=>h.support)){
            if(points.All(q=>DigFrame.Distance(q,p)>95))points.Add(p);
            // Avoid covering the actual TAB map with a cloud of repeated hints.
            if(points.Count==5)break;
        }
        return new(points.ToArray(),edge);
    }
}
