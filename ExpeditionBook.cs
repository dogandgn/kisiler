using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Kisiler;

sealed partial record DigFrame
{
    // A fallback registration belongs to one approved map and one book.
    // It is never accepted as a survey, a tracking delta or a placement.
    internal (DigFrame Map,Point Shift,bool Mini)? BookRegistration {get;init;}

    // If the TAB cross is covered, use the relative layout of the world
    // strips, not the screen centre. Require a unique, visible constellation.
    internal int MatchWorldGroup(Point[] projected)
    {
        if(Strips.Length<2||Strips.Count(b=>b.Matches)!=1)return 0;
        var target=Strips.Single(b=>b.Matches);
        if(Distance(target.Offset,Point.Empty)>42)return 0;
        var others=Strips.Where(b=>!b.Matches&&Distance(b.Offset,target.Offset)>=18).ToArray();
        if(others.Length==0)return 0;
        var visible=Of(Landmark.Remnant);
        bool Seen(Point p)=>visible.Any(s=>Distance(s.P,p)<=4);
        int match=0;
        for(int i=0;i<projected.Length;i++){
            var p=projected[i];
            if(!Seen(p))continue;
            var origin=Point.Subtract(p,(Size)target.Offset);
            // Different bar lengths can shift a neighbour by a few TAB pixels.
            var ids=new HashSet<int>{i};
            foreach(var bar in others){
                var expected=Point.Add(origin,(Size)bar.Offset);
                int id=Array.FindIndex(projected,q=>Distance(q,expected)<=6);
                if(id<0||!Seen(projected[id])||projected.Count(q=>Distance(q,expected)<=9)!=1||!ids.Add(id))break;
            }
            if(ids.Count!=others.Length+1)continue;
            if(match!=0)return 0;
            match=i+1;
        }
        return match;
    }
}

sealed partial class Vision
{
    // Decode an immutable F9 snapshot once, only if needed. A new
    // survey or a different encounter has its own picture and lifetime.
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<DeskPicture,Point[]> contourCache=new();
    static Point[] BookStrokes(DeskPicture picture)
    {
        using var outline=picture.TryDecode(true);
        if(outline==null||outline.Width*(long)outline.Height>12000000)return [];
        var bounds=picture.Bounds;
        if(bounds.Width<=0||bounds.Height<=0)return [];
        var raw=outline.LockBits(new(0,0,outline.Width,outline.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        var ink=new int[outline.Width*outline.Height];
        try{Marshal.Copy(raw.Scan0,ink,0,ink.Length);}
        finally{outline.UnlockBits(raw);}
        var referenceStrokes=new List<Point>();
        for(int y=0;y<outline.Height;y+=2)
            for(int x=0;x<outline.Width;x+=2)
                if((ink[y*outline.Width+x]>>>24)>0)
                    referenceStrokes.Add(new(bounds.Left+(int)Math.Round(x*(double)bounds.Width/outline.Width),bounds.Top+(int)Math.Round(y*(double)bounds.Height/outline.Height)));
        return referenceStrokes.ToArray();
    }

    // Sparse maps can have fewer than three independent icons in view.
    // A visible stone and its world-space bar give candidate translations.
    // Verify them against the original F9 linework, not the world background.
    internal DigFrame MatchBookContours(DigFrame reference,DigFrame frame,DeskPicture? picture)
    {
        if(picture?.Contours==null||frame.Strips.Count(b=>b.Matches)!=1||
            frame.NeedsChoice||reference.NeedsChoice||Math.Abs(frame.Width-reference.Width)>4||
            reference.OffsetTo(frame)!=null||reference.BookMiniOffset(frame)!=null)return frame;
        bool mini=MiniCross();
        var players=frame.Of(Landmark.Player).Where(m=>m.Confidence>=.90).ToArray();
        if(!mini&&players.Length!=1)return frame;
        Point origin=mini?new(frame.Width-142,142):players[0].P;
        var bar=frame.Strips.Single(b=>b.Matches);
        if(DigFrame.Distance(bar.Offset,Point.Empty)>40)return frame;
        var predicted=Point.Add(origin,(Size)bar.Offset);
        var candidates=frame.Of(Landmark.Remnant).Where(m=>DigFrame.Distance(m.P,predicted)<=8).ToArray();
        if(candidates.Length!=1||candidates[0].Confidence<.78)return frame;
        var observed=candidates[0].P;
        var referenceStrokes=contourCache.GetValue(picture,BookStrokes);
        if(referenceStrokes.Length<40)return frame;
        bool IsLine(int k){
            int v=rgb[k],r=v>>16&255,g=G(v),b=v&255;
            return b>=95&&b<=216&&b-g is >=10 and <=55&&
                (Math.Abs(r-g)<=23||b-r>=51&&g-r>=17);
        }
        bool Found(Point p){
            int cx=S(p.X),cy=S(p.Y),r=S(2);
            for(int y=cy-r;y<=cy+r;y++)
                for(int x=cx-r;x<=cx+r;x++)if(IsLine(y*W+x))return true;
            return false;
        }
        double best=0,second=0;
        Point win=default;
        Span<byte> cells=stackalloc byte[144];
        Span<bool> covered=stackalloc bool[144];
        foreach(var stone in reference.Of(Landmark.Remnant)){
            var delta=Point.Subtract(observed,(Size)stone.P);
            // Count spatially distinct cells so a single line or a bright
            // blue icon cannot establish a match by itself.
            cells.Clear();covered.Clear();
            int samples=0,hits=0,spread=0;
            foreach(var stroke in referenceStrokes){
                var p=Point.Add(stroke,(Size)delta);
                int dx=p.X-origin.X,dy=p.Y-origin.Y;
                if(Math.Abs(dx)>=108||Math.Abs(dy)>=108||p.X<600||p.X>frame.Width-10||p.Y<12||p.Y>1040||
                   Math.Abs(p.X-observed.X)<10&&Math.Abs(p.Y-observed.Y)<10)continue;
                if(S(p.X)+S(3)>=W||S(p.Y)+S(3)>=H)continue;
                int cell=(dy+108)/18*12+(dx+108)/18;
                if(cells[cell]>=5)continue;
                cells[cell]++;samples++;
                if(!Found(p))continue;
                hits++;
                if(!covered[cell]){spread++;covered[cell]=true;}
            }
            double score=samples<40||spread<8?0:hits/(double)samples;
            if(Trace)Console.WriteLine($"Book contour {stone.P}: {hits}/{samples}, cells {spread}, score {score:F2}");
            if(score>best){second=best;best=score;win=delta;}
            else second=Math.Max(second,score);
        }
        return best>=.50&&best-second>=.18?
            frame with{BookRegistration=(reference,win,mini)}:frame;
    }
}
