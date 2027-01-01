namespace Kisiler;

static partial class DigPlanner
{
    // Search a second space: reorder first-hit stops and rebuild the links
    // between them. The confirmed trail never enters this permutation.
    internal static DigPlan Reorder(Expedition e,DigPlan initial,RouteRules? rules=null){
        if(initial.Steps.Length<2||rules?.Met(initial)==false)return initial;
        Point[] stops=[..initial.Steps.Where(s=>s.Targets.Length+s.Extras.Length>0).Select(s=>s.Center)];
        if(stops.Length==0)return initial;
        var best=initial;
        var merit=RouteMerit(e,initial);
        var marks=e.Stones.Concat(e.RouteMarks.Where(m=>Weight(m.Kind)>0)).Concat(e.TargetFields.Select(f=>f.Pin))
            .Where(m=>!e.Placed.Where((p,i)=>Blast(p,m.P)<=e.PlacedRadius[i]).Any()).Distinct().ToArray();
        double radius=e.RadiusFactor;
        // Protect the first blast on each reward, including marks that share a coordinate.
        var bounds=marks.Select(m=>{
            var step=initial.Steps.FirstOrDefault(s=>Blast(m.P,s.Center)<=radius);
            return (m,limit:step==null?0:Math.Max(radius*SafeHit,Blast(step.Center,m.P)));
        }).ToArray();
        var protection=Report(e,initial);
        var original=initial.Steps.Select(s=>s.Center).ToArray();
        int max=initial.Steps.Length,tries=0;
        // Exhaust short chains. On longer ones split the search between local
        // edits and fresh paths starting at different reachable stops.
        int limitOfOrders=stops.Length<=6?720:Math.Clamp(24*stops.Length,192,480);
        var visited=new HashSet<string>();
        void Try(Point[] order){
            if(tries>=limitOfOrders)return;
            var path=new List<Point>(max);
            Point last=e.Origin;
            foreach(var target in order){
                var dist=e.LinkDistance(last,target);
                int n=(int)Math.Ceiling(dist);
                if(path.Count+n>max||dist<.09)return;
                for(int i=1;i<=n;i++){
                    Point at=new(last.X+(int)Math.Round((target.X-last.X)*(double)i/n),
                                 last.Y+(int)Math.Round((target.Y-last.Y)*(double)i/n));
                    if(!e.CanPlace(at))return;
                    path.Add(at);
                }
                last=target;
            }
            if(path.SequenceEqual(original)||!visited.Add(string.Join(";",path)))return;
            foreach(var (mark,limit) in bounds){
                int ix=path.FindIndex(p=>Blast(mark.P,p)<=radius);
                if(ix<0){if(limit>0)return;continue;}
                if(Blast(mark.P,path[ix])>(limit>0?limit:radius*SafeHit))return;
            }
            tries++;
            var option=Evaluate(e,[..path],rules?.Include??[],rules?.Skip??[],rules?.More==true);
            if(option==null||option.Value+1e-7<initial.Value||option.Waves<initial.Waves||
                !initial.Included.All(option.Included.Contains))return;
            var info=Report(e,option);
            if(info.Powered<protection.Powered||info.OpulentWaves<protection.OpulentWaves||
                info.Boosted<protection.Boosted||info.LateStones<protection.LateStones||
                info.Risks>protection.Risks||info.Links.Count>protection.Links.Count||
                info.Tight.Count>protection.Tight.Count||info.Edges.Count>protection.Edges.Count||
                !protection.Runes.IsSubsetOf(info.Runes))return;
            double score=RouteMerit(e,option);
            if(score>merit+1e-6){merit=score;best=option;}
        }
        Try(stops);
        // Long reversals and single-stop insertions can change both entry
        // and exit. Vary span before start to avoid favouring the first turn.
        for(int span=1;span<stops.Length&&tries<limitOfOrders/2;span++){
            for(int i=0;i+span<stops.Length&&tries<limitOfOrders/2;i++){
                int j=i+span;
                var reversed=(Point[])stops.Clone();Array.Reverse(reversed,i,span+1);Try(reversed);
                if(span==1)continue;
                var moved=stops.ToList();moved.RemoveAt(i);moved.Insert(j,stops[i]);Try([..moved]);
                moved=[..stops];moved.RemoveAt(j);moved.Insert(i,stops[j]);Try([..moved]);
                if(span>2){
                    var swapped=(Point[])stops.Clone();
                    (swapped[i],swapped[j])=(swapped[j],swapped[i]);Try(swapped);
                }
            }
        }
        ExploreOrders(e.Origin,stops,max,Try,()=>tries,limitOfOrders,e.LinkFactor);
        if(ReferenceEquals(best,initial))return best;
        var adjusted=RefineRoute(e,best,rules);
        if(ReferenceEquals(adjusted,best))return best;
        var check=Report(e,adjusted);
        return check.Powered>=protection.Powered&&check.OpulentWaves>=protection.OpulentWaves&&
            check.Boosted>=protection.Boosted&&check.LateStones>=protection.LateStones&&
            check.Risks<=protection.Risks&&check.Links.Count<=protection.Links.Count&&
            check.Edges.Count<=protection.Edges.Count&&check.Tight.Count<=protection.Tight.Count&&
            protection.Runes.IsSubsetOf(check.Runes)&&RouteMerit(e,adjusted)>=merit?adjusted:best;
    }

    // A destination always costs at least one charge. Its cheapest incoming
    // edge from any stop (even an already visited one) is a safe lower bound.
    // Give each feasible first stop a share of both the node and replay budget.
    internal static void ExploreOrders(Point origin,Point[] stops,int max,Action<Point[]> visit,
        Func<int> replays,int limit,double range=1){
        int n=stops.Length;
        if(n==0||n>max)return;
        var hops=new int[n+1,n];
        var nearest=new int[n+1][];
        var minimum=Enumerable.Repeat(max+1,n).ToArray();
        for(int i=0;i<=n;i++){
            Point from=i==n?origin:stops[i];
            for(int j=0;j<n;j++){
                double distance=Reach(from,stops[j])/range;
                hops[i,j]=distance<.09?max+1:(int)Math.Ceiling(distance);
                minimum[j]=Math.Min(minimum[j],hops[i,j]);
            }
            nearest[i]=Enumerable.Range(0,n).OrderBy(j=>hops[i,j]).ThenBy(j=>Reach(from,stops[j])).ToArray();
        }
        var path=new Point[n];
        var used=new bool[n];
        int lower=minimum.Sum();
        int[] starts=nearest[n].Where(j=>hops[n,j]+lower-minimum[j]<=max).ToArray();
        int nodes=0,cap=0;
        void Visit(int depth,int last,int spent,int bound){
            if(--nodes<0||replays()>=cap)return;
            if(depth==n){visit(path);return;}
            foreach(int j in nearest[last]){
                if(nodes<=0||replays()>=cap)break;
                if(used[j]||spent+hops[last,j]+bound-minimum[j]>max)continue;
                used[j]=true;path[depth]=stops[j];
                Visit(depth+1,j,spent+hops[last,j],bound-minimum[j]);
                used[j]=false;
            }
        }
        for(int i=0;i<starts.Length;i++){
            int j=starts[i],left=starts.Length-i;
            cap=n<=6?limit:Math.Min(limit,replays()+(limit-replays()+left-1)/left);
            nodes=n<=6?4096:Math.Max(512,32768/starts.Length);
            used[j]=true;path[0]=stops[j];
            Visit(1,j,hops[n,j],lower-minimum[j]);
            used[j]=false;
        }
    }
}
