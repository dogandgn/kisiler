namespace Kisiler;

enum Landmark { Remnant, Detonator, Currency, Rare, Unique, Special, Waystone, Mystery, Player, Bomb, Violet, Golden, Light, Field }
enum Placement { Unknown,Green,Red }
readonly record struct Ring(Placement Color,int Radius,bool Clipped=false);
readonly record struct BookStrip(Point Offset,bool Matches,bool Covered);
record Marker(Landmark Kind,Point P,double Confidence=1)
{
    internal int X=>P.X;
    internal int Y=>P.Y;
}

// Coordinates use a 1080-high TAB plane, with no screen origin or world projection.
sealed partial record DigFrame(Marker[] Marks,int? Remaining,int Width)
{
    internal string Area {get;init;}="";
    internal bool Regular {get;init;}
    internal Ring Preview {get;init;}
    internal Point? PreviewPointer {get;init;}
    internal double SurveyRange {get;init;}=1;
    internal double SurveyRadius {get;init;}

    // The HUD ring is in world pixels, the trigger and player are on TAB.
    // Only two aligned green previews can establish a conservative lower
    // bound on reach. Ring size is independent of the throw distance.
    DigFrame MeasurePreview(DigFrame first,Point shift)
    {
        if(Preview is not {Color:Placement.Green,Clipped:false,Radius:>=300 and <=600}||
           first.Preview is not {Color:Placement.Green,Clipped:false,Radius:>=300 and <=600}||
           Math.Abs(Preview.Radius-first.Preview.Radius)>20||Width!=first.Width||
           PreviewPointer is not Point p||first.PreviewPointer is not Point q||Distance(p,q)>8||
           NeedsChoice||Site!=null||Of(Landmark.Bomb).Length!=0||first.Of(Landmark.Bomb).Length!=0||
           Of(Landmark.Detonator) is not [var start]||first.Of(Landmark.Detonator) is not [var old]||
           Distance(start.P,Point.Add(old.P,(Size)shift))>4)return this;
        double radius=Math.Clamp(Math.Round(Math.Min(Preview.Radius,first.Preview.Radius)/370d,1),.8,1.5);
        var measured=this with{SurveyRadius=radius};
        if(Of(Landmark.Player) is not [{Confidence:>=.9} player]||
           first.Of(Landmark.Player) is not [{Confidence:>=.9} prior]||
           Distance(player.P,Point.Add(prior.P,(Size)shift))>3)return measured;
        // Same approximate world-to-TAB scale as the book strips. Reject
        // peripheral previews and budget for perspective and cursor offset.
        double Estimate(Point pointer,Point cross,Point trigger){
            if(Math.Abs(pointer.X-Width/2)>640||pointer.Y is <220 or >830)return 0;
            var point=new Point(cross.X+(int)Math.Round((pointer.X-Width*.5)/12.8),
                                cross.Y+(int)Math.Round((pointer.Y-540)/12.8));
            return DigPlanner.Reach(trigger,point);
        }
        double a=Estimate(p,player.P,start.P),b=Estimate(q,prior.P,old.P);
        if(Math.Abs(a-b)>.07||Math.Max(a,b)>2.05)return measured;
        return measured with{SurveyRange=Math.Max(1,Math.Min(a,b)-.16)};
    }
    internal BookStrip[] Strips {get;init;}=[];
    internal Marker[] Of(Landmark k)=>Marks.Where(m=>m.Kind==k).ToArray();
    internal Point[] Boundaries {get;init;}=[];
    internal CutSide Cut {get;init;}
    internal CutSide Edges {
        get {
            var sides=Cut;
            foreach(var m in Marks.Where(m=>m.Kind is not (Landmark.Player or Landmark.Bomb))){
                if(m.X<=43)sides|=CutSide.Left;
                if(m.X>=Width-43)sides|=CutSide.Right;
                if(m.Y<=82)sides|=CutSide.Top;
                if(m.Y>=1010)sides|=CutSide.Bottom;
            }
            return sides;
        }
    }
    internal bool Surveyable=>Marks.Count(m=>m.Kind is not (Landmark.Player or Landmark.Bomb)
        &&!(m.X>Width-305&&m.Y<300))>=3;
    internal bool SameStones(DigFrame previous)
    {
        var now=Of(Landmark.Remnant);
        var old=previous.Of(Landmark.Remnant);
        return old.Length==now.Length&&previous.OffsetTo(this) is Point shift&&
            old.All(s=>now.Any(m=>Distance(m.P,Point.Add(s.P,(Size)shift))<=4));
    }
    // The third capture is only needed if observations differ. Count votes
    // once per raw frame, never from the already merged preview.
    internal DigFrame StableStones(DigFrame first,DigFrame second,DigFrame latest)
    {
        Marker[]? Project(DigFrame raw){
            if(raw.Remaining!=latest.Remaining||raw.Site?.Selected!=latest.Site?.Selected||
               raw.OffsetTo(latest) is not Point d)return null;
            return raw.Of(Landmark.Remnant).Select(m=>m with{P=Point.Add(m.P,(Size)d)}).ToArray();
        }
        if(Project(first) is not {} a||Project(second) is not {} b)return this;
        var c=latest.Of(Landmark.Remnant);
        List<Marker> stable=[];
        foreach(var stone in c.Concat(b).Concat(a)){
            bool Near(Marker m)=>Distance(m.P,stone.P)<=4;
            if(stable.Any(m=>Distance(m.P,stone.P)<=6))continue;
            if((a.Any(Near)?1:0)+(b.Any(Near)?1:0)+(c.Any(Near)?1:0)>=2)stable.Add(stone);
        }
        return this with{Marks=Marks.Where(m=>m.Kind!=Landmark.Remnant).Concat(stable)
            .OrderBy(m=>m.Y).ThenBy(m=>m.X).ToArray()};
    }
    // A single-frame highlight may be an effect. Align before testing persistence.
    internal DigFrame? Verify(DigFrame first)
    {
        if((Site==null)!=(first.Site==null))return null;
        if(Remaining!=first.Remaining||!Surveyable||!first.Surveyable||first.OffsetTo(this) is not Point shift)return null;
        var paired=Boundaries.Where(p=>first.Boundaries.Any(q=>Distance(p,Point.Add(q,(Size)shift))<=14)).ToArray();
        var merged=Merge(first).MeasurePreview(first,shift) with {Boundaries=paired};
        // A low counter alone can also be a Grand Expedition in progress.
        // Require the same trigger and two nearby stones in both captures.
        if(merged.Remaining is not (>0 and <=9) || merged.Remaining+merged.Of(Landmark.Bomb).Length>9||
            merged.Of(Landmark.Remnant).Length is <2 or >8||
            merged.Of(Landmark.Detonator) is not [var start]||first.Of(Landmark.Detonator) is not [var previous]||
            Distance(Point.Add(previous.P,(Size)shift),start.P)>4)return merged;
        var old=first.Of(Landmark.Remnant);
        int stable=Of(Landmark.Remnant).Count(m=>DigPlanner.Reach(start.P,m.P)<=merged.Remaining+1&&
            old.Any(p=>Distance(m.P,Point.Add(p.P,(Size)shift))<=4));
        return merged with{Regular=stable>=2};
    }
    internal bool Valid=>CanReview(false);
    internal bool CanReview(bool known)=>Surveyable && Remaining is >=0 and <=60 && (known||Remaining>0) && Of(Landmark.Detonator).Length==1
        && (Site==null||Regular||known)&&Of(Landmark.Remnant).Length is >0 and <=40 && Marks.Length>=(Regular?3:4);
    internal static double Distance(Point a,Point b)=>Math.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y));
    internal DigFrame Merge(DigFrame? earlier)
    {
        if(earlier==null||earlier.OffsetTo(this) is not Point d)return this;
        var marks=Marks.ToList();
        foreach(var m in earlier.Marks.Where(m=>m.Kind is not (Landmark.Detonator or Landmark.Bomb or Landmark.Player))){
            var p=Point.Add(m.P,(Size)d);
            // Keep previously observed targets across pans, including off-screen ones.
            // Never infer a new landmark from terrain or carry over moving objects.
            if(marks.All(a=>Distance(a.P,p)>6))marks.Add(m with{P=p});
        }
        return this with{Marks=marks.Take(120).ToArray(),Area=Area.Length>0?Area:earlier.Area};
    }
    internal Point? OffsetTo(DigFrame next)
    {
        if((Site!=null&&next.NeedsChoice)||(next.Site!=null&&NeedsChoice))return null;
        if(!string.IsNullOrWhiteSpace(Area)&&!string.IsNullOrWhiteSpace(next.Area)&&
           !string.Equals(Area,next.Area,StringComparison.OrdinalIgnoreCase))return null;
        // Votes from unrelated symbols and duplicates must not outvote unique landmarks.
        // The corner minimap uses the same symbols and can match a real subset
        // of TAB exactly. Never let it establish a map translation by itself.
        var shift=Align(Anchors(this),Anchors(next));
        if(shift is Point d&&Site!=null&&next.Site!=null&&
           !Site.Matches(next.Site,d))return null;
        return shift;
    }
    static Marker[] Anchors(DigFrame frame)=>frame.Marks.Where(m=>
        m.Kind is not (Landmark.Player or Landmark.Bomb)&&
        !(m.X>frame.Width-305&&m.Y<300)).ToArray();
    internal static Point? AlignTrail(IEnumerable<Marker> reference,DigFrame next)
    {
        var current=next.Marks.Where(m=>(m.Kind is Landmark.Detonator or Landmark.Remnant or Landmark.Bomb)&&
            !(m.X>next.Width-305&&m.Y<300)).ToArray();
        if(!current.Any(m=>m.Kind==Landmark.Bomb))return null;
        return Align(reference.ToArray(),current);
    }
    // The corner map pins distant icons to its edges. Only its interior
    // has the same relative positions as TAB. Use it for a book match only.
    internal Point? BookMiniOffset(DigFrame next)
    {
        var inner=next.Marks.Where(m=>m.Kind is not (Landmark.Player or Landmark.Bomb)
            &&m.X>next.Width-250&&m.X<next.Width-36&&m.Y>36&&m.Y<249).ToArray();
        return Align(Anchors(this),inner,true);
    }
    static Point? Align(Marker[] a,Marker[] b,bool mini=false)
    {
        if(a.Length<3||b.Length<3)return null;
        var deltas=from l in a from r in b where l.Kind==r.Kind select new Point(r.X-l.X,r.Y-l.Y);
        var choices=deltas.GroupBy(d=>d).Select(g=>(d:g.Key,n:g.Count())).OrderByDescending(v=>v.n).Take(32);
        int best=0,second=0;Point shift=default;
        var indexed=b.ToLookup(m=>m.Kind);
        foreach(var (d,_) in choices){
            int score=0;
            foreach(var l in a)
                if(indexed[l.Kind].Any(r=>Math.Abs(r.X-l.X-d.X)<=3&&Math.Abs(r.Y-l.Y-d.Y)<=3))score++;
            if(score>best){
                if(Distance(shift,d)>8)second=best;
                best=score;shift=d;
            }else if(Distance(shift,d)>8)second=Math.Max(second,score);
        }
        int required=mini?Math.Max(3,(int)Math.Ceiling(b.Length*.6)):Math.Max(3,(int)Math.Ceiling(Math.Min(a.Length,b.Length)*.38));
        return best>=required&&best>=second+2?shift:null;
    }
}

