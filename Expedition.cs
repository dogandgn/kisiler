using System.Text.Json.Serialization;
namespace Kisiler;

sealed record RecipePick(Hit Hit,int Row,string Name,int Waves,string? Rune,double? Chaos)
{
    internal double DivineRate {get;init;}
    internal const double WaveCost=.074,UnknownCost=.35;
    // A missing recipe is not evidence of a zero-wave encounter.
    internal double Utility=>Chaos is {} price ? price-WaveCost*(Waves>0?Waves:4) : -UnknownCost;
    internal RecipePick Reprice(Book book)
    {
        double? value=null;
        if(Hit.Quantity is >0 and int count && Hit.Variants==null && book.Chaos>0 &&
           book.Items.TryGetValue(Hit.Key,out var quote) && quote.Value>0){
            double total=quote.Value*book.Chaos*count;
            if(double.IsFinite(total))value=total;
        }
        return this with{Chaos=value,DivineRate=book.Chaos};
    }
    internal static bool Readable(RecipePick[] picks)=>
        picks.Any(p=>!string.IsNullOrWhiteSpace(p.Name)&&p.Hit.Quantity>0);
    internal static RecipePick[] Read(Vision vision,Hit[] hits,Book book)
    {
        return hits.Where(h=>h.Recipe).OrderBy(h=>h.Box.Top).Select((h,i)=>{
            book.Items.TryGetValue(h.Key,out var q);
            string name=q?.Name??h.Reward?.Title??"";
            var recipes=Vision.Combinations.Where(r=>r.Name.Equals(name,StringComparison.OrdinalIgnoreCase)&&r.Quantity==h.Quantity).ToArray();
            string[] symbols=recipes.Length==1?recipes[0].Runes.Split(' '):[];
            int? slot=vision.InheritedSlot(h);
            string? rune=slot is int index&&index<symbols.Length?symbols[index]:null;
            return new RecipePick(h,i+1,name,Math.Max(0,symbols.Length-1),rune,null).Reprice(book);
        }).ToArray();
    }
}

sealed record DigReading(int Id,RecipePick[] Options)
{
    // A price update or a screen translation does not change the book.
    // A reroll can change a different row or just the inherited rune.
    internal bool Matches(RecipePick[] options)=>Options.Length==options.Length&&
        Options.Zip(options).All(p=>p.First.Row==p.Second.Row&&p.First.Name==p.Second.Name&&
            p.First.Hit.Quantity==p.Second.Hit.Quantity&&p.First.Waves==p.Second.Waves&&p.First.Rune==p.Second.Rune);
    internal RecipePick Best=>Options.OrderByDescending(p=>p.Chaos.HasValue).ThenByDescending(p=>p.Utility).First();
    internal int? ClickedRow;
    internal int? PlacedRow;
    internal bool TwinConfirmed;
    internal RecipePick Pick=>Options.FirstOrDefault(p=>p.Row==(ClickedRow??PlacedRow))??Best;
}

sealed record DigStep(Point Center,int[] Targets,Landmark[] Extras);
enum DigReason { Placed,Shared,OnWay,Unpriced,OutOfReach,NoMatch,LowReturn,Value,Waves,Charges,Turns,Extras,Runes,Stops,Tie,Coverage,OtherRoute,Check }
sealed record DigDecision(int Id,int? Charge,double? Price,DigReason Reason,int Related=0,double Difference=0)
{
    [JsonInclude] internal int Row {get;init;}
    [JsonInclude] internal int Waves {get;init;}
    [JsonInclude] internal bool Suggested {get;init;}
    [JsonInclude] internal string? Supplies {get;init;}
    [JsonInclude] internal int BoostedWaves {get;init;}
    [JsonInclude] internal int SupplyWaves {get;init;}
}
sealed record DigPlan(DigStep[] Steps,int[] Included,double Value,int Waves,DigDecision[] Decisions);

