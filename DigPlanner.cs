using System.Numerics;
namespace Kisiler;

// A bounded search in TAB coordinates. Scores are preferences, never additional exchange prices.
static partial class DigPlanner
{
    internal const double ReachX=79,ReachY=55,RadiusX=30,RadiusY=21;
    // Ordinary sites stay inline. Dense sites can also have hundreds of reward
    // pins, field notes and overlaps. Never wrap their IDs onto the first stone.
    readonly record struct TargetMask(UInt128 Low,BigInteger High)
    {
        public static implicit operator TargetMask(uint value)=>new(value,default);
        internal static TargetMask Bit(int i)=>i<128?new(UInt128.One<<i,default):new(0,BigInteger.One<<(i-128));
        internal static TargetMask First(int n)=>n<128?new((UInt128.One<<n)-1,default):
            new(UInt128.MaxValue,(BigInteger.One<<(n-128))-1);
        public static TargetMask operator |(TargetMask a,TargetMask b)=>
            new(a.Low|b.Low,b.High.IsZero?a.High:a.High|b.High);
        public static TargetMask operator &(TargetMask a,TargetMask b)=>
            new(a.Low&b.Low,a.High.IsZero||b.High.IsZero?default:a.High&b.High);
        public static TargetMask operator ~(TargetMask a)=>new(~a.Low,~a.High);
        internal static int PopCount(TargetMask a)=>(int)UInt128.PopCount(a.Low)+(int)BigInteger.PopCount(a.High);
        internal static int TrailingZeroCount(TargetMask a)=>a.Low!=0?(int)UInt128.TrailingZeroCount(a.Low):
            128+(int)BigInteger.TrailingZeroCount(a.High);
        internal TargetMask DropFirst()=>Low!=0?new(Low&(Low-1),High):new(0,High&(High-1));
    }
    static double Norm(Point a,Point b,double x,double y)=>Math.Sqrt(Math.Pow((a.X-b.X)/x,2)+Math.Pow((a.Y-b.Y)/y,2));
    internal static double Reach(Point a,Point b)=>Norm(a,b,ReachX,ReachY);
    internal static double Blast(Point a,Point b)=>Norm(a,b,RadiusX,RadiusY);
    sealed record Target(Marker Mark,int Id,double Benefit,ulong Buff);
    const double StopCost=.13,ChargeCost=.026;
    sealed record State(Point P,TargetMask Used,ulong Buffs,double Score,DigStep[] Steps,
        double Turns=0,double Extras=0,double Runes=0,RowSet? Rows=null)
    {
        // Keep promising early suppliers in the search. Only realised gains
        // count when choosing the winner, never this pruning allowance.
        internal double Rank=>Score+(Rows?.Potential??0);
    }
    [Flags]
    enum Transfer : ulong { None=0,Opulent=1,Bond=2,Power=4,Time=8,Death=16,Rebirth=32,Oath=64,Soul=128,Wisdom=256 }
    // Full inscription identity also matters for Atlas bonuses on unweighted runes.
    static class RuneIds {
        internal static readonly Dictionary<string,ulong> All=Build();
        static Dictionary<string,ulong> Build(){
            var ids=Enum.GetValues<Transfer>().ToDictionary(t=>t.ToString(),t=>(ulong)t);
            int next=9;
            foreach(var r in Vision.Combinations.SelectMany(x=>x.Runes.Split(' ',StringSplitOptions.RemoveEmptyEntries)).Distinct().Order(StringComparer.Ordinal))
                if(!ids.ContainsKey(r)&&next<64)ids[r]=1UL<<next++;
            return ids;
        }
    }
    static ulong Buff(string? rune)=>rune==null?0:RuneIds.All.GetValueOrDefault(rune);
    static int FieldWaves(RecipePick pick)=>Math.Clamp(pick.Waves,0,9);
    static double Weight(Landmark kind)=>kind switch{
        // Relative preferences only. The entrance can unlock a recipe.
        // An X is map-specific and does not imply an early chain buff.
        Landmark.Light=>.40,Landmark.Rare=>.41,Landmark.Special=>.36,Landmark.Currency=>.15,
        Landmark.Unique=>.19,Landmark.Waystone=>.09,Landmark.Mystery=>.1,
        _=>0
    };
    // Planned coordinates and row choices never depend on measured placement.
    // The measured trail is used only to report progress and missed targets.
    internal static (int Charge,Landmark Kind)[] CheckRewards(Expedition e,DigPlan route,double radius)
    {
        if(e.Placed.Count==0)return [];
        // Match distinct coordinates, not just the number of chest icons.
        // A later blast can recover an earlier miss, and undo can reveal it again.
        List<(int,Landmark)> missed=[];
        var rewards=e.RouteMarks.Where(m=>Weight(m.Kind)>0).Concat(e.TargetFields.Select(f=>f.Pin)).Distinct();
        foreach(var m in rewards){
            if(e.Placed.Where((p,i)=>Blast(p,m.P)<=e.PlacedRadius[i]).Any())continue;
            for(int i=0;i<Math.Min(e.Placed.Count,route.Steps.Length);i++){
                var step=route.Steps[i];
                if(!step.Extras.Contains(m.Kind)||Blast(step.Center,m.P)>radius)continue;
                missed.Add((i+1,m.Kind));break;
            }
        }
        return [..missed.OrderBy(m=>m.Item1)];
    }
    internal static DigPlan Progress(Expedition e,DigPlan route)
    {
        int count=e.Placed.Count;
        DigDecision Status(DigDecision d){
            if(d.Charge<=count){
                bool hit=e.Placed.Where((p,i)=>Blast(p,e.Stones[d.Id-1].P)<=e.PlacedRadius[i]).Any();
                return d with{Reason=hit?DigReason.Placed:DigReason.Check,Related=0,Difference=0};
            }
            return d.Reason==DigReason.Placed?d with{Reason=DigReason.Coverage}:d;
        }
        return route with{Steps=route.Steps[Math.Min(count,route.Steps.Length)..],
            Decisions=route.Decisions.Select(Status).ToArray()};
    }
    internal static DigPlan Build(Expedition e,RouteRules? rules=null)
    {
        if(e.Map==null||!e.CanRoute)return new([],[],0,0,[]);
        bool compare=rules?.More!=true&&!e.Map.Regular&&e.Stones.Length>=5&&e.Remaining>=2;
        List<Point[]>? finalists=compare?[]:null;
        var plan=RefineRoute(e,ChooseRoute(e,rules,finalists),rules);
        if(finalists==null)return FinishChain(e,plan,rules);
        if(e.Placed.Count==0&&e.Farm.AffectsGrand&&e.Farm.Mode!=FarmMode.Safe&&!e.Farm.AlwaysBlock){
            var reference=e.Snapshot();
            reference.Farm=FarmProfile.Default;
            reference.DisableTransfer=e.DisableTransfer;
            finalists.Add(ChooseRoute(reference,rules).Steps.Select(s=>s.Center).ToArray());
        }
        // Re-evaluate distinct coverage patterns with the actual profile,
        // then optimise the entire chain, including the links between hits.
        double score=rules?.Met(plan)==false?double.NegativeInfinity:RouteMerit(e,plan);
        var compared=new HashSet<string>();
        foreach(var path in finalists){
            if(!compared.Add(string.Join(";",path)))continue;
            if(path.Length==0||path.SequenceEqual(plan.Steps.Select(s=>s.Center)))continue;
            var candidate=Evaluate(e,path,rules?.Include??[],rules?.Skip??[]);
            if(candidate==null)continue;
            candidate=RefineRoute(e,candidate,rules);
            double merit=RouteMerit(e,candidate);
            if(merit>score+1e-6){score=merit;plan=candidate;}
        }
        return FinishChain(e,plan,rules);
    }
    // Compare remaining routes with identical scoring rules. First hits
    // include simultaneous field effects, but rune transfer starts on the next charge.
    static double RouteMerit(Expedition e,DigPlan plan)
    {
        var f=e.Farm;
        double total=new GrandRows(e).Replay(e,plan.Steps).Best.Delta-ChargeCost*plan.Steps.Length;
        double monsters=e.AreaMonsterWeight,chests=e.AreaChestWeight,flagWeight=monsters+(e.Map!.Regular?e.Bonuses.Flag(f):0);
        bool duplicated=e.AreaDuplicates;
        var fields=e.TargetFields.Where(t=>!f.Blocked(t)).ToHashSet();
        var marks=e.RouteMarks.Where(m=>Weight(m.Kind)>0).ToHashSet();
        // The confirmed trail supplies modifiers, never new rewards or
        // second opportunities to open a chest. Respect each measured radius.
        for(int k=0;k<e.Placed.Count;k++){
            bool Past(Point p)=>Blast(e.Placed[k],p)<=e.PlacedRadius[k];
            marks.RemoveWhere(m=>Past(m.P));
            foreach(var note in fields.Where(t=>Past(t.At)).ToArray()){
                fields.Remove(note);
                var impact=FieldImpact.Of(e,note);
                if(impact.Duplicate&&!duplicated){duplicated=true;monsters+=e.DuplicateGain;flagWeight+=e.DuplicateGain;}
                monsters+=impact.Waves;flagWeight+=impact.Flags;chests+=impact.Chests;
            }
        }
        int i=0;
        Point last=e.Origin,previous=last;
        foreach(var step in plan.Steps){
            total-=PlacementCost(e,last,step);
            if(i>0){
                double heading=(last.X-previous.X)*(step.Center.X-last.X)/(ReachX*ReachX)+
                    (last.Y-previous.Y)*(step.Center.Y-last.Y)/(ReachY*ReachY);
                total-=.23*Math.Max(0,.22-heading/Math.Max(.01,Reach(previous,last)*Reach(last,step.Center)));
            }
            previous=last;last=step.Center;
            i++;
            int flags=0;
            bool Hit(Point p)=>Blast(step.Center,p)<=e.RadiusFactor;
            foreach(var note in fields.Where(t=>Hit(t.At)).ToArray()){
                fields.Remove(note);
                total+=e.FieldValue(note);
                if(note.Kind==FieldKind.RunicFlag)flags++;
                var impact=FieldImpact.Of(e,note);
                if(impact.Radius)total+=.18*(e.Remaining-i)/Math.Max(1,e.Remaining);
                if(impact.Duplicate&&!duplicated){duplicated=true;monsters+=e.DuplicateGain;flagWeight+=e.DuplicateGain;}
                monsters+=impact.Waves;
                flagWeight+=impact.Flags;
                chests+=impact.Chests;
            }
            foreach(var id in step.Targets){
                var pick=e.Readings[id].Pick;
                total+=e.OfferValue(pick)-StopCost+FieldWaves(pick)*Math.Min(.3,monsters);
            }
            foreach(var mark in marks.Where(m=>Hit(m.P)).ToArray()){
                marks.Remove(mark);
                total+=e.TargetWeight(mark.Kind,Weight(mark.Kind));
                total-=.7*Math.Max(0,Blast(step.Center,mark.P)/e.RadiusFactor-SafeHit);
                if(FieldNote.Chest(mark.Kind))total+=Math.Min(.3,chests);
            }
            total+=flags*Math.Min(.3,flagWeight);
        }
        return total;
    }
    static double PlacementCost(Expedition e,Point last,DigStep step){
        double cost=step.Targets.Length+step.Extras.Length==0?
            (e.Farm.Mode==FarmMode.Grand&&e.Map?.Regular==false?.22:
             e.Farm.Mode is FarmMode.Balanced or FarmMode.Grand?.16:.09):0;
        if(e.NearEdge(step.Center))cost+=.028;
        cost+=Math.Max(0,e.LinkDistance(last,step.Center)-.965)*.65;
        foreach(int id in step.Targets)
            cost+=Math.Max(0,Blast(step.Center,e.Stones[id-1].P)/e.RadiusFactor-SafeHit)*2;
        return cost;
    }
    static DigPlan ChooseRoute(Expedition e,RouteRules? rules,List<Point[]>? finalists=null)
    {
        var picks=Enumerable.Range(1,e.Stones.Length).Select(i=>e.Readings[i].Pick).ToArray();
        return Search(e,picks,rules,finalists);
    }
    static void Recommend(Expedition e,DigPlan route,RecipePick[] picks,bool preferPrice)
    {
        new GrandRows(e,preferPrice).Replay(e,route.Steps).Best.Apply(picks);
    }
    // A wider search can return fewer stones when a promising branch is
    // pruned. Also compare exactly the original path with priced rows.
    internal static DigPlan Alternative(Expedition e,RouteRules rules,DigPlan primary)
    {
        var other=Build(e,rules with{More=true});
        if(e.Map?.Regular!=false||e.DisableTransfer||!rules.Met(primary))return other;
        var quoted=Evaluate(e,primary.Steps.Select(s=>s.Center).ToArray(),rules.Include,rules.Skip,true);
        if(quoted==null||quoted.Value<=primary.Value+1e-6)return other;
        return !rules.Met(other)||other.Included.Length<=primary.Included.Length&&other.Value<quoted.Value?quoted:other;
    }
    static DigPlan Search(Expedition e,RecipePick[] picks,RouteRules? rules,List<Point[]>? finalists)
    {
        List<Target> targets=[];
        for(int i=0;i<e.Stones.Length;i++){
            var pick=picks[i];
            // Prefer coverage on small sites. This bonus is never added to the quoted total.
            double benefit=e.OfferValue(pick)+(e.Map!.Regular?1:-StopCost);
            if(rules?.More==true)benefit+=1;
            if(rules?.Include.Contains(i+1)==true)benefit+=100000;
            targets.Add(new(e.Stones[i],i+1,benefit,e.DisableTransfer?0:Buff(pick.Rune)));
        }
        // A user-confirmed point can coincide with a chest or a stone. Keep
        // it separate so no quantity bonus changes a quoted recipe price.
        int firstField=targets.Count;
        foreach(var f in e.TargetFields)targets.Add(new(f.Pin,0,e.FieldValue(f),0));
        foreach(var m in e.RouteMarks.Where(m=>Weight(m.Kind)>0))targets.Add(new(m,0,e.TargetWeight(m.Kind,Weight(m.Kind)),0));
        var impacts=e.TargetFields.Select(t=>FieldImpact.Of(e,t)).ToArray();
        var baseMonsters=e.AreaMonsterWeight;
        var baseFlags=baseMonsters+(e.Map!.Regular?e.Bonuses.Flag(e.Farm):0);
        var baseChests=e.AreaChestWeight;
        var goals=targets.ToArray();
        var candidates=new HashSet<Point>(goals.Select(t=>t.Mark.P));
        foreach(var a in goals)foreach(var b in goals)
            if(a!=b&&Blast(a.Mark.P,b.Mark.P)<1.85*e.RadiusFactor)candidates.Add(new((a.Mark.X+b.Mark.X)/2,(a.Mark.Y+b.Mark.Y)/2));
        foreach(var p in ClusterCentres(goals,e.RadiusFactor)){
            candidates.Add(p);
            if(candidates.Count>=250)break;
        }
        var footprints=new Dictionary<Point,TargetMask>();
        TargetMask Coverage(Point p,double factor){
            bool standard=factor==e.RadiusFactor;
            if(standard&&footprints.TryGetValue(p,out var cached))return cached;
            TargetMask mask=0;
            for(int i=0;i<goals.Length;i++){
                Point at=goals[i].Mark.P;
                if(Math.Abs(p.Y-at.Y)<=RadiusY*factor&&Math.Abs(p.X-at.X)<=RadiusX*factor&&Blast(p,at)<=factor)
                    mask|=TargetMask.Bit(i);
            }
            if(standard&&footprints.Count<16384)footprints.Add(p,mask);
            return mask;
        }
        TargetMask used=0;
        for(int i=0;i<e.Placed.Count;i++)used|=Coverage(e.Placed[i],e.PlacedRadius[i]);
        TargetMask avoid=0;
        for(int i=0;i<e.TargetFields.Length;i++)
            if(e.Farm.Blocked(e.TargetFields[i]))avoid|=TargetMask.Bit(firstField+i);
        if(rules!=null)foreach(int id in rules.Skip)avoid|=TargetMask.Bit(id-1);
        avoid&=~used;
        var detours=e.Terrain.Length==0&&avoid==0?null:new Detours(e,goals,avoid);
        // Even when a centre is forbidden its blast may be legal from one side.
        // Give these edge candidates a share of the budget on crowded maps.
        var edges=new HashSet<Point>();
        if(detours!=null){
            for(int i=0;i<goals.Length;i++){
                var goal=goals[i].Mark;
                if(((avoid|used)&(TargetMask.Bit(i)))!=0||detours.Clear(goal.P))continue;
                for(int j=0;j<16;j++){
                    double a=j*Math.PI/8;
                    Point p=new(goal.X+(int)Math.Round(RadiusX*.86*e.RadiusFactor*Math.Cos(a)),
                                goal.Y+(int)Math.Round(RadiusY*.86*e.RadiusFactor*Math.Sin(a)));
                    if(detours.Clear(p))edges.Add(p);
                }
            }
        }
        var nodes=goals.Select(t=>t.Mark.P).Concat(edges.Take(64)).Concat(candidates)
            .Distinct().Where(p=>detours==null||detours.Clear(p)).Take(Math.Max(250,goals.Length+64))
            .Select(p=>(P:p,Mask:Coverage(p,e.RadiusFactor))).ToArray();
        ulong previousBuffs=0;
        for(int i=0;i<goals.Length;i++)
            if((used&(TargetMask.Bit(i)))!=0)previousBuffs|=goals[i].Buff;
        // Disabling transfer stops propagation. A recipe still has its own runes.
        var recipes=new GrandRows(e,rules?.More==true);
        var start=new State(e.Origin,used,previousBuffs,0,[],Rows:recipes.Start(previousBuffs));
        var best=start;
        var broadest=start;
        bool coverageMode=rules?.More==true;
        var stoneBits=TargetMask.First(e.Stones.Length);
        var fieldBits=TargetMask.First(firstField+e.TargetFields.Length)&~stoneBits;
        TargetMask requiredBits=0;
        if(rules!=null)foreach(var id in rules.Include)requiredBits|=TargetMask.Bit(id-1);
        int CountStones(State s)=>(int)TargetMask.PopCount(s.Used&stoneBits);
        var endings=new List<State>();
        // Keep the highest scoring tested route on each side of each decision.
        // These witnesses never influence pruning, ranking or placement order.
        var withStone=new State?[e.Stones.Length];
        var withoutStone=new State?[e.Stones.Length];
        void Compare(State candidate){
            // The optional comparison must be able to show more stones
            // even if a single expensive stop dominated the price beam.
            if(coverageMode&&(candidate.Used&requiredBits)==requiredBits){
                int n=CountStones(candidate),previous=CountStones(broadest);
                if(n>previous||n==previous&&candidate.Score>broadest.Score)broadest=candidate;
            }
            for(int i=0;i<withStone.Length;i++){
                var alternatives=(candidate.Used&(TargetMask.Bit(i)))!=0?withStone:withoutStone;
                if(alternatives[i] is not {} previous||candidate.Score>previous.Score)alternatives[i]=candidate;
            }
        }
        Compare(start);
        int limit=Math.Min(60,e.Remaining);
        // Walk the chain in reach units, then let the last blast cover the
        // remaining distance. Reserve half a pixel per axis for rounding.
        double stride=.98*e.LinkFactor;
        double rounding=Norm(Point.Empty,new Point(1,1),ReachX,ReachY)/2;
        double overhang=SafeHit*e.RadiusFactor*Math.Min(RadiusX/ReachX,RadiusY/ReachY)-rounding;
        List<State>[] layers=Enumerable.Range(0,limit+1).Select(_=>new List<State>()).ToArray();
        layers[0].Add(start);
        for(int layer=0;layer<limit;layer++){
            var sorted=layers[layer].OrderByDescending(s=>s.Rank).DistinctBy(s=>(s.P,s.Used,s.Rows?.Best.Active)).Take(120).ToArray();
            var beam=sorted.Take(48).ToList();
            if(finalists!=null&&beam.Count==48&&!e.DisableTransfer&&e.Farm.Mode is FarmMode.Grand or FarmMode.Balanced){
                // Preserve distinct supply paths even if the next payoff is several links away.
                var seen=beam.Select(s=>s.Rows!.Best.Active&511).ToHashSet();
                foreach(var candidate in sorted.Skip(48).Take(72)){
                    var mask=candidate.Rows!.Best.Active&511;
                    if(mask!=0&&seen.Add(mask))beam.Add(candidate);
                    if(beam.Count==53)break;
                }
            }
            if(beam.Count>=48){
                // Keep geographically different exits from high-value clusters.
                // This also applies to suffix replans, normal sites and More.
                static (int,int) Sector(Point p)=>(p.X/80,p.Y/56);
                var exits=beam.Select(s=>Sector(s.P)).ToHashSet();
                int cap=beam.Count+6;
                foreach(var candidate in sorted.Skip(48).Take(64)){
                    if(exits.Add(Sector(candidate.P)))beam.Add(candidate);
                    if(beam.Count>=cap)break;
                }
            }
            if(coverageMode&&beam.Count>=48){
                foreach(var s in layers[layer].OrderByDescending(CountStones).ThenByDescending(s=>s.Rank)
                    .DistinctBy(s=>s.Used&stoneBits).Take(5))
                    if(!beam.Contains(s))beam.Add(s);
            }
            if(finalists!=null)endings.AddRange(beam.Take(8));
            foreach(var state in beam){
                foreach(var node in nodes){
                    if((node.Mask&~state.Used)==0)continue;
                    double dist=Reach(state.P,node.P);
                    int count=Math.Max(1,(int)Math.Ceiling((dist-overhang)/stride));
                    if(layer+count>limit)continue;
                    double fraction=Math.Min(1,count*stride/Math.Max(.01,dist));
                    var alternate=detours?.Path(state.P,node.P,count,fraction);
                    if(alternate!=null){
                        if(alternate.Length==0||layer+alternate.Length>limit)continue;
                        count=alternate.Length;
                    }
                    var mask=state.Used;ulong buffs=state.Buffs;
                    var rows=state.Rows;
                    double score=state.Score-count*ChargeCost;
                    double turns=state.Turns,extrasScore=state.Extras,runes=state.Runes;
                    // Avoid retracing ground just to collect a low-value peripheral target.
                    if(layer>0){
                        var before=layer>1?state.Steps[^2].Center:e.Origin;
                        double forward=(state.P.X-before.X)*(node.P.X-state.P.X)/(ReachX*ReachX)
                            +(state.P.Y-before.Y)*(node.P.Y-state.P.Y)/(ReachY*ReachY);
                        double cosine=forward/Math.Max(.01,Reach(before,state.P)*dist);
                        double penalty=Math.Max(0,.22-cosine)*.23;
                        score-=penalty;turns+=penalty;
                    }
                    var pos=state.P;
                    List<DigStep> path=[];
                    for(int step=1;step<=count;step++){
                        var at=alternate!=null?alternate[step-1]:new Point(state.P.X+(int)Math.Round((node.P.X-state.P.X)*fraction*step/count),
                                         state.P.Y+(int)Math.Round((node.P.Y-state.P.Y)*fraction*step/count));
                        if(e.LinkDistance(pos,at) is >1 or <.09)break;
                        var added=Coverage(at,e.RadiusFactor)&~mask;mask|=added;
                        if((added&avoid)!=0)break;
                        List<int> ids=[]; List<Landmark> extras=[];
                        double monsters=baseMonsters,chests=baseChests,flags=baseFlags;
                        bool duplicated=e.AreaDuplicates;
                        int newFlags=0;
                        if(e.TargetFields.Length>0){
                            for(int i=0;i<e.TargetFields.Length;i++){
                                if((mask&(TargetMask.Bit(firstField+i)))==0)continue;
                                var f=e.TargetFields[i];
                                if(e.Farm.Blocked(f))continue;
                                var impact=impacts[i];
                                if(impact.Radius&&(added&(TargetMask.Bit(firstField+i)))!=0){
                                    // A confirmed derrick helps later charges. Do not assume
                                    // an exact radius until a placement circle is measured.
                                    double bonus=.18*(limit-layer-step)/Math.Max(1,limit);
                                    score+=bonus;extrasScore+=bonus;
                                }
                                if(f.Kind==FieldKind.RunicFlag&&(added&(TargetMask.Bit(firstField+i)))!=0)newFlags++;
                                if(impact.Duplicate&&!duplicated){duplicated=true;monsters+=e.DuplicateGain;flags+=e.DuplicateGain;}
                                monsters+=impact.Waves;
                                flags+=impact.Flags;
                                chests+=impact.Chests;
                            }
                            double flagGain=newFlags*Math.Min(.30,flags);
                            score+=flagGain;extrasScore+=flagGain;
                        }
                        while(added!=0){
                            int j=TargetMask.TrailingZeroCount(added);
                            added=added.DropFirst();var t=goals[j];
                            if(t.Id>0){
                                ids.Add(t.Id);
                                double gain=Math.Min(.30,monsters)*FieldWaves(picks[t.Id-1]);
                                score+=gain;extrasScore+=gain;
                                // Prefer a comfortable hit over grazing two stones
                                // at the estimated rim just to save a spare charge.
                                if(e.Map.Regular)score-=Math.Max(0,Blast(at,t.Mark.P)/e.RadiusFactor-.72)*.7;
                            }else{
                                extras.Add(t.Mark.Kind);extrasScore+=t.Benefit;
                                if(FieldNote.Chest(t.Mark.Kind)){double gain=Math.Min(.30,chests);score+=gain;extrasScore+=gain;}
                            }
                            score+=t.Benefit;
                        }
                        if(rows!=null&&(ids.Count!=0||e.Map.Regular&&newFlags>0&&e.Farm.Seeds)){
                            var nextRows=recipes.Append(rows,ids,Math.Min(.30,monsters),newFlags);
                            score+=nextRows.Best.Delta-rows.Best.Delta;
                            runes=nextRows.Best.TransferGain;
                            extrasScore+=nextRows.Best.FieldDelta-rows.Best.FieldDelta;
                            buffs=nextRows.Possible;
                            rows=nextRows;
                        }
                        var link=new DigStep(at,ids.ToArray(),extras.ToArray());
                        if(!e.Map.Regular)score-=PlacementCost(e,pos,link);
                        else if(e.NearEdge(at))score-=.028;
                        path.Add(link);pos=at;
                    }
                    if(path.Count!=count||(mask&node.Mask&~state.Used)==0)continue;
                    var next=new State(pos,mask,buffs,score,[..state.Steps,..path],turns,extrasScore,runes,rows);
                    Compare(next);
                    // A cheap feeder may pay off at a subsequent stone. Keep
                    // it in the bounded search without crediting hypothetical loot.
                    if(score<=state.Score&&buffs==state.Buffs&&
                        (e.TargetFields.Length==0||((mask&~state.Used)&fieldBits)==0))continue;
                    if(next.Score>best.Score)best=next;
                    var queue=layers[layer+count];queue.Add(next);
                    if(queue.Count>1600)layers[layer+count]=queue.OrderByDescending(s=>s.Rank).DistinctBy(s=>(s.P,s.Used,s.Rows?.Best.Active)).Take(120).ToList();
                }
            }
            layers[layer].Clear();
        }
        if(finalists!=null){
            endings.AddRange(layers[limit].OrderByDescending(s=>s.Score).Take(28));
            foreach(var candidate in withStone.Concat(withoutStone).OfType<State>()
                .Where(s=>s.Used!=best.Used&&s.Score>=best.Score-2)
                .OrderByDescending(s=>s.Score).DistinctBy(s=>s.Used).Take(6))
                finalists.Add(candidate.Steps.Select(s=>s.Center).ToArray());
            // Coverage masks lose the order in which early suppliers are triggered.
            static string Order(State s)=>string.Join("/",s.Steps.Where(x=>x.Targets.Length!=0)
                .Select(x=>string.Join(",",x.Targets)));
            string first=Order(best);
            foreach(var candidate in endings.Where(x=>x.Score>=best.Score-2).OrderByDescending(x=>x.Score)
                .DistinctBy(Order).Where(x=>Order(x)!=first).Take(3))
                finalists.Add(candidate.Steps.Select(s=>s.Center).ToArray());
        }
        if(coverageMode&&CountStones(broadest)>CountStones(best))best=broadest;
        best.Rows?.Best.Apply(picks);
        // Never take a flagged risk just to fill an otherwise empty link.
        var avoidExtra=avoid;
        for(int i=0;i<e.TargetFields.Length;i++)
            if((e.TargetFields[i].Risks&e.Farm.Risks)!=0)avoidExtra|=TargetMask.Bit(firstField+i);
        var nudged=RefineLinks(e,goals,picks,best.Steps,used,best.Used,avoidExtra&~best.Used,Coverage);
        if(nudged!=0)recipes.Replay(e,best.Steps).Best.Apply(picks);
        best=best with{Used=best.Used|nudged};
        int[] included=e.Placed.SelectMany((p,i)=>Enumerable.Range(1,e.Stones.Length).Where(id=>Blast(p,e.Stones[id-1].P)<=e.PlacedRadius[i]))
            .Concat(best.Steps.SelectMany(step=>step.Targets)).Distinct().ToArray();
        var chosen=included.Select(i=>picks[i-1]).ToArray();
        var decisions=Enumerable.Range(1,e.Stones.Length).Select(id=>((nudged&(TargetMask.Bit(id-1)))!=0?
            new DigDecision(id,e.Placed.Count+1+Array.FindIndex(best.Steps,s=>s.Targets.Contains(id)),picks[id-1].Chaos,DigReason.OnWay):
            Explain(e,id,picks,best,included.Contains(id)?withoutStone[id-1]:withStone[id-1])) with{
                Row=picks[id-1].Row,Waves=picks[id-1].Waves,Suggested=e.Readings[id].ClickedRow==null}).ToArray();
        DescribeTransfers(e,picks,best.Steps,decisions);
        return new(best.Steps,included,chosen.Sum(p=>p.Chaos??0),chosen.Sum(p=>p.Waves),decisions);
    }

