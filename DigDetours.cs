namespace Kisiler;

static partial class DigPlanner
{
    // The constraint is on individual centres, not on the wire joining them.
    // Ground pins exclude their own ellipse. An unwanted hit excludes every
    // centre whose measured blast could touch the marker.
    sealed class Detours
    {
        readonly (Point At,double Radius)[] zones;
        readonly Dictionary<(Point Start,Point End),Point[]?> routes=[];
        readonly double radius;
        readonly Expedition area;
        int budget=100000;
        internal Detours(Expedition e,Target[] goals,TargetMask avoid){
            area=e;
            radius=e.RadiusFactor;
            zones=[..e.Terrain.Select(f=>(f.At,f.ZoneRadius)),
                ..goals.Where((g,i)=>(avoid&(TargetMask.Bit(i)))!=0).Select(g=>(g.Mark.P,radius))];
        }
        internal bool Clear(Point p){
            foreach(var z in zones){
                double x=(p.X-z.At.X)/RadiusX,y=(p.Y-z.At.Y)/RadiusY;
                if(x*x+y*y<=z.Radius*z.Radius)return false;
            }
            return true;
        }

        // Null selects the normal interpolation, an empty array means no
        // permitted link. Cache geometry only. Rewards and order are always
        // replayed against the current beam state, including simultaneous hits.
        internal Point[]? Path(Point start,Point end,int count,double fraction){
            var key=(start,end);
            if(routes.TryGetValue(key,out var known))return known;
            if(routes.Count>=12000)routes.Clear();
            for(int i=1;i<=count;i++){
                Point p=new(start.X+(int)Math.Round((end.X-start.X)*fraction*i/count),
                            start.Y+(int)Math.Round((end.Y-start.Y)*fraction*i/count));
                if(!Clear(p))return routes[key]=Bend(start,end,count);
            }
            return routes[key]=null;
        }

        Point[] Bend(Point start,Point end,int min){
            double length=area.LinkDistance(start,end);
            if(length<.09)return [];
            double rx=ReachX*area.LinkFactor,ry=ReachY*area.LinkFactor;
            double ux=(end.X-start.X)/rx/length,uy=(end.Y-start.Y)/ry/length;
            Point Project(double along,double side)=>new(
                start.X+(int)Math.Round(rx*(ux*along-uy*side)),
                start.Y+(int)Math.Round(ry*(uy*along+ux*side)));
            // Try short arcs on both sides of a pin first. Retract the
            // landing inside the blast to leave enough slack for a turn.
            for(int n=min;n<=min+2;n++){
                Point[] trial=new Point[n];
                Point[]? best=null;
                double bestCost=double.PositiveInfinity;
                foreach(double inset in new[]{0d,.18,.32}){
                    double run=length-inset*radius/area.LinkFactor;
                    if(run<=0||run>n)continue;
                    double slack=Math.Sqrt(Math.Max(0,n*n-run*run));
                    for(int s=0;s<=36;s++){
                        double amplitude=(s%2==1?1:-1)*((s+1)/2)*.08;
                        if(Math.Abs(amplitude)>slack*.5+.01)continue;
                        double cost=.07*inset;
                        Point from=start;
                        for(int i=1;i<=n;i++){
                            Point at=Project(run*i/n,amplitude*Math.Sin(Math.PI*i/n));
                            double link=area.LinkDistance(from,at);
                            if(link is >1 or <.09||!Clear(at))break;
                            // A penalty close to an exclusion boundary keeps
                            // a rounding error from deciding between equal arcs.
                            foreach(var zone in zones)
                                cost+=Math.Max(0,zone.Radius+.15-Blast(at,zone.At))*.9;
                            cost+=link*link*.04+Math.Max(0,link-.965);
                            if(cost>=bestCost)break;
                            trial[i-1]=from=at;
                            if(i==n&&Blast(at,end)<=SafeHit*radius){
                                best=[..trial];bestCost=cost;
                            }
                        }
                    }
                }
                if(best!=null)return best;
                // Unlike a single arc this can switch sides between successive obstacles.
                if(zones.Length>1&&n is >=2 and <=12&&budget>0&&
                    Corridor(start,end,n,length,Project) is {} path)return path;
            }
            return [];
        }