sealed class Expedition
{
    internal DigFrame? Partial {get;private set;}
    internal DigFrame? Draft {get;private set;}
    internal DigFrame? Map {get;private set;}
    internal Marker[] Stones=[];
    FieldNote[] fields=[];
    internal FieldNote[] TargetFields {get;private set;}=[];
    internal FieldNote[] Terrain {get;private set;}=[];
    internal FieldNote[] Fields {
        get=>fields;
        set{
            fields=value;
            Terrain=value.Where(f=>f.Terrain).ToArray();
            TargetFields=Terrain.Length==0?fields:fields.Where(f=>!f.Terrain).ToArray();
        }
    }
    internal bool IsGround(Marker marker)=>marker.Kind==Landmark.Field&&Terrain.Any(f=>f.At==marker.P);
    internal Lazy<GroundEdges?>? Edges;
    internal bool NearEdge(Point point)=>Edges?.Value?.Near(point)==true;
    internal bool CanPlace(Point point){
        foreach(var zone in Terrain)
            if(DigPlanner.Blast(point,zone.At)<=zone.ZoneRadius)return false;
        return true;
    }
    // Direct observations are final per-unit averages, not base drops.
    // Never multiply them by quantity, rarity or simulated rune weights.
    internal double OfferValue(RecipePick p)=>Farm.Value(p,Map!.Regular)+
        (double)Bonuses.WaveValue*Farm.PriceWeight*Math.Max(0,p.Waves);
    internal double FieldValue(FieldNote f)=>Farm.Blocked(f)?0:
        Farm.Field(f,Map!.Regular)+(f.Kind==FieldKind.RunicFlag?(double)Bonuses.FlagValue*Farm.PriceWeight:0)
        -(f.Kind==FieldKind.Other?.2*Math.Min(3,System.Numerics.BitOperations.PopCount((uint)(Farm.Risks&f.Risks))):0);
    internal double ExtraStone(RecipePick pick)=>Farm.Mode==FarmMode.Safe?0:
        Farm.RefinementValue(pick)+(double)Bonuses.WaveValue*Farm.PriceWeight*Math.Max(0,pick.Waves);
    internal double TargetWeight(Landmark kind,double normal){
        double value=Bonuses.Estimate(kind);
        return value>0?value*Farm.PriceWeight:Farm.Mark(kind,normal);
    }
    // The Atlas option cannot be inferred from a highlighted book slot.
    internal SiteBonuses Bonuses=new();
    internal IEnumerable<Marker> RouteMarks {
        get {
            if(Map==null)return [];
            var verified=Fields.Where(f=>f.Confirmed.HasValue).ToArray();
            if(verified.Length==0)return Map.Marks;
            return Map.Marks.Where(m=>m.Kind is Landmark.Detonator or Landmark.Remnant or Landmark.Player or Landmark.Bomb||!verified.Any(f=>f.At==m.P))
                .Concat(verified.Select(f=>new Marker(f.Confirmed!.Value,f.At)));
        }
    }
    internal bool AreaDuplicates;
    internal double AreaChestWeight=>Farm.BiomeWeight(Map!.Regular,true)+Bonuses.Chest(Farm);
    double CopyWeight=>Farm.Mode is FarmMode.Experience or FarmMode.Grand?.24:.16;
    // A confirmed area/pin can describe the same copy as the tablet.
    // Use the higher floor and only add the portion not already credited.
    internal double AreaCopies=>Math.Max(AreaDuplicates&&Map?.Regular==false?1:0,Bonuses.Twins(Farm));
    internal double DuplicateGain=>CopyWeight*Math.Max(0,1-AreaCopies);
    internal double AreaMonsterWeight=>Farm.BiomeWeight(Map!.Regular,false)+Bonuses.Monster(Farm)+AreaCopies*CopyWeight;
    internal FarmProfile Farm=FarmProfile.Default;
    internal bool? LocalTransferOff;
    internal bool DisableTransfer {
        get=>LocalTransferOff??Farm.Transfer==Propagation.Nothing;
        set=>LocalTransferOff=value;
    }
    internal string PendingField="";
    internal readonly Dictionary<int,DigReading> Readings=[];
    // The chosen itinerary is indexed from charge #1. Tracking only advances
    // the displayed cursor. Never reconstruct an undone point from the trail.
    internal DigPlan? FixedRoute {get;private set;}
    internal double PlannedRadius {get;private set;}=1;
    internal (int Charge,Landmark Kind)[] MissedExtras {get;private set;}=[];
    DigPlan? remainingRoute;
    internal DigPlan? Plan {
        get=>remainingRoute;
        set{
            remainingRoute=FixedRoute=value;
            PlannedRadius=RadiusFactor;
            MissedExtras=[];
            if(value==null||Placed.Count==0)return;
            // A manual replan may begin in the middle of a run.
            var prefix=Placed.Select((p,i)=>new DigStep(p,
                value.Decisions.Where(d=>d.Charge==i+1).Select(d=>d.Id).ToArray(),[]));
            FixedRoute=value with{Steps=[..prefix,..value.Steps]};
        }
    }
    internal bool CheckNext=>Plan is {Steps.Length:>0} p&&LinkDistance(Origin,p.Steps[0].Center) is <.09 or >1;
    internal void FollowRoute(DigPlan full,double? savedRadius=null)
    {
        if(savedRadius!=null)PlannedRadius=savedRadius.Value;
        FixedRoute=full;
        remainingRoute=DigPlanner.Progress(this,full);
        MissedExtras=DigPlanner.CheckRewards(this,full,PlannedRadius);
    }
    internal string CoverageWarning()
    {
        if(Plan==null)return "";
        var checks=Plan.Decisions.Where(d=>d.Reason==DigReason.Check).OrderBy(d=>d.Charge)
            .Select(d=>$"#{d.Charge} R{d.Id}").Concat(MissedExtras.Select(m=>$"#{m.Charge} {DigOverlay.Label(m.Kind)}")).ToArray();
        if(checks.Length==0){
            if(Plan.Steps.FirstOrDefault() is not {} next||RadiusFactor>=PlannedRadius)return "";
            var outside=next.Targets.Where(id=>DigPlanner.Blast(next.Center,Stones[id-1].P)>RadiusFactor&&
                Readings[id].PlacedRow==null).Select(id=>"R"+id).ToArray();
            return outside.Length==0?"":(Ui.English?"Check green area  ":"Yeşil alanı kontrol et  ")+
                $"#{Placed.Count+1} "+string.Join(" + ",outside);
        }
        return (Ui.English?"Check coverage  ":"Kapsamı kontrol et  ")+string.Join(" · ",checks.Take(2))+
            (checks.Length>2?$"  +{checks.Length-2}":"");
    }
    void RefreshRoutePrices()
    {
        if(FixedRoute is not {} route)return;
        var decisions=route.Decisions.Select(d=>d with{
            Price=Readings.GetValueOrDefault(d.Id)?.Options.FirstOrDefault(p=>p.Row==d.Row)?.Chaos
        }).ToArray();
        FollowRoute(route with{Decisions=decisions,Value=decisions.Where(d=>d.Charge!=null).Sum(d=>d.Price??0)});
    }
    internal int Remaining,Initial;
    internal Point Origin;
    internal Point Offset;
    internal Placement Placement;
    // The green ring measures coverage only. A confirmed hop instead gives
    // a lower bound on throw distance. Neither is a multiplier on the other.
    internal double ObservedRadius=1;
    double pendingRadius;
    internal double RadiusFactor {
        get=>Bonuses.ExplosiveRadius>0?1+Bonuses.ExplosiveRadius/100d:ObservedRadius;
        set=>ObservedRadius=value;
    }
    internal double ObservedRange {get;private set;}=1;
    internal double InitialRange {get;private set;}=1;
    internal double InitialRadius {get;private set;}=1;
    internal void SetSurvey(double range,double radius){
        InitialRange=range;
        InitialRadius=radius;
        CalibrateLinks();
    }
    internal double LinkFactor=>Bonuses.PlacementRange>0?1+Bonuses.PlacementRange/100d:ObservedRange;
    internal double LinkDistance(Point a,Point b)=>DigPlanner.Reach(a,b)/LinkFactor;
    internal void CalibrateLinks(){
        ObservedRange=InitialRange;
        if(Map==null||Placed.Count==0||Proposed.Count==0)return;
        var from=Map.Of(Landmark.Detonator).Single().P;
        for(int i=0;i<Placed.Count;i++){
            // Exclude pre-existing, unordered F9 icons. Leave room for a
            // few TAB pixels of jitter instead of growing on every replan.
            if(Proposed.ContainsKey(i)){
                var span=DigPlanner.Reach(from,Placed[i]);
                if(span is >1.05 and <=2.05)ObservedRange=Math.Max(ObservedRange,Math.Min(2,span-.04));
            }
            from=Placed[i];
        }
    }
    internal readonly List<double> PlacedRadius=[];
    internal int? LastRead;
    internal bool Refreshed,RewardChanged;
    internal readonly List<Point> Placed=[];
    // Keys are zero-based confirmed steps. A map first seen mid-run has no
    // predictions for its existing trail. Never manufacture these from a replan.
    internal readonly Dictionary<int,Point> Proposed=[];
    internal Expedition Snapshot()
    {
        var clone=new Expedition{Origin=Origin,Map=Map,Initial=Initial,Remaining=Remaining,Stones=Stones,
            ObservedRadius=ObservedRadius,ObservedRange=ObservedRange,InitialRange=InitialRange,InitialRadius=InitialRadius};
        clone.Placed.AddRange(Placed);
        foreach(var pair in Proposed)clone.Proposed.Add(pair.Key,pair.Value);
        clone.Fields=Fields;clone.Edges=Edges;
        clone.Farm=Farm;clone.Bonuses=Bonuses;clone.AreaDuplicates=AreaDuplicates;
        clone.LocalTransferOff=LocalTransferOff;
        clone.PlacedRadius.AddRange(PlacedRadius);
        foreach(var (id,r) in Readings)clone.Readings[id]=r with{};
        return clone;
    }
    internal bool Complete=>Map!=null&&Stones.Length>0&&!MissingIds.Any();
    // A pending refresh is a proposal, not a missing book. A plan always
    // uses committed readings, even if a replacement still needs approval.
    internal bool CanRoute=>Complete&&Draft==null&&Partial==null;
    internal IEnumerable<int> MissingIds=>Enumerable.Range(1,Stones.Length).Where(id=>!Readings.ContainsKey(id));
    internal void Reprice(Book book)
    {
        if(PendingBook is {} pending)PendingBook=pending with{Options=pending.Options.Select(p=>p.Reprice(book)).ToArray()};
        foreach(var id in Readings.Keys.ToArray()){
            var current=Readings[id];
            Readings[id]=current with {Options=current.Options.Select(p=>p.Reprice(book)).ToArray()};
        }
        RefreshRoutePrices();
    }
    internal void Review(DigFrame map,DigFrame? earlier=null)
    {
        earlier??=Draft??Partial;
        Dismiss();
        if(!map.Surveyable)return;
        if(map.NeedsChoice){Partial=map;return;}
        // An approved map can legitimately move out of frame during tracking.
        // New sessions still require an unclipped view before routing.
        var offset=Map?.OffsetTo(map);
        bool known=offset!=null;
        // A clipped second trigger and a hidden HUD slot can look exactly like
        // one larger event. A rescan must not destroy the partner's books.
        if(Map?.Site is {} pair&&map.Site==null&&offset is Point pan){
            Partial=map.ForTracking(Map,Remaining) with{Site=pair.Move(pan),Remaining=null};
            return;
        }
        if(earlier?.Remaining==map.Remaining)map=map.Merge(earlier);
        if(offset is Point shift){
            map=map.Merge(Map);
            // A bomb or the player can completely obscure a numbered stone.
            // Keep the approved coordinates, even when an icon changes kind.
            var fixedMarks=Stones.Append(Map!.Of(Landmark.Detonator).Single())
                .Select(m=>m with{P=Point.Add(m.P,(Size)shift)}).ToArray();
            var rest=map.Marks.Where(m=>m.Kind!=Landmark.Detonator&&
                (m.Kind!=Landmark.Remnant||fixedMarks.All(s=>s.Kind!=Landmark.Remnant||DigFrame.Distance(m.P,s.P)>6)));
            map=map with{Marks=[..fixedMarks,..rest],Regular=Map.Regular};
        }
        if(!map.CanReview(known)||map.Edges!=CutSide.None&&!known){
            Partial=map;return;
        }
        Draft=map;
    }
    internal void Dismiss(){Draft=null;Partial=null;}
    internal static Marker[] Number(DigFrame frame)
    {
        var p=frame.Of(Landmark.Detonator).Single().P;
        var unsorted=frame.Of(Landmark.Remnant).ToList();
        List<Marker> order=[];
        while(unsorted.Count>0){
            var m=unsorted.MinBy(t=>DigFrame.Distance(p,t.P))!;
            order.Add(m);unsorted.Remove(m);p=m.P;
        }
        return order.ToArray();
    }
    internal Marker[] ReviewOrder(DigFrame frame)
    {
        var order=Number(frame);
        if(Map?.OffsetTo(frame) is not Point d)return order;
        // Preserve R numbers when rounding moves a nearest-neighbour tie or
        // a new stone is discovered. Preview and acceptance use the same order.
        var remaining=order.ToList();
        var prior=new List<Marker>();
        foreach(var stone in Stones){
            var p=Point.Add(stone.P,(Size)d);
            var match=remaining.FirstOrDefault(m=>DigFrame.Distance(m.P,p)<5);
            if(match==null)return [];
            prior.Add(match);remaining.Remove(match);
        }
        return [..prior,..remaining];
    }
    internal bool Accept()
    {
        if(Draft is not {} frame)return false;
        var previous=Map?.OffsetTo(frame);
        if(!frame.CanReview(previous!=null))return false;
        var order=ReviewOrder(frame);
        if(order.Length==0)return false;
        if(previous!=null&&Remaining!=frame.Remaining&&!Track(frame)){
            Draft=null;
            return false;
        }
        var old=Stones;var readings=Readings.ToArray();
        Stones=order;
        if(previous==null)ForgetBook();
        else if(PendingBook!=null)PendingBook=PendingBook with{Id=0};
        Readings.Clear();
        if(previous is Point d){
            foreach(var (id,read) in readings){
                var p=Point.Add(old[id-1].P,(Size)d);
                int index=Array.FindIndex(Stones,m=>DigFrame.Distance(m.P,p)<5);
                if(index>=0)Readings[index+1]=read with{Id=index+1};
            }
        }
        var route=FixedRoute;
        var oldRadius=PlannedRadius;
        Map=frame;Edges=null;Draft=null;Plan=null;LastRead=null;Refreshed=RewardChanged=false;Offset=default;
        PendingField="";
        Fields=previous is Point delta?Fields.Select(f=>f with{At=Point.Add(f.At,(Size)delta)}).ToArray():[];
        Placement=Placement.Unknown;
        if(previous is Point shift){
            if(Placed.Count==0&&route==null&&frame.SurveyRadius>0){
                SetSurvey(Math.Max(InitialRange,frame.SurveyRange),frame.SurveyRadius);
                ObservedRadius=InitialRadius;pendingRadius=0;
            }
            Origin=Point.Add(Origin,(Size)shift);
            foreach(int i in Proposed.Keys.ToArray())Proposed[i]=Point.Add(Proposed[i],(Size)shift);
            for(int i=0;i<Placed.Count;i++)Placed[i]=Point.Add(Placed[i],(Size)shift);
            if(route!=null&&old.Length==Stones.Length&&Complete)
                FollowRoute(route with{Steps=route.Steps.Select(s=>s with{Center=Point.Add(s.Center,(Size)shift)}).ToArray()},oldRadius);
            return true;
        }
        LocalTransferOff=null;AreaDuplicates=false;Bonuses=new();
        Remaining=frame.Remaining!.Value;Placed.Clear();PlacedRadius.Clear();Proposed.Clear();
        SetSurvey(frame.SurveyRange,frame.SurveyRadius>0?frame.SurveyRadius:1);
        ObservedRadius=InitialRadius;
        pendingRadius=0;
        Origin=frame.Of(Landmark.Detonator).Single().P;
        var bombs=frame.Of(Landmark.Bomb).ToList();
        while(bombs.Count>0){
            var next=bombs.MinBy(b=>DigFrame.Distance(b.P,Origin))!;
            if(DigFrame.Distance(next.P,Origin)>110)break;
            Origin=next.P;Placed.Add(Origin);PlacedRadius.Add(1);bombs.Remove(next);
        }
        Initial=Remaining+Placed.Count;
        return true;
    }
    internal bool UsedMini {get;private set;}
    internal DigReading? PendingBook {get;private set;}
    internal static Expedition Restore(DigFrame map,Marker[] order,int initial,Point[] placed,double[] radii,
        double radius,IEnumerable<DigReading> books,DigReading? pending)
    {
        var e=new Expedition{Map=map,Stones=order,Initial=initial,Remaining=map.Remaining!.Value,
            Origin=placed.Length>0?placed[^1]:map.Of(Landmark.Detonator).Single().P,ObservedRadius=radius,PendingBook=pending};
        e.Placed.AddRange(placed);e.PlacedRadius.AddRange(radii);
        foreach(var b in books)e.Readings.Add(b.Id,b);
        return e;
    }
    internal bool AssignBook(int id,int source=0)
    {
        if(id<1||id>Stones.Length||Draft!=null||Partial!=null||source==id||
            Readings.GetValueOrDefault(id)?.PlacedRow!=null)return false;
        var book=source==0?PendingBook:Readings.GetValueOrDefault(source);
        if(book==null||book.PlacedRow!=null)return false;
        if(source!=0){
            if(PendingBook!=null||Readings.ContainsKey(id))return false;
            Readings.Remove(source);
        }
        Save(book with{Id=id,TwinConfirmed=true});Plan=null;
        return true;
    }
    internal void ForgetBook()=>PendingBook=null;
    internal int Identify(DigFrame frame,Point cursor,bool book=false,bool pointOnly=false,bool requireStrip=false)
    {
        UsedMini=false;
        var reference=Map;
        if(reference==null||Partial!=null||Draft!=null)return 0;
        var shift=reference.OffsetTo(frame);
        if(shift==null&&book){
            shift=reference.BookMiniOffset(frame);
            UsedMini=shift!=null;
        }
        if(book&&shift==null&&frame.BookRegistration is {} proof&&ReferenceEquals(proof.Map,reference)){
            shift=proof.Shift;UsedMini=proof.Mini;requireStrip=true;
        }
        if(shift is not Point d)return 0;
        if(!UsedMini&&frame.BookRegistration==null)Offset=d;
        var projected=Stones.Select(m=>Point.Add(m.P,(Size)d)).ToArray();
        var center=new Point(frame.Width-142,142);
        bool VisibleStone(Point p)=>frame.Marks.Any(m=>m.Kind==Landmark.Remnant&&DigFrame.Distance(p,m.P)<=4);
        bool InMini(Point p)=>DigFrame.Distance(center,p)<=34&&VisibleStone(p);
        // Never bind a deferred book by player proximity alone.
        var pointed=projected.Select((p,i)=>(Id:i+1,Dist:DigFrame.Distance(p,cursor)))
            .Where(t=>t.Dist<=(pointOnly?12:8)&&(!UsedMini||InMini(projected[t.Id-1]))&&(!pointOnly||VisibleStone(projected[t.Id-1]))).ToArray();
        if(pointOnly||pointed.Length>1)return pointed.Length==1?pointed[0].Id:0;
        var players=frame.Of(Landmark.Player).Where(p=>p.Confidence>=.9).ToArray();
        // On first scan a cursor left over a neighbour must not silently win
        // against the open book. A second, explicit F7 above can still bind it.
        int Corroborate(int id)=>pointed.Length==1&&pointed[0].Id!=id?0:id;
        if(book&&!UsedMini&&players.Length==0&&frame.Strips.Length>=2&&frame.MatchWorldGroup(projected) is >0 and var group)
            return Corroborate(group);
        if(book&&frame.Strips.Length>0&&(UsedMini||players.Length==1)){
            var origin=UsedMini?center:players[0].P;
            var cluster=projected.Select((p,i)=>(Id:i+1,Offset:Point.Subtract(p,(Size)origin)))
                .Where(t=>DigFrame.Distance(t.Offset,Point.Empty)<=40).ToArray();
            // The player, a label or another reward can cover the central icon.
            // Require a fresh tight strip match and several independent anchors.
            bool Supported(int id,Point offset){
                if(VisibleStone(projected[id-1]))return true;
                if(frame.Strips.Count(b=>b.Matches)!=1||!frame.Strips.Any(b=>b.Matches&&
                    DigFrame.Distance(b.Offset,offset)<=5))return false;
                return projected.Count(p=>VisibleStone(p)&&(!UsedMini||Math.Abs(p.X-center.X)<102&&Math.Abs(p.Y-center.Y)<102))>=3;
            }
            if(cluster.Length==1&&Supported(cluster[0].Id,cluster[0].Offset)&&
                frame.Strips.Count(b=>b.Matches&&DigFrame.Distance(b.Offset,cluster[0].Offset)<=7)==1)
                return Corroborate(cluster[0].Id);
            if(cluster.Length>1){
                var evidence=cluster.Select(t=>(t.Id,Bars:frame.Strips.Where(b=>
                    DigFrame.Distance(t.Offset,b.Offset)<=9).ToArray())).ToArray();
                // The world panel may hide the left strip. In that case require a
                // visible page button AND a conflicting crown on every neighbour.
                var candidates=evidence.Where(t=>t.Bars.Length==1&&
                    (t.Bars[0].Matches||t.Bars[0].Covered&&evidence.All(o=>o.Id==t.Id||
                        o.Bars.Length==1&&!o.Bars[0].Covered&&!o.Bars[0].Matches))).ToArray();
                if(candidates.Length!=1)return 0;
                var target=candidates[0];
                if(!Supported(target.Id,Point.Subtract(projected[target.Id-1],(Size)origin))||
                    evidence.Any(o=>o.Id!=target.Id&&o.Bars.Contains(target.Bars[0])))return 0;
                return Corroborate(target.Id);
            }
        }
        if(requireStrip)return 0;
        if(pointed.Length==1){
            var target=projected[pointed[0].Id-1];
            if(!UsedMini&&players.Length>0&&
                (players.Length!=1||DigFrame.Distance(target,players[0].P)>45))return 0;
            return VisibleStone(target)?pointed[0].Id:0;
        }
        if(UsedMini){
            // Compare all projected stones, including a neighbour obscured by the player.
            var nearby=projected.Select((p,i)=>(Id:i+1,Dist:DigFrame.Distance(p,center))).OrderBy(t=>t.Dist).ToArray();
            if(nearby.Length==0||!InMini(projected[nearby[0].Id-1])||
                nearby.Length>1&&nearby[1].Dist-nearby[0].Dist<6)return 0;
            return nearby[0].Id;
        }
        // A panned map can put any other stone at screen centre. Never infer
        // player position from the viewport if the cross is obscured.
        if(players.Length!=1)return 0;
        var possible=projected.Select((p,i)=>(Id:i+1,Dist:DigFrame.Distance(players[0].P,p)))
            .OrderBy(t=>t.Dist).ToArray();
        if(possible.Length==0||possible[0].Dist>32||possible.Length>1&&possible[1].Dist-possible[0].Dist<6)return 0;
        // A book can belong to the stone one step behind the player. In a
        // close TAB cluster, proximity alone must not overwrite a neighbour.
        if(book&&possible.Length>1&&possible[1].Dist<=40&&
           DigFrame.Distance(projected[possible[0].Id-1],projected[possible[1].Id-1])<=45)return 0;
        return possible[0].Id;
    }
    internal int DuplicateOf(int id,RecipePick[] picks,Func<int,bool>? samePhoto=null)
    {
        if(id<=0)return 0;
        foreach(var (other,book) in Readings)
            if(other!=id&&book.Matches(picks)&&(picks.Length>=2||samePhoto?.Invoke(other)==true))
                return other;
        return 0;
    }
    internal int Record(DigFrame frame,RecipePick[] picks,Point pointer,bool bindPending=false,Func<int,bool>? samePhoto=null)
    {
        LastRead=null;UsedMini=Refreshed=RewardChanged=false;
        if(Partial!=null||Draft!=null||Map==null||!RecipePick.Readable(picks))return 0;
        bool sameBook=PendingBook?.Matches(picks)==true;
        if(bindPending&&!sameBook)return 0;
        int id=Identify(frame,pointer,book:true,pointOnly:bindPending||sameBook);
        // A second F7 on the OPEN book can now provide the evidence that
        // was missing earlier. Never infer a deferred target by proximity.
        if(id==0&&sameBook&&!bindPending&&frame.Strips.Length>0){
            int verified=Identify(frame,pointer,book:true,requireStrip:true);
            if(PendingBook!.Id==0||PendingBook.Id==verified)id=verified;
        }
        var record=new DigReading(id,picks){ClickedRow=sameBook?PendingBook!.ClickedRow:null,TwinConfirmed=bindPending};
        // Two real stones can have the same book. Keep the second one pending
        // until a deliberate TAB binding or an assignment in the planner.
        if(!bindPending&&!Readings.ContainsKey(id)&&DuplicateOf(id,picks,samePhoto)>0){
            PendingBook=record;
            return 0;
        }
        // Repeating F7 must never silently replace an existing book. Keep
        // both the prior record and the candidate until the player decides.
        if(id==0||Readings.TryGetValue(id,out var saved)&&!saved.Matches(picks)){
            if(!sameBook||PendingBook!.Id!=id)PendingBook=record;
            return 0;
        }
        return Save(record);
    }
    internal bool ConfirmReplacement()
    {
        if(Map==null||Draft!=null||Partial!=null||PendingBook is not {Id:>0} next||
            !Readings.ContainsKey(next.Id))return false;
        Save(next);
        return true;
    }
    int Save(DigReading record)
    {
        int id=record.Id;
        Refreshed=RewardChanged=false;
        ForgetBook();
        bool keepPlan=false;
        if(Readings.TryGetValue(id,out var prior)){
            Refreshed=true;
            RewardChanged=!prior.Matches(record.Options);
            if(!RewardChanged){
                record.ClickedRow??=prior.ClickedRow;
                record.PlacedRow=prior.PlacedRow;
                record.TwinConfirmed|=prior.TwinConfirmed;
                keepPlan=record.ClickedRow==prior.ClickedRow;
            }
        }
        Readings[id]=record;LastRead=id;
        if(!keepPlan)Plan=null;
        else if(Plan!=null&&prior!.Options.Zip(record.Options).Any(pair=>pair.First.Chaos!=pair.Second.Chaos))
            RefreshRoutePrices();
        return id;
    }
    internal void Click(Point client)
    {
        var reading=LastRead is int id?Readings[id]:PendingBook;
        if(reading==null||reading.PlacedRow!=null)return;
        var match=reading.Options.FirstOrDefault(p=>p.Hit.Box.Contains(client));
        if(match!=null&&reading.ClickedRow!=match.Row){
            reading.ClickedRow=match.Row;
            if(reading!=PendingBook)Plan=null;
        }
    }
    internal Point? TrackingOffset(DigFrame frame)
    {
        if(Map==null)return null;
        var offset=Map.OffsetTo(frame);
        if(offset!=null||!Map.Regular||
            Map.Area.Length>0&&frame.Area.Length>0&&!Map.Area.Equals(frame.Area,StringComparison.OrdinalIgnoreCase))return offset;
        // For a two-stone site the very first charge can hide a third of
        // the anchors. Require the real trigger, a second fixed point and
        // a charge on the old icon before trusting the translation.
        if(frame.Of(Landmark.Detonator) is [var trigger]&&frame.Of(Landmark.Bomb).Length>0){
            var start=Map.Of(Landmark.Detonator).Single().P;
            var d=Point.Subtract(trigger.P,(Size)start);
            var projected=Stones.Select(m=>Point.Add(m.P,(Size)d)).ToArray();
            var covered=frame.Of(Landmark.Bomb).Where(b=>projected.Any(p=>DigFrame.Distance(b.P,p)<=5))
                .Select(b=>b with{Kind=Landmark.Remnant});
            bool corroborated=frame.Of(Landmark.Remnant).Any(m=>projected.Any(p=>DigFrame.Distance(m.P,p)<=4))||
                Placed.Any(p=>frame.Of(Landmark.Bomb).Any(b=>DigFrame.Distance(Point.Add(p,(Size)d),b.P)<=4));
            if(corroborated&&
                Map.OffsetTo(frame with{Marks=[..frame.Marks,..covered]}) is Point match&&DigFrame.Distance(d,match)<=3)return d;
        }
        // A charge can obscure a whole stone. Only use confirmed trail points.
        if(Placed.Count==0)return null;
        var confirmed=Placed.Select(p=>new Marker(Landmark.Bomb,p));
        var anchors=Map.Marks.Where(m=>m.Kind is Landmark.Detonator or Landmark.Remnant).Concat(confirmed);
        return DigFrame.AlignTrail(anchors,frame);
    }
    internal DigFrame RestoreSite(DigFrame frame)
    {
        if(Map?.Regular!=true||frame.Surveyable||frame.Of(Landmark.Bomb).Length==0||
            TrackingOffset(frame) is not Point d)return frame;
        var covered=Stones.Append(Map.Of(Landmark.Detonator).Single()).Select(m=>m with{P=Point.Add(m.P,(Size)d)})
            .Where(m=>frame.Marks.All(other=>m.Kind!=other.Kind||DigFrame.Distance(other.P,m.P)>5));
        return frame with{Marks=[..frame.Marks,..covered]};
    }
    internal bool Track(DigFrame frame)
    {
        if(Map==null||TrackingOffset(frame) is not Point d)return false;
        Offset=d;
        Placement=frame.Preview.Color;
        if(frame.Remaining is not int n||n<0||n>Initial||Initial!=Remaining+Placed.Count)return false;
        bool canMeasure=frame.Preview is {Color:Placement.Green,Clipped:false,Radius:>=300 and <=600}&&Bonuses.ExplosiveRadius==0;
        if(n!=Remaining||!canMeasure)pendingRadius=0;
        if(n==Remaining){
            if(canMeasure){
                double measured=Math.Clamp(Math.Round(frame.Preview.Radius/370d,1),.8,1.5);
                // A single frame against flame or foliage can pick up only
                // part of the ring. Wait for a second consistent reading.
                if(Math.Abs(measured-ObservedRadius)<=.14)pendingRadius=0;
                else if(Math.Abs(measured-pendingRadius)<.11){
                    ObservedRadius=Math.Min(measured,pendingRadius);
                    pendingRadius=0;
                }else pendingRadius=measured;
            }
            return true;
        }
        var observed=frame.Of(Landmark.Bomb).Select(m=>Point.Subtract(m.P,(Size)d)).ToArray();
        if(n>Remaining){
            if(n-Remaining>Placed.Count)return false;
            // A stale counter must never undo a marker that is still visible.
            foreach(var p in Placed.Skip(Initial-n)){
                var visible=Point.Add(p,(Size)d);
                if(visible.X<14||visible.X>=frame.Width-14||visible.Y<52||visible.Y>=1051||
                    observed.Any(q=>DigFrame.Distance(p,q)<=8))return false;
            }
            Placed.RemoveRange(Initial-n,n-Remaining);
            foreach(int i in Proposed.Keys.Where(i=>i>=Placed.Count).ToArray())Proposed.Remove(i);
            PlacedRadius.RemoveRange(Initial-n,n-Remaining);
            if(Bonuses.ExplosiveRadius==0)ObservedRadius=PlacedRadius.Count==0?InitialRadius:Math.Min(1.5,PlacedRadius[^1]);
        }else{
            var fresh=observed.Where(p=>Placed.All(a=>DigFrame.Distance(a,p)>8)).Distinct().ToArray();
            var added=Chain(fresh,Remaining-n);
            if(added==null)return false;
            if(Plan is {} current)
                for(int i=0;i<Math.Min(current.Steps.Length,added.Length);i++)Proposed[Placed.Count+i]=current.Steps[i].Center;
            Placed.AddRange(added);
            PlacedRadius.AddRange(Enumerable.Repeat(RadiusFactor,added.Length));
        }
        // Keep the row displayed at placement across a replan. An undo
        // releases only the rows no longer under any confirmed blast.
        foreach(var (id,book) in Readings){
            if(!Placed.Where((p,i)=>DigPlanner.Blast(p,Stones[id-1].P)<=PlacedRadius[i]).Any())
                book.PlacedRow=null;
            else book.PlacedRow??=Plan?.Decisions.FirstOrDefault(d=>d.Id==id&&d.Charge!=null)?.Row??book.Pick.Row;
        }
        CalibrateLinks();
        Origin=Placed.Count>0?Placed[^1]:Map.Of(Landmark.Detonator).Single().P;
        Remaining=n;
        if(FixedRoute!=null)FollowRoute(FixedRoute);
        return true;
    }
    // A few frames can be missed during TAB changes. Match all new positions
    // atomically, in order, without consuming a preview as a placement.
    Point[]? Chain(Point[] fresh,int needed)
    {
        if(needed>fresh.Length)return null;
        var path=new Point[needed];
        var used=new bool[fresh.Length];
        int budget=2048;
        bool Visit(Point from,int depth){
            if(depth==needed)return true;
            if(--budget<0)return false;
            Point? planned=Plan!=null&&depth<Plan.Steps.Length?Plan.Steps[depth].Center:null;
            var choices=Enumerable.Range(0,fresh.Length).Where(i=>!used[i]&&
                (DigFrame.Distance(from,fresh[i])<=110||LinkDistance(from,fresh[i])<=1.04||
                 needed==1&&fresh.Length==1&&DigPlanner.Reach(from,fresh[i])<=1.55))
                .OrderBy(i=>planned is Point next&&DigFrame.Distance(next,fresh[i])<=9?0:1)
                .ThenBy(i=>DigPlanner.Reach(from,fresh[i])).ToArray();
            if(choices.Length>needed-depth)return false;
            foreach(int i in choices){
                path[depth]=fresh[i];used[i]=true;
                if(Visit(fresh[i],depth+1))return true;
                used[i]=false;
            }
            return false;
        }
        return Visit(Origin,0)?path:null;
    }
}
