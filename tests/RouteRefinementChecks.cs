namespace Kisiler;

static partial class ExpeditionChecks
{
    internal static void RouteRefinement()
    {
        var pick=new RecipePick(new(new(45,120,455,41),"",1,false,1,Recipe:true),1,"Test",3,null,9);
        CheckLinks(pick);
        CheckRange(pick);
        foreach(var (radius,distance) in new[]{(1d,103),(1.4,112),(.8,97)}){
            var origin=new Marker(Landmark.Detonator,new(500,500));
            var end=new Marker(Landmark.Remnant,new(500+distance,500));
            var narrow=Expedition.Restore(new([origin,end],1,1920),[end],1,[],[],radius,[new(1,[pick])],null);
            var one=DigPlanner.Build(narrow);
            Require(one.Steps.Length==1&&one.Included is [1]&&DigPlanner.Reach(origin.P,one.Steps[0].Center)<=1&&
                DigPlanner.Blast(end.P,one.Steps[0].Center)<=.90*radius,"Reach missed a safe hit on the final charge");
        }
        Console.WriteLine("PASS last charge uses the measured blast radius and leaves a margin");
        // Replay the 15-charge Stagnant Basin geometry without a live journal,
        // price downloads, or screenshots. All coordinates are in TAB space.
        Point[] points=[new(955,792),new(1059,813),new(1155,808),new(1181,760),new(1227,786),
            new(1034,671),new(977,610),new(994,589),new(765,475),new(737,447),
            new(694,451),new(633,538),new(659,572),new(585,369),new(572,319)];
        var stones=points.Select(p=>new Marker(Landmark.Remnant,p)).ToArray();
        double?[] prices=[null,6.56,.47,.329,3.05,2,.418,.042,.167,3.05,.082,.242,1,1,6.56];
        int[] waves=[3,5,2,3,3,3,4,2,1,3,4,2,3,2,5];
        var books=stones.Select((_,i)=>new DigReading(i+1,[pick with{Chaos=prices[i],Waves=waves[i],
            Rune=i==5?"Oath":null}])).ToArray();
        var map=new DigFrame([new(Landmark.Detonator,new(844,769)),..stones,
            new(Landmark.Currency,new(601,295)),new(Landmark.Unique,new(623,345)),
            new(Landmark.Mystery,new(452,391)),new(Landmark.Currency,new(708,392)),
            new(Landmark.Mystery,new(596,412)),new(Landmark.Special,new(475,421)),
            new(Landmark.Unique,new(680,426)),new(Landmark.Mystery,new(1175,479)),
            new(Landmark.Currency,new(1167,508)),new(Landmark.Light,new(802,525)),
            new(Landmark.Rare,new(1016,561)),new(Landmark.Rare,new(722,576)),
            new(Landmark.Unique,new(1031,592)),new(Landmark.Special,new(875,594)),
            new(Landmark.Mystery,new(825,599)),new(Landmark.Currency,new(673,627)),
            new(Landmark.Unique,new(1145,650)),new(Landmark.Special,new(1089,652)),
            new(Landmark.Mystery,new(1154,690)),new(Landmark.Currency,new(1095,702)),
            new(Landmark.Light,new(1060,708)),new(Landmark.Light,new(902,731)),
            new(Landmark.Mystery,new(982,792)),new(Landmark.Unique,new(1095,814)),
            new(Landmark.Mystery,new(1003,844)),new(Landmark.Mystery,new(1089,855))],15,1920);
        var run=Expedition.Restore(map,stones,15,[],[],1,books,null);
        Point[] original=[new(919,783),new(993,797),new(1068,811),new(1072,758),new(1077,705),
            new(1027,666),new(976,628),new(925,589),new(875,551),new(825,512),
            new(774,473),new(723,435),new(686,390),new(623,358),new(572,319)];
        static int Empty(DigPlan p)=>p.Steps.Count(s=>s.Targets.Length+s.Extras.Length==0);
        var before=DigPlanner.Evaluate(run,original,[],[])!;
        var plan=DigPlanner.Build(run);
        Require(Empty(before)==4&&Empty(plan)<=2&&plan.Steps.Length==15&&plan.Value>=before.Value&&
            plan.Waves==21&&plan.Steps[7].Extras.Contains(Landmark.Special)&&
            plan.Steps[8].Extras.Contains(Landmark.Mystery)&&plan.Steps[14].Extras.Contains(Landmark.Currency),
            "Stagnant Basin: missed a free reward or consumed another charge");
        CheckGeometry(run,before,plan);
        var path=plan.Steps.Select(s=>s.Center).ToArray();
        Require(DigPlanner.Build(run.Snapshot()).Steps.Select(s=>s.Center).SequenceEqual(path),"Unstable path");
        var manual=DigPlanner.Evaluate(run,original,[],[])!;
        Require(manual.Steps.Select(s=>s.Center).SequenceEqual(original),"Edited route moved");
        foreach(int count in new[]{1,7,12,15}){
            var current=Expedition.Restore(map with{Remaining=15-count},stones,15,path[..count],
                Enumerable.Repeat(1d,count).ToArray(),1,books,null);
            var suffix=DigPlanner.Progress(current,plan);
            Require(suffix!=null&&suffix.Steps.Select(s=>s.Center).SequenceEqual(path[count..]),"Lost route tail");
            var result=DigPlanner.Build(current);
            Require(current.Placed.SequenceEqual(path[..count])&&result.Steps.Length<=15-count&&
                plan.Decisions.Where(d=>d.Charge<=count).All(d=>result.Decisions[d.Id-1].Reason==DigReason.Placed&&
                result.Decisions[d.Id-1].Charge==d.Charge),"Moved a placed charge");
        }
        Console.WriteLine($"PASS Stagnant Basin: {Empty(before)} -> {Empty(plan)} empty, X, chest, currency, unchanged order and #1/7/12/15 resume");
        GrandChoices(run.Snapshot(),pick);

        // A charge already hitting a stone can safely pick up another. Never
        // add an excluded, unpriced, unsafe or barely touched stone.
        Marker[] pair=[new(Landmark.Remnant,new(570,500)),new(Landmark.Remnant,new(601,500))];
        var site=new DigFrame([new(Landmark.Detonator,new(500,500)),..pair],1,1920){Regular=true};
        var e=Expedition.Restore(site,pair,1,[],[],1,[new(1,[pick,pick with{Row=2,Chaos=2}]){ClickedRow=2},
            new(2,[pick with{Chaos=1}])],null);
        DigPlan Try(RouteRules? rules=null)=>DigPlanner.RefineRoute(e,DigPlanner.Evaluate(e,[pair[0].P],[],[])!,rules);
        var added=Try();
        Require(added.Included is [1,2]&&added.Decisions[0].Row==2&&added.Value==3&&added.Waves==6&&
            added.Decisions[1] is {Charge:1,Reason:DigReason.OnWay},"Paid charge not shifted or changed locked row");
        Require(Try(new([1],[2],false)).Included is [1],"Included excluded stone");
        e.Fields=[FieldNote.Parse(pair[1].P,"Danger") with{Avoid=true}];
        Require(Try().Included is [1],"Avoided point covered");
        e.Fields=[];e.RadiusFactor=.8;
        Require(Try().Included is [1],"Unsafe hit with smaller radius");
        e.RadiusFactor=1.25;
        var covered=DigPlanner.Evaluate(e,[pair[0].P],[],[])!;
        CheckGeometry(e,covered,DigPlanner.RefineRoute(e,covered,null));
        e.RadiusFactor=1;e.Readings[2]=new(2,[pick with{Chaos=null}]);
        Require(Try().Included is [1],"Added unknown reward");
        Console.WriteLine("PASS safe extra stone, manual choice, skip, avoid, reduced/enlarged radii and unpriced reward");
    }

    static void CheckGeometry(Expedition run,DigPlan before,DigPlan after)
    {
        int Hit(DigPlan plan,Point p)=>Array.FindIndex(plan.Steps,s=>DigPlanner.Blast(s.Center,p)<=run.RadiusFactor);
        Require(before.Steps.Length==after.Steps.Length,"Charge count changed");
        foreach(var mark in run.Map!.Marks.Where(m=>m.Kind!=Landmark.Detonator)){
            int old=Hit(before,mark.P),now=Hit(after,mark.P);
            if(old>=0)Require(now==old,"Moved first hit of "+mark);
            if(now<0)continue;
            double limit=.9*run.RadiusFactor;
            if(old>=0)limit=Math.Max(limit,DigPlanner.Blast(before.Steps[old].Center,mark.P));
            Require(DigPlanner.Blast(after.Steps[now].Center,mark.P)<=limit+1e-8,"Grazed "+mark);
        }
        var previous=run.Origin;
        foreach(var step in after.Steps){
            Require(DigPlanner.Reach(previous,step.Center) is >=.09 and <=1,"Invalid hop");
            previous=step.Center;
        }
    }
}