    // Replay automatic and edited plans identically. Freeze the active
    // runes until all targets of a charge have been evaluated.
    static void DescribeTransfers(Expedition e,RecipePick[] picks,DigStep[] steps,DigDecision[] decisions)
    {
        if(e.DisableTransfer)return;
        ulong active=0;
        foreach(var d in decisions)
            if(d.Reason==DigReason.Placed)active|=Buff(picks[d.Id-1].Rune);
        var local=picks.Select(WaveRunes.Local).ToArray();
        for(int i=0;i<steps.Length;i++){
            ulong next=active;
            foreach(int id in steps[i].Targets){
                var pick=picks[id-1];
                ulong bit=Buff(pick.Rune);
                int fed=0;
                if((next&bit)==0&&bit!=0){
                    for(int later=i+1;later<steps.Length;later++)
                        foreach(int t in steps[later].Targets)
                            fed+=local[t-1].Length==0?picks[t-1].Waves:local[t-1].Count(mask=>(mask&bit)==0);
                }
                next|=bit;
                decisions[id-1]=decisions[id-1] with{
                    Supplies=fed>0?pick.Rune:null,SupplyWaves=fed,
                    BoostedWaves=WaveRunes.Added(pick,active)};
            }
            active=next;
        }
    }

    // Bend empty links without changing any previous first hit.
    static TargetMask RefineLinks(Expedition e,Target[] goals,RecipePick[] picks,DigStep[] steps,
        TargetMask placed,TargetMask planned,TargetMask avoid,Func<Point,double,TargetMask> coverage)
    {
        double radius=e.RadiusFactor;
        TargetMask added=0,before=placed;
        bool Link(Point a,Point b)=>e.LinkDistance(a,b) is >=.09 and <=1;
        // On a taut straight segment, moving the neighbouring empty link
        // halfway as well can keep both hops in range. Never move a hit.
        Point? Bend(int index,Point? outer,Point p)
        {
            var step=steps[index];
            if(Link(step.Center,p))return step.Center;
            if(outer is not Point end||step.Targets.Length!=0||step.Extras.Length!=0)return null;
            var mid=new Point((end.X+p.X)/2,(end.Y+p.Y)/2);
            if(!e.CanPlace(mid)||Blast(mid,step.Center)>1||!Link(end,mid)||!Link(mid,p)||
                (coverage(mid,radius)&~before)!=0)return null;
            return mid;
        }
        for(int i=0;i<steps.Length;i++){
            var current=steps[i];
            var required=coverage(current.Center,radius)&~before;
            if(current.Targets.Length==0){
                var prev=i==0?e.Origin:steps[i-1].Center;
                Point chosen=current.Center,chosenPrev=prev,chosenNext=default;
                TargetMask gain=0;
                double high=0;
                for(int j=0;j<goals.Length;j++){
                    var goal=goals[j];
                    if(((planned|added)&(TargetMask.Bit(j)))!=0||Blast(current.Center,goal.Mark.P)>2.55*radius||
                        (goal.Id==0&&required!=0)||(goal.Id!=0&&e.ExtraStone(picks[goal.Id-1])<=0))continue;
                    // Sample inside the blast, retaining a margin for manual placement.
                    int ry=(int)(RadiusY*radius*SafeHit),rx=(int)(RadiusX*radius*SafeHit);
                    for(int y=-ry;y<=ry;y+=2)for(int x=-rx;x<=rx;x+=2){
                        Point p=new(goal.Mark.X+x,goal.Mark.Y+y);
                        if(!e.CanPlace(p)||Blast(p,goal.Mark.P)>.9*radius||Blast(p,current.Center)>1.3)continue;
                        Point? left=i==0?(Link(prev,p)?prev:null):Bend(i-1,i==1?e.Origin:steps[i-2].Center,p);
                        if(left==null)continue;
                        Point? right=i+1==steps.Length?p:Bend(i+1,i+2<steps.Length?steps[i+2].Center:null,p);
                        if(right==null)continue;
                        var mask=coverage(p,radius)&~before;
                        if((mask&planned)!=required||(mask&avoid)!=0)continue;
                        var extra=mask&~planned;
                        double score=0;
                        for(int k=0;k<goals.Length;k++){
                            if((mask&(TargetMask.Bit(k)))==0)continue;
                            var t=goals[k];
                            var edge=Blast(p,t.Mark.P)/radius;
                            if((required&(TargetMask.Bit(k)))!=0){
                                if(edge>Math.Max(.9,Blast(current.Center,t.Mark.P)/radius)){score=-1;break;}
                                continue;
                            }
                            if(edge>.9||t.Id>0&&e.ExtraStone(picks[t.Id-1])<=0){score=-1;break;}
                            score+=t.Id==0?t.Benefit:1+e.ExtraStone(picks[t.Id-1]);
                            score-=.024*edge;
                        }
                        score-=.012*Blast(p,current.Center);
                        score-=.012*Blast(left.Value,prev);
                        if(i+1<steps.Length)score-=.012*Blast(right.Value,steps[i+1].Center);
                        if(score<=high)continue;
                        chosen=p;chosenPrev=left.Value;chosenNext=right.Value;gain=extra;high=score;
                    }
                }
                if(gain!=0){
                    if(i>0)steps[i-1]=steps[i-1] with{Center=chosenPrev};
                    if(i+1<steps.Length)steps[i+1]=steps[i+1] with{Center=chosenNext};
                    var hits=goals.Where((_,j)=>(gain&(TargetMask.Bit(j)))!=0).ToArray();
                    steps[i]=new(chosen,hits.Where(t=>t.Id>0).Select(t=>t.Id).ToArray(),
                        [..current.Extras,..hits.Where(t=>t.Id==0).Select(t=>t.Mark.Kind)]);
                    added|=gain;
                    required|=gain;
                }
            }
            before|=required;
        }
        return added;
    }

