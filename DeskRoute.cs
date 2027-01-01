namespace Kisiler;

sealed record RouteRules(HashSet<int> Include,HashSet<int> Skip,bool More)
{
    internal bool Met(DigPlan plan)=>Include.All(plan.Included.Contains)&&!Skip.Any(plan.Included.Contains);
}

static partial class DigPlanner
{
    // Replay the geometry in order. The confirmed prefix is read-only.
    // A drag must obey both neighbours, budget and explicit stone choices.
    internal static DigPlan? Evaluate(Expedition e,Point[] future,HashSet<int> include,HashSet<int> skip,bool preferPrice=false)
    {
        if(!e.CanRoute||future.Length>e.Remaining)return null;
        var previous=e.Origin;
        foreach(var p in future){
            if(!e.CanPlace(p)||e.LinkDistance(previous,p) is <.09 or >1)return null;
            previous=p;
        }
        var map=e.Map!;
        if(e.TargetFields.Any(f=>e.Farm.Blocked(f)&&!e.Placed.Where((p,i)=>Blast(p,f.At)<=e.PlacedRadius[i]).Any()
            &&future.Any(p=>Blast(p,f.At)<=e.RadiusFactor)))return null;
        var stones=e.Stones;
        var hits=new Dictionary<int,int>();
        var extras=new HashSet<Marker>();
        List<DigStep> steps=[];
        int index=0;
        foreach(var p in e.Placed.Concat(future)){
            double radius=index<e.Placed.Count?e.PlacedRadius[index]:e.RadiusFactor;
            index++;
            List<int> ids=[];
            for(int i=0;i<stones.Length;i++){
                if(Blast(stones[i].P,p)>radius||!hits.TryAdd(i+1,index))continue;
                ids.Add(i+1);
            }
            var loot=e.RouteMarks.Concat(e.TargetFields.Select(f=>f.Pin)).Where(m=>(Weight(m.Kind)>0||m.Kind==Landmark.Field)
                &&Blast(m.P,p)<=radius&&extras.Add(m)).Select(m=>m.Kind).ToArray();
            if(index>e.Placed.Count)steps.Add(new(p,[..ids],loot));
        }
        if(!include.All(hits.ContainsKey)||skip.Any(hits.ContainsKey))return null;
        var picks=Enumerable.Range(1,stones.Length).Select(i=>e.Readings[i].Pick).ToArray();
        var route=new DigPlan([..steps],[..hits.Keys],0,0,Enumerable.Range(1,stones.Length).Select(id=>
            new DigDecision(id,hits.TryGetValue(id,out int n)?n:null,picks[id-1].Chaos,
                n==0?DigReason.OtherRoute:n<=e.Placed.Count?DigReason.Placed:DigReason.Coverage)
                {Row=picks[id-1].Row}).ToArray());
        Recommend(e,route,picks,preferPrice);
        foreach(var d in route.Decisions){
            var pick=picks[d.Id-1];
            route.Decisions[d.Id-1]=d with{Price=pick.Chaos,Row=pick.Row,Waves=pick.Waves,
                Suggested=e.Readings[d.Id].ClickedRow==null};
        }
        DescribeTransfers(e,picks,route.Steps,route.Decisions);
        return route with{Value=hits.Keys.Sum(id=>picks[id-1].Chaos??0),Waves=hits.Keys.Sum(id=>picks[id-1].Waves)};
    }
}