        readonly record struct Node(Point P,int Back,double Cost);
        Point[]? Corridor(Point start,Point end,int n,double length,Func<double,double,Point> project){
            double span=radius/area.LinkFactor;
            if(length>n+.34*span)return null;
            var layers=new List<Node>[n+1];
            layers[0]=[new(start,-1,0)];
            for(int k=1;k<=n;k++){
                List<Node> layer=layers[k]=[];
                var prior=layers[k-1];
                double stride=length/n;
                for(int dx=-4;dx<=4;dx++){
                    double along=stride*k+dx*.09;
                    if(along>k+.02||length-along>n-k+.36*span||along<.01)continue;
                    for(int j=-12;j<=12;j++){
                        Point p=project(along,.09*j);
                        if(area.LinkDistance(start,p)>k||area.LinkDistance(p,end)>n-k+.36*span||!Clear(p)||
                            k==n&&Blast(p,end)>radius*SafeHit)continue;
                        int parent=-1;double best=double.PositiveInfinity;
                        for(int i=0;i<prior.Count;i++){
                            var prev=prior[i];
                            var dist=area.LinkDistance(prev.P,p);
                            if(dist is <.09 or >1)continue;
                            var cost=prev.Cost+.04*dist*dist+Math.Max(0,dist-.97);
                            if(cost<best){best=cost;parent=i;}
                        }
                        if(parent<0)continue;
                        foreach(var z in zones)best+=.8*Math.Max(0,z.Radius+.14-Blast(p,z.At));
                        if(area.NearEdge(p))best+=.028;
                        if(k==n)best+=.06*Blast(p,end);
                        layer.Add(new(p,parent,best));
                    }
                }
                budget-=225;
                if(layer.Count==0)return null;
            }
            int index=layers[n].IndexOf(layers[n].MinBy(a=>a.Cost));
            var path=new Point[n];
            for(int k=n;k>0;k--){
                var link=layers[k][index];path[k-1]=link.P;index=link.Back;
            }
            return path;
        }
    }

    // A tight triangle may fit inside one blast even if none of its three
    // pair midpoints cover the opposite vertex. Work in blast coordinates.
    static IEnumerable<Point> ClusterCentres(Target[] goals,double radius)
    {
        for(int i=0;i<goals.Length;i++){
            var a=goals[i].Mark.P;
            for(int j=i+1;j<goals.Length;j++){
                var b=goals[j].Mark.P;
                if(Blast(a,b)>2*SafeHit*radius)continue;
                for(int k=j+1;k<goals.Length;k++){
                    var c=goals[k].Mark.P;
                    if(Blast(a,c)>2*SafeHit*radius||Blast(b,c)>2*SafeHit*radius)continue;
                    static Point Mid(Point p,Point q)=>new((p.X+q.X)/2,(p.Y+q.Y)/2);
                    if(Math.Min(Blast(Mid(a,b),c),Math.Min(Blast(Mid(b,c),a),Blast(Mid(a,c),b)))<=SafeHit*radius)continue;
                    double x=(b.X-a.X)/RadiusX,y=(b.Y-a.Y)/RadiusY,u=(c.X-a.X)/RadiusX,v=(c.Y-a.Y)/RadiusY;
                    double det=2*(x*v-y*u);
                    if(Math.Abs(det)<1e-6)continue;
                    double m=x*x+y*y,t=u*u+v*v;
                    Point p=new(a.X+(int)Math.Round(RadiusX*(v*m-y*t)/det),
                                a.Y+(int)Math.Round(RadiusY*(x*t-u*m)/det));
                    if(Math.Max(Blast(a,p),Math.Max(Blast(b,p),Blast(c,p)))<=SafeHit*radius)yield return p;
                }
            }
        }
    }
}
