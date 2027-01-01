namespace Kisiler;

// A and B identify map positions. Neither letter implies a particular HUD slot.
sealed record SitePair(Point A,Point B,int Selected)
{
    internal Point Start=>Selected==0?A:B;
    internal Point Other=>Selected==0?B:A;
    internal string Letter=>Selected==0?"A":"B";
    internal bool Matches(SitePair next,Point delta)=>
        DigFrame.Distance(Point.Add(Start,(Size)delta),next.Start)<=5&&
        DigFrame.Distance(Point.Add(Other,(Size)delta),next.Other)<=5;
    internal SitePair Move(Point d)=>this with{A=Point.Add(A,(Size)d),B=Point.Add(B,(Size)d)};
    internal double Margin(Point p)=>DigPlanner.Reach(Other,p)-DigPlanner.Reach(Start,p);
}

sealed partial record DigFrame
{
    internal int? LeftCount {get;init;}
    internal SitePair? Site {get;init;}
    internal bool NeedsChoice=>Site==null&&Marks.Count(m=>m.Kind==Landmark.Detonator)==2;
    internal bool AmbiguousSplit=>Triggers() is [var a,var b]&&Straddles(new(a,b,0));
    bool Straddles(SitePair pair)=>Marks.Any(m=>m.Kind==Landmark.Remnant&&Math.Abs(pair.Margin(m.P))<.25);
    internal Point[] Triggers(){
        var points=Of(Landmark.Detonator).Select(m=>m.P).OrderBy(p=>p.Y).ToArray();
        if(points.Length==2&&points[1].Y-points[0].Y<16&&points[0].X>points[1].X)
            Array.Reverse(points);
        return points;
    }
    internal DigFrame SelectSite(Point cursor)
    {
        var triggers=Triggers();
        if(triggers.Length!=2){
            // A second counter with a clipped trigger is not one larger encounter.
            return LeftCount is >=0 and <=9&&Remaining is >=0 and <=9?this with{Remaining=null}:this;
        }
        var pair=new SitePair(triggers[0],triggers[1],0);
        var hit=Marks.Where(m=>m.Kind is Landmark.Detonator or Landmark.Remnant)
            .MinBy(m=>Distance(m.P,cursor))!;
        if(Distance(cursor,hit.P)>65||Math.Abs(pair.Margin(hit.P))<.25||Straddles(pair))return this;
        return Local(pair with{Selected=pair.Margin(hit.P)>0?0:1},null);
    }
    internal DigFrame ForTracking(DigFrame reference,int? expected)
    {
        var triggers=Triggers();
        if(reference.Site==null&&triggers.Length<2&&LeftCount==null)return this;
        if(triggers.Length==2){
            var pair=new SitePair(triggers[0],triggers[1],0);
            foreach(var site in new[]{pair,pair with{Selected=1}}){
                if(reference.Site is {} old){
                    var delta=Point.Subtract(site.Start,(Size)old.Start);
                    if(old.Matches(site,delta))return Local(site,expected);
                }else{
                    var local=Local(site,expected);
                    if(reference.OffsetTo(local) is Point d&&
                       Distance(Point.Add(reference.Of(Landmark.Detonator).Single().P,(Size)d),site.Start)<=5)return local;
                }
            }
        }else if(reference.Site is {} prior&&reference.OffsetTo(this) is Point shift){
            // The other encounter may be outside TAB after a pan or under the book.
            return Local(prior.Move(shift),expected);
        }
        return this with{Marks=[],Remaining=null};
    }
    DigFrame Local(SitePair site,int? expected)
    {
        var local=Marks.Where(m=>m.Kind==Landmark.Player||site.Margin(m.P)>.25).ToArray();
        int here=local.Count(m=>m.Kind==Landmark.Bomb);
        int there=Marks.Count(m=>m.Kind==Landmark.Bomb&&site.Margin(m.P)<-.25);
        int? count=null;
        if(Remaining is int right&&LeftCount is int left&&right is >=0 and <=9&&left is >=0 and <=9){
            if(left==right)count=right;
            else if(right+here==left+there)count=right;
            else if(left+here==right+there)count=left;
            else if(expected==left||expected==right)count=expected;
        }
        // Never sum counters or infer a placement from one HUD number. Track()
        // also requires a continuous chain of newly visible local charges.
        return this with{Site=site,Marks=local,Remaining=count,LeftCount=null,
            Boundaries=Boundaries.Where(p=>site.Margin(p)>.25).ToArray(),Cut=CutSide.None};
    }
}