sealed partial class Vision
{
    // Normalized local brightness descriptors. Evaluate high-contrast samples before the full patch.
    sealed class Sig(Landmark kind,int[] v)
    {
        internal readonly Landmark Kind=kind;
        internal readonly int[] V=v;
        internal readonly int Sum=v.Sum();
        internal readonly double Energy=v.Sum(t=>t*t)-Math.Pow(v.Sum(),2)/v.Length;
    }
    static readonly Lazy<Sig[]> Marks=new(()=>{
        using var s=new StreamReader(Resource("expedition-features.txt"));
        return s.ReadToEnd().Split('\n',StringSplitOptions.RemoveEmptyEntries).Select(line=>{
            var parts=line.Split(' ');
            return new Sig(Enum.Parse<Landmark>(parts[0]),Convert.FromBase64String(parts[1]).Select(b=>b-128).ToArray());
        }).ToArray();
    });
    // Project the 13x13 reference onto the actual pixel grid. Repeating
    // nearest-neighbour samples overweights thin strokes at small UI sizes.
    Sig Project(Sig source,int radius,double dx=0,double dy=0)
    {
        int side=2*radius+1;
        var values=new int[side*side];
        for(int i=0;i<values.Length;i++){
            double x=Math.Clamp((i%side-radius+dx)/scale+6,0,12);
            double y=Math.Clamp((i/side-radius+dy)/scale+6,0,12);
            int a=Math.Min((int)x,11),b=Math.Min((int)y,11);
            double Row(int j)=>source.V[j*13+a]*(1-(x-a))+source.V[j*13+a+1]*(x-a);
            values[i]=(int)Math.Round(Row(b)*(1-(y-b))+Row(b+1)*(y-b));
        }
        return new(source.Kind,values);
    }
    // F7 and tracking need a translation of an approved map, not a new survey.
    // Fall back to all landmark types on sparse maps, a counter change or weak consensus.
    internal DigFrame ReadCurrent(DigFrame reference,bool tracking=false,int? expected=null)
    {
        int width=(int)Math.Round(W/scale);
        if(H<540||width<1300||width>4200||H/scale>1100)return new([],null,width);
        if(MiniCross()){
            var mini=ReadDigRegion(tracking,false,false,corner:true);
            if(reference.BookMiniOffset(mini)!=null)return mini;
        }
        if(reference.Regular){
            var current=ReadDigRegion(tracking,false,false,site:tracking,adjust:!tracking||reference.Lighting!=null);
            return current.ForTracking(reference,expected);
        }
        if(reference.Marks.Count(m=>m.Kind==Landmark.Remnant)>=5&&
           (!tracking||expected==null||ReadCount()==expected)){
            // Recheck lighting on a normal F7 only if the cheap registration
            // fails. A dim approved survey still uses calibration immediately.
            var fast=ReadDigRegion(tracking,false,false,stones:true,bookMap:tracking?null:reference,
                adjust:reference.Lighting!=null);
            if((tracking||fast.Marks.Count(m=>m.Kind==Landmark.Player&&m.Confidence>=.9)==1)&&
               fast.Surveyable&&reference.OffsetTo(fast) is Point shift){
                int count=0,agree=0;
                foreach(var m in fast.Marks){
                    if(m.Kind!=Landmark.Remnant||m.X>width-305&&m.Y<300)continue;
                    count++;
                    var p=Point.Subtract(m.P,(Size)shift);
                    if(reference.Marks.Any(s=>s.Kind==Landmark.Remnant&&DigFrame.Distance(s.P,p)<=4))agree++;
                }
                if(agree>=5&&agree*5>=count*4)return fast;
            }
        }
        return ReadDigRegion(tracking,false,false,adjust:!tracking||reference.Lighting!=null);
    }
    internal DigFrame ReadBookMap(DigFrame reference,RecipePick[] picks,DeskPicture? picture=null)
    {
        var frame=ReadCurrent(reference);
        if(picks.Length==0||scale<.85)return frame;
        int length=picks.Max(p=>p.Waves)+1;
        var slots=picks.Select(p=>InheritedSlot(p.Hit)).OfType<int>().Distinct().ToArray();
        if(length is <2 or >10||slots.Length!=1||slots[0]>=length)return frame;
        frame=frame with{Strips=BookStrips(length,slots[0])};
        return MatchBookContours(reference,frame,picture);
    }
    // Locate the parchment button at the right edge of each world-space rune
    // strip. The crown is measured from that edge, not the edge of the screen.
    // Offsets are approximate and can only corroborate nearby, visible map icons.
    BookStrip[] BookStrips(int length,int slot)
    {
        List<BookStrip> strips=[];
        int gap=S(2),middle=S(6),last=S(12),end=S(15),spine=S(1);
        int left=Math.Max(S(594),W/2-S(580)),right=Math.Min(W-S(20),W/2+S(870));
        for(int y=S(36);y<Math.Min(H-S(20),S(940));y++)
        for(int x=left;x<right;x++){
            int k=y*W+x;
            if(G(rgb[k])<160||G(rgb[k+last*W])<135||G(rgb[k-gap*W])>93||G(rgb[k-gap])>105)continue;
            bool Page(int i)=>G(rgb[i])>145&&G(rgb[i+spine])>139&&G(rgb[i+gap])<130&&
                G(rgb[i+S(4)])>125&&G(rgb[i+S(13)])>135&&G(rgb[i+end])<122;
            if(!Page(k+gap*W)||!Page(k+middle*W)||!Page(k+last*W))continue;
            double button=x/scale+7,barY=y/scale+5;
            var offset=new Point((int)Math.Round((button-61-(length-1)*28.4-W/(2*scale))/12.8),
                (int)Math.Round((barY-315)/12.8));
            if(strips.Any(b=>DigFrame.Distance(b.Offset,offset)<3))continue;
            int crowns=0,observed=-1;
            bool covered=false;
            for(int j=0;j<length;j++){
                double cx=button-61-(length-1-j)*56.8;
                if(cx<598){if(j==slot)covered=true;continue;}
                int gold=0;
                for(int v=S(barY-30);v<=S(barY-18);v++)
                for(int u=S(cx-10);u<=S(cx+10);u++){
                    int p=rgb[v*W+u],r=p>>16&255;
                    if(r>171&&G(p)>126&&r-(p&255)>42)gold++;
                }
                if(gold>=37*scale*scale){crowns++;observed=j;}
            }
            if(crowns==1||covered&&crowns==0)
                strips.Add(new(offset,observed==slot,covered&&crowns==0));
        }
        return strips.ToArray();
    }
    bool MiniCross()
    {
        // This is only a prefilter. The interior landmarks must independently
        // agree with the approved map before we can use this smaller region.
        int amber=0;
        for(int y=S(139);y<=S(145);y++)
        for(int x=W-S(145);x<=W-S(139);x++){
            int c=rgb[y*W+x],r=c>>16&255,g=G(c);
            if(r>=162&&g>=70&&g<180&&r-g>35&&(c&255)<66)amber++;
        }
        return amber>=8*scale*scale;
    }
    internal DigFrame ReadDig(bool tracking=false,bool review=false,bool survey=false)=>
        ReadDigRegion(tracking,review,survey);
    DigFrame ReadDigRegion(bool tracking,bool review,bool survey,bool corner=false,bool stones=false,bool site=false,DigFrame? bookMap=null,Vision? original=null,bool adjust=false)
    {
        int w=(int)Math.Round(W/scale);
        if(H<540||w<1300||w>4200||H/scale>1100)return new([],null,w);
        var found=new List<Marker>();
        int top=S(52),bottom=Math.Min(H-S(9),S(1051)),right=W-S(14),left=S(14);
        if(corner){left=W-S(267);right=W-S(30);top=S(24);bottom=S(254);}
        byte[] gray=buffer?.Gray??GC.AllocateUninitializedArray<byte>(rgb.Length);
        int grayStart=corner?(top-S(8))*W:0,grayEnd=corner?(bottom+S(8))*W:gray.Length;
        for(int i=grayStart;i<grayEnd;i++){
            int p=rgb[i];gray[i]=(byte)(((p>>16&255)+2*G(p)+(p&255))>>2);
        }
        int[] baseOffsets=Enumerable.Range(0,169).Select(i=>(int)Math.Round((i/13-6)*scale)*W+(int)Math.Round((i%13-6)*scale)).ToArray();
        if(original==null&&!corner&&(review||survey||adjust)&&
            MapLighting(gray,baseOffsets,left,right,top,bottom) is {} tone){
            var corrected=new Vision(this,tone);
            return corrected.ReadDigRegion(tracking,review,survey,corner,stones,site,bookMap,this);
        }
        int[] Grid(int radius){
            int side=2*radius+1;
            return Enumerable.Range(0,side*side).Select(i=>(i/side-radius)*W+i%side-radius).ToArray();
        }
        int[] smallOffsets=scale<.93?Grid(S(6)):[];
        int triggerRadius=Math.Max(2,S(6)-1);
        int[] triggerOffsets=scale<.93?Grid(triggerRadius):[];
        bool examine=(review||survey)&&!tracking&&scale>=.93;
        foreach(var source in Marks.Value){
            var kind=source.Kind;
            if(stones&&kind!=Landmark.Remnant)continue;
            if(site&&kind is not (Landmark.Detonator or Landmark.Bomb or Landmark.Remnant))continue;
            bool small=smallOffsets.Length!=0&&kind is Landmark.Remnant or Landmark.Detonator;
            bool trigger=kind==Landmark.Detonator;
            var offsets=small?(trigger?triggerOffsets:smallOffsets):baseOffsets;
            var sig=small?Project(source,trigger?triggerRadius:S(6)):source;
            var outline=small&&trigger?Project(source,S(6)):null;
            var vals=sig.V;
            int hi=Array.IndexOf(vals,vals.Max()),lo=Array.IndexOf(vals,vals.Min());
            int a=offsets[hi],b=offsets[lo];
            int diff=Math.Max(22,(int)((vals[hi]-vals[lo])*(small||examine&&kind==Landmark.Special?.31:.46)));
            double threshold=kind switch {
                Landmark.Detonator=>small?.70:.68,Landmark.Player=>.71,Landmark.Bomb=>.78,Landmark.Unique=>.72,
                Landmark.Remnant=>.78,Landmark.Violet or Landmark.Golden or Landmark.Light=>.86,_=>.81
            };
            if(kind==Landmark.Player&&tracking)continue;
            for(int y=top;y<bottom;y++){
                int end=y*W+right;
                for(int k=y*W+left;k<end;k++){
                    if(gray[k+a]-gray[k+b]<diff)continue;
                    int col=rgb[k+a],r=col>>16&255,g=G(col),bl=col&255;
                    bool possible=kind switch {
                        Landmark.Remnant=>bl>(small?127:145)&&bl>r+12&&g>(small?101:130),
                        Landmark.Detonator when small=>g>83&&gray[k+S(2)*W-S(2)]<86,
                        Landmark.Detonator=>g>80,
                        Landmark.Special=>bl>155&&g>145&&bl>=r,
                        Landmark.Currency=>r>(examine?150:165)&&g>140&&r>bl+38,
                        Landmark.Rare=>r>195&&g>178&&r>bl+15,
                        Landmark.Unique=>r>87&&r>bl+62&&g<155,
                        Landmark.Mystery=>r>(examine?149:165)&&r>bl+18,
                        Landmark.Violet=>bl>145&&r>140&&bl>=g-8,
                        Landmark.Golden=>r>=210&&g>=190&&r>bl+22,
                        Landmark.Light=>bl>=224&&g>=(examine?205:215)&&r>=190,
                        Landmark.Player=>r>134&&r>bl+80&&g>72,
                        _=>g>116
                    };
                    if(!possible)continue;
                    int dot=0,sum=0,squares=0;
                    for(int j=0;j<vals.Length;j++){
                        int v=gray[k+offsets[j]];
                        dot+=v*vals[j];sum+=v;squares+=v*v;
                    }
                    double variance=squares-sum*(double)sum/vals.Length;
                    if(variance<118*vals.Length)continue;
                    double score=(dot-sum*(double)sig.Sum/vals.Length)/Math.Sqrt(variance*sig.Energy);
                    if(score<threshold){
                        // At lower resolutions the adjoining chest can lose its
                        // own silhouette. Check an otherwise strong blue match
                        // on the exposed pixels before rejecting it.
                        if(examine&&kind is Landmark.Special or Landmark.Currency or Landmark.Unique){
                            if(kind==Landmark.Currency&&bl>155)continue;
                            if(score<(kind==Landmark.Unique?.65:.78)||!SoftCore(gray,k,offsets,sig))continue;
                        }else if(!small&&trigger){
                            if(score<.64)continue;
                        }else if(!small||trigger||score<.69||PatchScore(gray,k,offsets,vals,true)<.85)continue;
                    }
                    if(trigger&&!small&&(score<threshold||g<=116)){
                        int metal=0,baseShade=0;
                        foreach(int off in offsets){
                            int c=rgb[k+off];
                            if(G(c)>80&&Math.Abs((c>>16&255)-(c&255))<=20)metal++;
                            if(off>W&&gray[k+off]<50)baseShade++;
                        }
                        if(metal<18||baseShade<22)continue;
                        // A blurred digit can resemble the cap. Require the
                        // illuminated rim under the shadow of the housing.
                        if(score<threshold&&(gray[k+S(5)*W-S(3)]-gray[k+S(2)*W-S(3)]<24||
                            gray[k+S(4)*W-S(5)]<gray[k]))continue;
                    }
                    if(small){
                        int details=0;
                        foreach(int off in offsets){
                            int c=rgb[k+off],red=c>>16&255,green=G(c),blue=c&255;
                            if(trigger?green>95&&Math.Abs(red-blue)<22:
                                blue>135&&blue-red is >21 and <117&&green>110)details++;
                        }
                        if(outline!=null){
                            // Pale cap, dark base. On bright terrain the outside
                            // rim can disappear, so also check the inner silhouette.
                            if(details<3)continue;
                            int dark=0,shadow=0;
                            dot=sum=squares=0;
                            for(int j=0;j<smallOffsets.Length;j++){
                                int v=gray[k+smallOffsets[j]];
                                if(smallOffsets[j]>W/2&&v<54){
                                    dark++;
                                    if(v<24)shadow++;
                                }
                                dot+=v*outline.V[j];sum+=v;squares+=v*v;
                            }
                            if(dark<smallOffsets.Length/6)continue;
                            variance=squares-sum*(double)sum/smallOffsets.Length;
                            double rim=(dot-sum*(double)outline.Sum/smallOffsets.Length)/Math.Sqrt(variance*outline.Energy);
                            if(rim<.71&&(score<.75||details<offsets.Length/6||shadow<2))continue;
                        }else if(details<offsets.Length/5)continue;
                    }
                    // Require both colour and shape for rare symbols.
                    if(kind is Landmark.Violet or Landmark.Golden or Landmark.Light){
                        int pixels=0;
                        foreach(int off in offsets){
                            int c=rgb[k+off],red=c>>16&255,green=G(c),blue=c&255;
                            if(kind switch{
                                Landmark.Violet=>blue>95&&blue>green+42&&red>green+17,
                                Landmark.Golden=>red>178&&red>blue+75&&green>110,
                                _=>blue>144&&blue>red+30
                            })pixels++;
                        }
                        if(pixels<(kind==Landmark.Violet?11:23))continue;
                    }
                    if(kind==Landmark.Unique&&(offsets.Count(off=>RedStroke(rgb[k+off]))<29||
                        gray[k+offsets[6*13+8]]>95&&gray[k+offsets[7*13+8]]>95))continue;
                    // The gold variants share a silhouette. Only the bright one has
                    // a large saturated gold centre, even behind a portal icon.
                    if(kind is Landmark.Rare or Landmark.Currency){
                        int gold=0,shaded=0;
                        foreach(int off in offsets){
                            int c=rgb[k+off];
                            if((c>>16&255)>=222&&G(c)>175&&(c&255)<140)gold++;
                            if((c>>16&255)>=197&&G(c)>155&&(c&255)<136)shaded++;
                        }
                        bool rare=gold>=15||lighting!=null&&kind==Landmark.Rare&&score>.90&&shaded>=15;
                        if((survey||review)&&score<.90&&!ChestCore(k,S(6),rare))continue;
                        found.Add(new(rare?Landmark.Rare:Landmark.Currency,
                            new((int)Math.Round((k%W)/scale),(int)Math.Round(y/scale)),score));
                        continue;
                    }
                    found.Add(new(kind,new((int)Math.Round((k%W)/scale),(int)Math.Round(y/scale)),score));
                }
            }
        }
        if(!stones&&!corner)FindCoveredTriggers(found,gray,left,right,top,bottom);
        var stoneGrid=smallOffsets.Length==0?baseOffsets:smallOffsets;
        if(!stones&&!site){
            FindRedRewards(found,baseOffsets,left,right,top,bottom,gray);
            var chests=found.Where(IsChest).DistinctBy(m=>m.P).ToArray();
            FindChestStones(found,chests,gray,stoneGrid,left,right,top,bottom);
        }
        if(!tracking&&!review&&!survey)FindPlayerCross(found,left,right,top,bottom);
        if(!tracking&&!stones)FindFaintStones(found,gray,stoneGrid,left,right,top,bottom);
        var keep=new List<Marker>();
        void KeepDistinct(List<Marker> candidates){
            foreach(var m in candidates.OrderByDescending(m=>m.Confidence)){
                if(keep.Count>=120)break;
                if(keep.All(p=>DigFrame.Distance(p.P,m.P)>6))keep.Add(m);
            }
        }
        if(examine)found.RemoveAll(m=>m.Kind is Landmark.Unique or Landmark.Mystery&&CaptionInk(m,gray));
        KeepDistinct(found);
        if((survey||review)&&!tracking&&!corner&&!stones&&!site){
            if(smallOffsets.Length!=0)KeepDistinct(SmallSymbols(gray,smallOffsets,left,right,top,bottom));
            KeepDistinct(OverlappingMarks(keep,gray,stoneGrid,left,right,top,bottom));
            CoveredRed(keep,baseOffsets,left,right,top,bottom);
            // The lower action bar and counter frames are opaque. Weak
            // handle matches inside them are usually the metal slot rim.
            keep.RemoveAll(m=>m.Y>=924&&m.Confidence<.90&&
                (m.X<510||m.X>w-510||Math.Abs(m.X-w/2-340)<55||
                  Math.Abs(m.X-w/2-230)<55&&(original??this).ReadCount(true)!=null));
            // Single gold glints in the HUD or on sand must not expand the
            // survey by hundreds of pixels. Keep strong or nearby rewards,
            // and never trim a separate encounter or a sparse partial scan.
            var landmarks=keep.Where(m=>m.Kind is not (Landmark.Player or Landmark.Bomb)).ToArray();
            if(landmarks.Count(m=>m.Kind==Landmark.Remnant)>=3)
                keep.RemoveAll(m=>m.Kind is Landmark.Currency or Landmark.Rare or Landmark.Mystery&&m.Confidence<.93&&
                    landmarks.All(n=>n==m||DigFrame.Distance(n.P,m.P)>300));
            var chests=keep.Where(IsChest).ToArray();
            keep.RemoveAll(m=>scale>=.93&&m.Kind==Landmark.Remnant&&m.Confidence<.78&&
                chests.All(c=>DigFrame.Distance(c.P,m.P)>16));
        }
        if(bookMap!=null){
            // On F7 an icon can move in front of an approved stone even
            // when the reward itself was invisible on F9. Check only missing
            // positions and require fresh visual evidence of the stone.
            if(bookMap.OffsetTo(new([..keep],null,w)) is Point pan){
                var missing=bookMap.Of(Landmark.Remnant).Select(s=>Point.Add(s.P,(Size)pan))
                    .Where(p=>!keep.Any(m=>m.Kind==Landmark.Remnant&&DigFrame.Distance(m.P,p)<=4)).ToArray();
                var chests=bookMap.Marks.Where(m=>m.Kind is Landmark.Currency or Landmark.Rare)
                    .Select(c=>c with{P=Point.Add(c.P,(Size)pan)})
                    .Where(c=>missing.Any(p=>DigFrame.Distance(c.P,p)<=15)).ToList();
                foreach(var p in missing){
                    int x=S(p.X),y=S(p.Y),r=S(16);
                    FindRedRewards(chests,baseOffsets,Math.Max(left,x-r),Math.Min(right,x+r+1),
                        Math.Max(top,y-r),Math.Min(bottom,y+r+1),gray);
                }
                found.Clear();
                FindChestStones(found,chests.DistinctBy(c=>c.P).ToArray(),gray,stoneGrid,left,right,top,bottom);
                // Reuse the alignment instead of repeating a full contrast
                // search over the book, HUD and every already matched stone.
                foreach(var p in missing){
                    int x=S(p.X),y=S(p.Y),r=S(4);
                    FindFaintStones(found,gray,stoneGrid,Math.Max(left,x-r),Math.Min(right,x+r+1),
                        Math.Max(top,y-r),Math.Min(bottom,y+r+1));
                }
                found.RemoveAll(m=>!missing.Any(p=>DigFrame.Distance(m.P,p)<=4));
                KeepDistinct(found);
            }
        }
        var hud=original??this;
        string area="";
        if(review){
            var title=hud.Labels([new Rectangle(W-S(295),S(42),S(292),S(24))],false,61,true)[0].Trim();
            if(title.Length is >2 and <34&&title.All(c=>char.IsLetter(c)||c is ' ' or '\'' or '-'))area=title;
        }
        var frame=new DigFrame(keep.OrderBy(p=>p.Y).ThenBy(p=>p.X).ToArray(),hud.ReadCount(),w){
            Area=area,LeftCount=corner||stones?null:hud.ReadCount(leftSlot:true),Lighting=lighting};
        if(!(review||survey)||!frame.Surveyable)return frame;
        var surveyResult=Survey(frame.Marks);
        return frame with{Boundaries=surveyResult.Boundaries,Cut=surveyResult.Cut};
    }
    // Checkpoint can cover the centre of the Detonator. The T-handle and
    // the lower shaft stay visible independently of the text position.
    // Brightness profiles relative to the shaft, in the 1080-high TAB plane.
    static readonly int[] HandleProfile=[
        105,65,40,20,150,45,70,60,75,
        95,145,150,180,165,95,50,30,55,
        45,30,25,65,155,150,140,125,100,
        45,35,30,15,125,15,15,30,65,
        55,40,30,70,115,20,25,35,35,
        55,45,45,130,115,20,25,35,45,
        50,35,65,70,120,50,40,30,35];
    static readonly int[] ShaftProfile=[
        20,20,20,20,85,25,15,
        50,10,25,40,90,20,15,
        25,15,55,25,85,25,15,
        65,35,45,40,100,25,25,
        125,100,50,55,90,30,35,
        30,75,90,65,120,30,25];
    void FindCoveredTriggers(List<Marker> found,byte[] gray,int left,int right,int top,int bottom)
    {
        int[] Grid(int x,int y,int side,int count)=>Enumerable.Range(0,count)
            .Select(i=>(int)Math.Round((y+i/side)*scale)*W+(int)Math.Round((x+i%side)*scale)).ToArray();
        var handle=Grid(-4,-14,9,HandleProfile.Length);
        var shaft=Grid(-4,1,7,ShaftProfile.Length);
        bool small=scale<.93;
        var face=Grid(-3,-6,6,36);
        var side=Grid(1,0,3,18);
        int cap=-S(12)*W,shadow=-S(10)*W+S(2),stem=S(3)*W,gap=stem+S(2);
        for(int y=top;y<bottom;y++){
            int end=y*W+right;
            for(int k=y*W+left;k<end;k++){
                int contrast=gray[k+cap]-gray[k+shadow];
                if(contrast<(small?48:42)||gray[k+gap]>(small?54:120)||
                   gray[k+stem]-gray[k+gap]<(small?6:16))continue;
                double upper=PatchScore(gray,k,handle,HandleProfile);
                if(upper<(small?.49:.69))continue;
                double lower=PatchScore(gray,k,shaft,ShaftProfile);
                if(lower<(small?.50:.73))continue;
                if(!small&&upper+lower<1.53)continue;
                int tint=0;
                foreach(int off in shaft){
                    int p=rgb[k+off];
                    tint+=Math.Abs((p>>16&255)-(p&255));
                }
                if(tint>15*shaft.Length)continue;
                if(small){
                    // Resampling blends the thin shaft into the shadow. Check
                    // the larger bright face and dark side as independent areas.
                    int light=0,dark=0,peak=0;
                    foreach(int off in face){int value=gray[k+off];light+=value;peak=Math.Max(peak,value);}
                    foreach(int off in side)dark+=gray[k+off];
                    if(upper+lower<1.13||dark>44*side.Length||light<80*face.Length||peak<142)continue;
                }
                found.Add(new(Landmark.Detonator,new((int)Math.Round((k%W)/scale),(int)Math.Round(y/scale)),
                    (upper+lower)/2));
            }
        }
    }
    // Compare only the visible part of a symbol. Re-center both vectors on
    // those same pixels, otherwise the bright chest biases the correlation.
    double PatchScore(byte[] gray,int k,int[] grid,int[] values,bool stone=false,Rectangle? covered=null,bool faint=false)
    {
        int n=0,dot=0,x=0,y=0,xx=0,yy=0,blue=0;
        for(int i=0;i<grid.Length;i++){
            int p=k+grid[i];
            if(stone){
                int c=rgb[p],r=c>>16&255,g=G(c),b=c&255;
                if(faint&&gray[p]<6||(covered is Rectangle box?box.Contains(p%W,p/W):r>b+20))continue;
                if(faint?StoneBlue(c):b>120&&b>r+35&&g>90&&b>g+12)blue++;
            }
            int a=gray[p],v=values[i];
            dot+=a*v;x+=a;y+=v;xx+=a*a;yy+=v*v;n++;
        }
        if(stone&&(n*5<grid.Length*2||blue*10<grid.Length||n>grid.Length*.95))return 0;
        double variance=xx-x*(double)x/n,energy=yy-y*(double)y/n;
        if(variance<118*n||energy<=0)return 0;
        double score=(dot-x*(double)y/n)/Math.Sqrt(variance*energy);
        // With a red icon over the centre, the exposed blue edge is often
        // only a few pixels wide. Require stronger colour evidence there.
        if(covered!=null&&score<.81&&blue*5<n)return 0;
        return score;
    }
    static bool IsChest(Marker m)=>m.Kind is Landmark.Currency or Landmark.Rare or Landmark.Unique;
    void FindChestStones(List<Marker> found,Marker[] chests,byte[] gray,int[] grid,int left,int right,int top,int bottom)
    {
        if(chests.Length==0)return;
        // A chest can cover the brightest pixel used by the fast matcher.
        // Search just the adjacent ring, never the whole frame with a partial mask.
        var shapes=Marks.Value.Where(s=>s.Kind==Landmark.Remnant)
            .Select(s=>grid.Length==169?s:Project(s,S(6))).ToArray();
        int reach=S(15);
        int flank=Math.Max(2,S(2));
        foreach(var chest in chests){
            int cx=S(chest.X),cy=S(chest.Y);
            // The red icon has a dark outline and a nearly black interior.
            // Exclude its entire footprint, not just the saturated red pixels.
            int r=S(7);
            Rectangle? covered=chest.Kind==Landmark.Unique?new Rectangle(cx-r,cy-r,r*2+1,r*2+1):null;
            for(int y=Math.Max(top,cy-reach);y<=Math.Min(bottom-1,cy+reach);y++)
            for(int x=Math.Max(left,cx-reach);x<=Math.Min(right-1,cx+reach);x++){
                int k=y*W+x;
                if(!Blue(rgb[k])&&!Blue(rgb[k+W])&&!Blue(rgb[k-W])&&
                   (covered==null||!Blue(rgb[k-flank])&&!Blue(rgb[k+flank])&&
                    !Blue(rgb[k-W*flank])&&!Blue(rgb[k+W*flank])))continue;
                var p=new Point((int)Math.Round(x/scale),(int)Math.Round(y/scale));
                if(DigFrame.Distance(p,chest.P) is <=6 or >15)continue;
                foreach(var sig in shapes){
                    var score=PatchScore(gray,k,grid,sig.V,true,covered);
                    if(score<(covered!=null?(scale<.8?.70:.77):.81))continue;
                    found.Add(new(Landmark.Remnant,p,score));
                }
            }
        }
        static bool Blue(int c)=>(c&255)>103&&(c&255)>(c>>16&255)+20&&(c&255)>G(c)+9;
    }
    // The orange TAB cross moves with the map. Its dark gaps and amber tips
    // distinguish it from the yellow Detonator cross and orange terrain.
    void FindPlayerCross(List<Marker> found,int left,int right,int top,int bottom)
    {
        if(scale<.85)return;
        int dx=S(2),dy=W*S(2),sx=S(1),sy=W*S(1);
        bool Core(int i){
            int c=rgb[i],r=c>>16&255,g=G(c);
            return r is >=166 and <=224&&g is >=73 and <=113&&r-g>=74&&(c&255)<66;
        }
        bool Tip(int i){
            int c=rgb[i],r=c>>16&255,g=G(c);
            return r>=183&&g>=115&&g<200&&r-g>32&&g-(c&255)>68;
        }
        for(int y=top;y<bottom;y++){
            for(int k=y*W+left,end=y*W+right;k<end;k++){
                if(!Core(k)||!Core(k-sx)||!Core(k+sx))continue;
                if(!Tip(k-dx-dy)&&!Tip(k-dx-sy)||!Tip(k+dx-dy)&&!Tip(k+dx-sy))continue;
                if(!Tip(k-dx+dy)&&!Tip(k-dx+sy)||!Tip(k+dx+dy)&&!Tip(k+dx+sy))continue;
                if(Tip(k-dy)||Tip(k+dy)||Core(k-dy)||Core(k+dy))continue;
                int glow=0;
                for(int v=-4;v<=4;v+=2)for(int u=-4;u<=4;u+=2){
                    if(Math.Abs(u)!=4&&Math.Abs(v)!=4)continue;
                    int c=rgb[k+(int)Math.Round(v*scale)*W+(int)Math.Round(u*scale)];
                    if((c>>16&255)>166&&(c&255)<(c>>16&255)-60)glow++;
                }
                // Against fire the outer glow is unreliable. Require the
                // narrow amber tips and dark orange centre of the X instead.
                if(glow>8){
                    bool Amber(int p)=>Tip(p)&&(rgb[p]&255)<62&&(rgb[p]>>16&255)>202;
                    if(!Amber(k-dx+dy)||!Amber(k+dx+sx+dy)||!Amber(k+dx-sy)||
                        (rgb[k]&255)>48||G(rgb[k])>103)continue;
                }
                found.Add(new(Landmark.Player,new((int)Math.Round((k%W)/scale),(int)Math.Round(y/scale)),.97));
            }
        }
    }
    // The blue Remnant may cover the upper right of a red award. Recognise
    // the remaining red strokes independently of the brightest neighbour.
    static bool RedStroke(int p)=>(p>>16&255)>92&&(p>>16&255)>2*G(p)&&(p&255)<52;
    void FindRedRewards(List<Marker> found,int[] offsets,int left,int right,int top,int bottom,byte[] gray)
    {
        for(int y=top;y<bottom;y++){
            int end=y*W+right;
            for(int k=y*W+left;k<end;k++){
                if(!RedStroke(rgb[k+offsets[2*13+3]])||!RedStroke(rgb[k+offsets[8*13+3]])||
                   !RedStroke(rgb[k+offsets[9*13+6]])||RedStroke(rgb[k+offsets[6*13+8]]))continue;
                // A fire plume can form the left side and foot, but it has
                // no dark opening between the central bar and the right rim.
                if(G(rgb[k+offsets[6*13+8]])>75&&G(rgb[k+offsets[7*13+8]])>75)continue;
                int inside=0,outside=0,stem=0,foot=0,hole=0;
                for(int j=0;j<169;j++){
                    if(!RedStroke(rgb[k+offsets[j]]))continue;
                    int x=j%13,v=j/13;
                    if(x>=2&&x<=10&&v>=1&&v<=9){
                        inside++;
                        if(x<=5&&v<=7)stem++;
                        if(v>=8)foot++;
                        if(x>=7&&x<=8&&v>=3&&v<=7)hole++;
                    }else outside++;
                }
                if(inside<35||outside>12||foot<10||inside-outside*2-hole<31)continue;
                if(lighting!=null&&inside<45||scale<.93){
                    bool outline=false;
                    foreach(var s in Marks.Value)
                        if(s.Kind==Landmark.Unique&&PatchScore(gray,k,offsets,s.V)>.48){outline=true;break;}
                    if(!outline)continue;
                }
                // At small HUD scales a single pixel can span several samples
                // across the stem and fill the opening of the red icon.
                if(stem<17||hole>4){
                    if(scale>=.8||stem<14||hole>6||inside<45||outside>4)continue;
                    int blue=0;
                    for(int dy=-S(11);dy<=S(11);dy+=2)
                    for(int dx=-S(11);dx<=S(11);dx+=2){
                        int c=rgb[k+dy*W+dx],b=c&255;
                        if(b>120&&b>(c>>16&255)+35&&G(c)>90&&b>G(c)+12)blue++;
                    }
                    if(blue<2)continue;
                }
                found.Add(new(Landmark.Unique,new((int)Math.Round(k%W/scale),(int)Math.Round(y/scale)),
                    .73+Math.Clamp((inside-outside*2-hole)/260d,0,.265)));
            }
        }
    }
    // The perspective centre of the blast ellipse is below the cursor. Require a distributed arc,
    // rather than interpreting the colour of a monster or a fire effect as a placement verdict.
    internal DigFrame SurveyPreview(DigFrame frame,Point pointer)
    {
        var preview=PlacementRing(pointer);
        if(preview.Color!=Placement.Green||preview.Clipped)return frame;
        var markers=frame.Marks.ToList();
        List<Marker> crosses=[];
        FindPlayerCross(crosses,S(14),W-S(14),S(52),Math.Min(H-S(9),S(1051)));
        foreach(var cross in crosses){
            int index=markers.FindIndex(m=>m.Kind==Landmark.Player&&DigFrame.Distance(m.P,cross.P)<=4);
            if(index<0)markers.Add(cross);
            else if(markers[index].Confidence<cross.Confidence)markers[index]=cross;
        }
        return frame with{Marks=[..markers],Preview=preview,
            PreviewPointer=new((int)(pointer.X/scale),(int)(pointer.Y/scale))};
    }
    internal Ring PlacementRing(Point pointer)
    {
        if(pointer.X<0||pointer.Y<0||pointer.X>=W||pointer.Y>=H)return default;
        int highest=0;Ring result=default;
        for(int radius=300;radius<=600;radius+=10)
        for(int drop=35;drop<=95;drop+=15){
            double aspect=drop>=80?.88:.79;
            double horizontalShift=(pointer.X-W/2d)*.045;
            int green=0,red=0,greenSectors=0,redSectors=0;
            for(int n=0;n<56;n++){
                double theta=n*Math.PI/28;
                double dx=Math.Cos(theta)*scale,dy=Math.Sin(theta)*scale*aspect;
                for(int t=-12;t<=12;t++){
                    int x=pointer.X+(int)Math.Round((radius+t)*dx+horizontalShift),y=pointer.Y+(int)Math.Round((radius+t)*dy+drop*scale);
                    if((uint)x>=W||(uint)y>=H)continue;
                    int p=rgb[y*W+x],r=p>>16&255,g=G(p),b=p&255;
                    if(g>126&&g>r+39&&g>b+40){green++;greenSectors|=1<<(n/7);break;}
                    if(r>194&&g<92&&b<55&&r>g+128){red++;redSectors|=1<<(n/7);break;}
                }
            }
            int hits=Math.Max(green,red);
            if(hits<18||hits<=highest||System.Numerics.BitOperations.PopCount((uint)(green>red?greenSectors:redSectors))<4)continue;
            highest=hits;
            result=new(green>red?Placement.Green:Placement.Red,radius);
        }
        if(result.Color!=Placement.Unknown||pointer.Y<H*.51)return result;
        return ClippedGreenArc(pointer);
    }
    // A placement near the lower HUD may have only its upper arc on screen.
    // Require a thin, continuous curve on both sides of the pointer and at the
    // apex. This evidence is for the preview only, never for the charge count.
    Ring ClippedGreenArc(Point pointer)
    {
        int cx=pointer.X+(int)Math.Round((pointer.X-W/2d)*.045);
        int best=0,chosen=0;
        int tolerance=S(6),outside=S(11);
        bool Green(int x,int y){
            if((uint)y>=H)return false;
            int c=rgb[y*W+x],g=G(c);
            return g>125&&g>(c>>16&255)+24&&g>(c&255)+44;
        }
        // Reject ordinary terrain before searching over perspective offsets.
        int possible=0;
        for(int x=cx-S(160);x<=cx+S(160);x+=S(32)){
            if((uint)x>=W)continue;
            for(int y=Math.Max(0,pointer.Y-S(570));y<pointer.Y-S(60);y++){
                if(!Green(x,y))continue;
                possible++;break;
            }
        }
        if(possible<5)return default;
        Span<int> xs=stackalloc int[25],ys=stackalloc int[25];
        Span<int> scores=stackalloc int[31];
        for(int radius=300;radius<=600;radius+=10){
            int score=0;
            for(int n=0;n<25;n++)xs[n]=cx+(int)Math.Round((n-12)*.08*radius*scale);
            for(int aspect=79;aspect<=94;aspect+=5){
                for(int n=0;n<25;n++){
                    double t=(n-12)*.08;
                    ys[n]=pointer.Y-(int)Math.Round(Math.Sqrt(1-t*t)*radius*scale*aspect/100);
                }
                for(int drop=0;drop<=135;drop+=5){
                    int dy=(int)Math.Round(drop*scale);
                    if(pointer.Y+dy+radius*scale*aspect/100<H)continue;
                    for(int dx=-2*S(8);dx<=2*S(8);dx+=S(8)){
                        int matches=0,sectors=0;
                        for(int n=0;n<25;n++){
                            if(n==5&&(sectors&1)==0||n==15&&(sectors&4)==0)break;
                            int x=xs[n]+dx,y=ys[n]+dy;
                            if((uint)x>=W||Green(x,y-outside)||Green(x,y+outside))continue;
                            for(int j=y-tolerance;j<=y+tolerance;j++){
                                if(!Green(x,j))continue;
                                matches++;sectors|=1<<(n/5);break;
                            }
                        }
                        if(matches>=15&&(sectors&21)==21)score=Math.Max(score,matches);
                    }
                }
            }
            scores[(radius-300)/10]=score;
            if(score>best){best=score;chosen=radius;}
        }
        for(int i=0;i<scores.Length;i++)
            if(Math.Abs(300+i*10-chosen)>40&&scores[i]>=best-1)return default;
        return best>0?new Ring(Placement.Green,chosen,true):default;
    }
    // Normalize each glyph separately. Antialiasing can move the outside edge
    // of a curved stroke by a full pixel on the small game counter.
    static readonly int[][] Digits=[
        [14,27,17,17,17,17,17,27,14],[3,15,11,3,3,3,3,3,3],
        [14,27,3,3,6,12,24,31,31],[30,31,3,6,7,3,3,19,14],
        [3,7,15,11,19,31,31,3,2],[30,30,28,14,6,7,6,28,24],
        [7,12,24,30,27,17,17,27,14],[31,31,3,6,6,12,12,12,8],
        [14,27,17,27,14,27,17,27,14],[14,27,17,19,15,3,3,6,12]
    ];
    static readonly (int value,int[] rows)[] CounterGlyphs=[
        ..Digits.Select((rows,value)=>(value,rows)),
        (1,[7,31,23,7,7,7,7,7,7]),(1,[6,30,22,6,6,6,6,6,7]),(1,[1,31,1,1,1,1,1,1,1]),
        (4,[2,6,10,10,2,31,31,2,2]),
        (5,[14,30,24,14,3,3,3,2,12]),
        (8,[14,9,14,14,14,3,17,14,4]),(8,[14,26,26,26,14,19,19,19,30])
    ];
    static readonly (int value,int[] rows)[] SmallGlyphs=[
        ..CounterGlyphs,
        (5,[31,24,24,31,3,3,7,7,24]),
        (5,[14,31,24,15,7,7,7,7,8]),(8,[31,17,17,30,14,23,17,17,14])
    ];
    internal int? ReadCount(bool leftSlot=false)
    {
        // Require agreement across thresholds. No fallback to a map-specific
        // starting count: a bad read must never create a placement or undo.
        Span<int> votes=stackalloc int[61];
        votes.Clear();
        foreach(int threshold in new[]{88,112,154,177}){
            if(CounterAt(threshold,leftSlot) is int number)votes[number]++;
        }
        int? result=null;
        for(int n=0;n<votes.Length;n++){
            if(votes[n]<2)continue;
            if(result!=null)return null;
            result=n;
        }
        return result;
    }
    int? CounterAt(int threshold,bool leftSlot)
    {
        int x=W/2+S(leftSlot?220:327),y=H-S(141),left=x-S(18),right=x+S(19);
        if(right>=W)return null;
        bool Lit(int u,int v)=>G(rgb[v*W+u])>threshold;
        Span<int> sample=stackalloc int[9];
        int value=0,digits=0,start=-1,top=H,bottom=0;
        for(int u=left;u<=right;u++){
            bool lit=false;
            for(int v=y-S(9);v<y+S(9);v++)
                if(Lit(u,v)){lit=true;top=Math.Min(top,v);bottom=Math.Max(bottom,v);}
            if(lit){if(start<0)start=u;continue;}
            if(start<0)continue;
            int h=bottom-top+1,w=u-start;
            if(h<S(7)||h>S(14)||w<S(3)||w>S(10)||++digits>2)return null;
            sample.Clear();
            for(int j=0;j<9;j++)for(int i=0;i<5;i++)
                if(Lit(start+(2*i+1)*w/10,top+(2*j+1)*h/18))sample[j]|=16>>i;
            int best=46,second=46,which=-1;
            foreach(var (d,rows) in scale<.93?SmallGlyphs:CounterGlyphs){
                int cost=0;
                for(int j=0;j<9;j++)
                    cost+=System.Numerics.BitOperations.PopCount((uint)(sample[j]^rows[j]));
                if(cost<best){
                    if(d!=which)second=best;
                    best=cost;which=d;
                }else if(d!=which)second=Math.Min(second,cost);
            }
            if(best>13||second-best<2||digits==2&&value==0)return null;
            value=value*10+which;
            start=-1;top=H;bottom=0;
        }
        return digits>0&&start<0&&value<=60?value:null;
    }

    // The crown above a recipe denotes propagation. A pre-filled blue slot is different.
    internal int? InheritedSlot(Hit row)
    {
        int y=row.Box.Top;
        if(y<S(140)||y+S(35)>H)return null;
        // Long recipes wrap the name onto the following strip.
        if(row.Box.Left+S(494)<=W&&!TileEdge(56,y+S(19)))y-=S(40);
        var scores=new List<int>();
        for(int i=0;i<10;i++){
            int n=0;
            for(int j=y-S(5);j<y+S(2);j++)
            for(int x=S(56+i*40.5);x<S(91+i*40.5);x++){
                int p=rgb[j*W+x],r=p>>16&255;
                if(r>210&&G(p)>168&&r-(p&255)>45)n++;
            }
            scores.Add(n);
        }
        int peak=scores.Max();
        return peak>=18*scale*scale&&scores.Count(n=>n>=peak*.7)==1?scores.IndexOf(peak):null;
    }
}
