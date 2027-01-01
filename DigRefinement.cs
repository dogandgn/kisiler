namespace Kisiler;

static partial class DigPlanner
{
    // One layer per unplaced charge. Keep a predecessor for each reachable
    // centre, so changing a long, taut chain does not require a legal first drag.
    readonly record struct LinkChoice(Point Center,int Previous,TargetMask Added,int Filled,double Score);
    const double SafeHit=.90;

    internal static DigPlan FinishChain(Expedition e,DigPlan plan,RouteRules? rules)
    {
        var ordered=Reorder(e,plan,rules);
        if(ordered.Steps.All(s=>s.Targets.Length+s.Extras.Length>0)||rules?.Met(ordered)==false)return ordered;
        // Run the wider search once, after comparing orders. Keep first hits,
        // existing recipes, reach margins and the confirmed prefix intact.
        var candidate=RefineRoute(e,ordered,rules,wide:true);
        if(ReferenceEquals(candidate,ordered))return ordered;
        var before=Report(e,ordered);
        var after=Report(e,candidate);
        if(after.Links.Count>=before.Links.Count||after.Powered<before.Powered||
           after.OpulentWaves<before.OpulentWaves||after.Boosted<before.Boosted||
           after.LateStones<before.LateStones||after.Risks>before.Risks||after.Edges.Count>before.Edges.Count||
           after.Tight.Count>before.Tight.Count||!before.Runes.IsSubsetOf(after.Runes))return ordered;
        return candidate;
    }