    // Compare actual routes, not a straight line from the nearest charge.
    // Already placed charges are common to the two routes and cancel out.
    static DigDecision Explain(Expedition e,int id,RecipePick[] picks,State best,State? alternative)
    {
        var stone=e.Stones[id-1].P;
        var pick=picks[id-1];
        for(int i=0;i<e.Placed.Count;i++)
            if(Blast(e.Placed[i],stone)<=e.PlacedRadius[i])return new(id,i+1,pick?.Chaos,DigReason.Placed);
        int step=Array.FindIndex(best.Steps,s=>s.Targets.Contains(id));
        int? charge=step<0?null:e.Placed.Count+step+1;
        DigDecision Why(DigReason reason,int related=0,double difference=0)=>new(id,charge,pick?.Chaos,reason,related,difference);
        if(step>=0){
            var at=best.Steps[step];
            if(at.Targets.Length>1)return Why(DigReason.Shared,at.Targets.First(t=>t!=id));
            if(e.Map!.Regular)return Why(DigReason.Coverage);
            if(pick!.Utility<=StopCost&&at.Extras.Length>0)return Why(DigReason.OnWay);
        }
        if(alternative==null){
            // Conservative lower bound, not a promise that the terrain is reachable.
            double radius=e.RadiusFactor*Math.Max(RadiusX/ReachX,RadiusY/ReachY);
            int minimum=(int)Math.Ceiling((Reach(e.Origin,stone)-radius)/e.LinkFactor);
            return minimum>e.Remaining?Why(DigReason.OutOfReach,minimum):Why(DigReason.NoMatch);
        }
        if(e.Map!.Regular)return Why(DigReason.OtherRoute);
        if(Math.Abs(best.Score-alternative.Score)<1e-8)return Why(DigReason.Tie);
        // A marginal stop can be pruned before the rest of its route is explored.
        // Do not present the difference to such a short prefix as lost currency.
        if(step<0&&pick?.Chaos==null)return Why(DigReason.Unpriced);
        if(step<0&&pick is {Utility:<=StopCost})return Why(DigReason.LowReturn,pick.Waves);
        int stops=0,waves=0,unknown=0,other=0;
        double reward=0,highest=0;
        var otherPicks=picks;
        if(alternative.Rows!=null){
            otherPicks=(RecipePick[])picks.Clone();
            alternative.Rows.Best.Apply(otherPicks);
        }
        for(int i=0;i<e.Stones.Length;i++){
            var flag=TargetMask.Bit(i);
            bool here=(best.Used&flag)!=0,there=(alternative.Used&flag)!=0;
            if(here==there&&(!here||picks[i].Row==otherPicks[i].Row))continue;
            if(here){
                stops--;
                if(picks[i].Chaos is double price){
                    reward+=price;
                    waves-=picks[i].Waves;
                    if(!there&&price>highest&&i+1!=id){highest=price;other=i+1;}
                }else unknown--;
            }
            if(there){
                stops++;
                if(otherPicks[i].Chaos is double price){
                    reward-=price;
                    waves+=otherPicks[i].Waves;
                }else unknown++;
            }
        }
        var terms=new (DigReason Why,double Gain)[]{
            (DigReason.Value,reward*e.Farm.PriceWeight),(DigReason.Waves,waves*e.Farm.WaveCost),
            (DigReason.Unpriced,unknown*RecipePick.UnknownCost),(DigReason.Stops,stops*StopCost),
            (DigReason.Charges,(alternative.Steps.Length-best.Steps.Length)*ChargeCost),
            (DigReason.Turns,alternative.Turns-best.Turns),(DigReason.Extras,best.Extras-alternative.Extras),
            (DigReason.Runes,best.Runes-alternative.Runes)
        };
        var reason=terms.MaxBy(t=>t.Gain).Why;
        return reason switch{
            DigReason.Value=>Why(reason,other,reward),
            DigReason.Waves=>Why(reason,waves),
            DigReason.Charges=>Why(reason,alternative.Steps.Length-best.Steps.Length),
            DigReason.Stops=>Why(reason,stops),
            _=>Why(reason)
        };
    }
}