    internal static DigPlan RefineRoute(Expedition e,DigPlan plan,RouteRules? rules,bool wide=false)
    {
        if(plan.Steps.Length==0||e.Map==null||!e.CanRoute)return plan;
        Marker[] marks=[..e.Stones,..e.TargetFields.Select(f=>f.Pin),..e.RouteMarks.Where(m=>Weight(m.Kind)>0)];
        var radius=e.RadiusFactor;
        var values=new double[marks.Length];
        TargetMask forbidden=0,placed=0,planned=0,linkOnly=0;
        var first=new TargetMask[plan.Steps.Length];
        var outer=new double[marks.Length];
        for(int j=0;j<marks.Length;j++){
            var bit=TargetMask.Bit(j);
            var p=marks[j].P;
            for(int k=0;k<e.Placed.Count;k++){
                if(Blast(p,e.Placed[k])<=e.PlacedRadius[k]){placed|=bit;break;}
            }
            if((placed&bit)!=0)continue;
            for(int k=0;k<first.Length;k++){
                var edge=Blast(p,plan.Steps[k].Center)/radius;
                if(edge>1)continue;
                first[k]|=bit;
                planned|=bit;
                // An existing marginal hit may be pulled in, never pushed out.
                outer[j]=Math.Max(SafeHit,edge);
                break;
            }
            if((planned&bit)!=0)continue;
            if(j<e.Stones.Length){
                var pick=e.Readings[j+1].Pick;
                var utility=e.ExtraStone(pick);
                if(rules?.Skip.Contains(j+1)==true)forbidden|=bit;
                else if(utility>0)values[j]=1+utility;
                // A low quote can pay for itself through a rune or Atlas
                // effect on a required bridge. Recheck its net gain below.
                else if(e.Farm.Mode is FarmMode.Balanced or FarmMode.Grand&&
                    pick.Chaos is >0&&pick.Waves>0&&
                    (e.Farm.Traction||!e.DisableTransfer&&Buff(pick.Rune)!=0)){
                    linkOnly|=bit;
                    values[j]=.05;
                }else forbidden|=bit;
            }else if(j<e.Stones.Length+e.TargetFields.Length){
                var field=e.TargetFields[j-e.Stones.Length];
                if(e.Farm.Blocked(field)||(e.Farm.Risks&field.Risks)!=0)forbidden|=bit;
                else values[j]=e.FieldValue(field);
            }else values[j]=e.TargetWeight(marks[j].Kind,Weight(marks[j].Kind));
        }

        bool marginal=plan.Steps.Any(s=>e.NearEdge(s.Center))||outer.Any(r=>r>SafeHit)||plan.Steps.Where((s,i)=>
            e.LinkDistance(i==0?e.Origin:plan.Steps[i-1].Center,s.Center)>.965).Any();
        if(!values.Any(v=>v>0)&&!marginal)return plan;
        double Benefit(TargetMask mask){
            double sum=0;
            while(mask!=0){
                int j=(int)TargetMask.TrailingZeroCount(mask);
                sum+=values[j];mask=mask.DropFirst();
            }
            return sum;
        }
        var layers=new LinkChoice[first.Length+1][];
        layers[0]=[new(e.Origin,-1,0,0,0)];
        TargetMask seen=placed;
        for(int i=0;i<first.Length;i++){
            var center=plan.Steps[i].Center;
            var previous=i==0?e.Origin:plan.Steps[i-1].Center;
            double maxLink=Math.Max(.98,e.LinkDistance(previous,center));
            double rx=ReachX*e.LinkFactor,ry=ReachY*e.LinkFactor;
            var prior=layers[i];
            var required=first[i];
            // A retained target bounds the search to its blast ellipse.
            // Empty links have more freedom to curve towards nearby rewards.
            var anchor=required==0?center:marks[(int)TargetMask.TrailingZeroCount(required)].P;
            double span=(required==0?2.4:1)*radius;
            int stride=Math.Max(2,(int)Math.Round(2*radius));
            int nx=(int)(RadiusX*span/stride),ny=(int)(RadiusY*span/stride);
            bool bridge=wide&&required==0;
            int[] near=Enumerable.Range(0,marks.Length).Where(j=>(seen&(TargetMask.Bit(j)))==0&&
                (bridge||Blast(anchor,marks[j].P)<=span+radius+.001)).ToArray();
            List<LinkChoice> options=new(256);
            void TryCenter(Point p,bool rewardOnly=false){
                if(!e.CanPlace(p)||e.LinkDistance(e.Origin,p)>i+1.000001)return;
                TargetMask extra=0,hits=0;
                double move=Blast(p,center)/radius;
                double cost=.006*move*move+(e.NearEdge(p)?.028:0);
                foreach(var j in near){
                    var bit=TargetMask.Bit(j);
                    var edge=Blast(p,marks[j].P)/radius;
                    if(edge>1)continue;
                    if((forbidden&bit)!=0)return;
                    if((planned&bit)!=0){
                        if((required&bit)==0||edge>outer[j])return;
                        hits|=bit;
                    }else{
                        if(edge>SafeHit||required!=0&&(linkOnly&bit)!=0)return;
                        if(values[j]>0)extra|=bit;
                    }
                    cost+=.45*Math.Pow(Math.Max(0,edge-.68),2)+2*Math.Max(0,edge-SafeHit);
                }
                if(hits!=required||rewardOnly&&extra==0)return;
                int best=-1,filled=-1;
                double score=double.NegativeInfinity,gain=Benefit(extra);
                for(int k=0;k<prior.Length;k++){
                    ref readonly var left=ref prior[k];
                    double x=(p.X-left.Center.X)/rx,y=(p.Y-left.Center.Y)/ry;
                    double d=x*x+y*y;
                    if(d>maxLink*maxLink||d<.09*.09)continue;
                    var fresh=extra&~left.Added;
                    int count=left.Filled+(required==0&&fresh!=0?1:0);
                    if(count<filled)continue;
                    double tight=Math.Max(0,d-.86);
                    var merit=left.Score+(fresh==extra?gain:Benefit(fresh))-cost-.8*tight*tight;
                    if(count==filled&&merit<=score)continue;
                    best=k;filled=count;score=merit;
                }
                if(best>=0)options.Add(new(p,best,prior[best].Added|extra,filled,score));
            }
            TryCenter(center);
            if(bridge){
                // A long measured throw can put a reward outside the local
                // grid. Sample first around the reward, then join it to any
                // reachable predecessor. The next layers validate the exit.
                int next=Array.FindIndex(first,i+1,m=>m!=0);
                Point end=next<0?default:marks[(int)TargetMask.TrailingZeroCount(first[next])].P;
                double slack=radius*Math.Max(RadiusX/ReachX,RadiusY/ReachY)/e.LinkFactor;
                var candidates=near.Where(j=>values[j]>0&&
                    e.LinkDistance(e.Origin,marks[j].P)<=i+1+slack&&
                    (next<0||e.LinkDistance(marks[j].P,end)<=next-i+2*slack))
                    .OrderBy(j=>Blast(center,marks[j].P)).Take(12);
                foreach(int j in candidates){
                    var goal=marks[j].P;
                    for(int y=-4;y<=4;y++)for(int x=-4;x<=4;x++){
                        if(x*x+y*y>16)continue;
                        Point p=new(goal.X+(int)Math.Round(x*RadiusX*radius*.22),
                                    goal.Y+(int)Math.Round(y*RadiusY*radius*.22));
                        if(Blast(center,p)>span)TryCenter(p,true);
                    }
                }
            }
            for(int y=-ny;y<=ny;y++)for(int x=-nx;x<=nx;x++){
                var p=new Point(anchor.X+x*stride,anchor.Y+y*stride);
                if(p==center||Blast(p,anchor)>span)continue;
                // Keep the empty bridge grid sparse, but sample densely
                // anywhere a new marker could actually be collected.
                TryCenter(p,required==0&&(Math.Abs(x)>3||Math.Abs(y)>3)&&(x%3!=0||y%2!=0));
            }
            if(options.Count==0)return plan;
            layers[i+1]=options.ToArray();
            seen|=required;
        }
        var last=layers[^1];
        int winner=0;
        for(int i=1;i<last.Length;i++)
            if(last[i].Filled>last[winner].Filled||
                last[i].Filled==last[winner].Filled&&last[i].Score>last[winner].Score)winner=i;
        var added=last[winner].Added;
        if(added==0&&!marginal)return plan;
        var path=new Point[first.Length];
        for(int i=path.Length-1;i>=0;i--){
            var link=layers[i+1][winner];path[i]=link.Center;winner=link.Previous;
        }
        // Replay exactly as for a manual edit, including already placed radii,
        // user exclusions, recipe recommendations and simultaneous rune transfers.
        var result=Evaluate(e,path,rules?.Include??[],rules?.Skip??[],rules?.More==true);
        if(result==null||result.Value<plan.Value)return plan;
        if((wide||(added&linkOnly)!=0)&&RouteMerit(e,result)<RouteMerit(e,plan))return plan;
        foreach(var old in plan.Decisions){
            var updated=result.Decisions[old.Id-1];
            if(old.Charge!=null&&(updated.Charge!=old.Charge||updated.Row!=old.Row))return plan;
            result.Decisions[old.Id-1]=old.Charge==null&&updated.Charge!=null?
                updated with{Reason=DigReason.OnWay}:
                updated with{Reason=old.Reason,Difference=old.Difference,Related=old.Related};
        }
        return result;
    }
}
