namespace Kisiler;

static partial class ExpeditionChecks
{
    static void GrandChoices(Expedition run,RecipePick pick)
    {
        RecipePick Offer(int row,string? rune,double? price,int waves)=>
            pick with{Row=row,Rune=rune,Chaos=price,Waves=waves};
        run.Readings[1]=new(1,[Offer(1,"Sky",null,3),Offer(2,"Bond",null,3),Offer(3,"Cold",null,3)]);
        run.Readings[7]=new(7,[Offer(1,"Power",.258,6),Offer(2,"Bond",.02,4),Offer(3,"Prismatic",.428,4)]);
        var plan=DigPlanner.Build(run);
        Require(plan.Decisions[0] is {Supplies:"Bond",Price:null,Row:2,Suggested:true}&&
            plan.Decisions[6] is {Supplies:"Power",Price:.258,Row:1,BoostedWaves:6}&&
            plan.Decisions[0].Charge<plan.Decisions[6].Charge&&plan.Decisions[6].Charge<plan.Decisions[14].Charge&&
            plan.Included.Contains(2)&&plan.Included.Contains(10)&&plan.Included.Contains(15),
            "Grand: lost unquoted Bond, Power, or a high-price recipe");
        Require(plan.Steps.Length<=run.Initial&&plan.Steps.Count(s=>s.Targets.Length+s.Extras.Length==0)<=2&&
            run.Readings.Values.All(r=>r.ClickedRow==null&&r.PlacedRow==null),"Geometry or choices corrupted");
        var replay=DigPlanner.Evaluate(run,plan.Steps.Select(s=>s.Center).ToArray(),[],[])!;
        Require(replay.Decisions.Select(d=>(d.Row,d.Charge,d.Supplies,d.BoostedWaves))
            .SequenceEqual(plan.Decisions.Select(d=>(d.Row,d.Charge,d.Supplies,d.BoostedWaves)))&&
            Math.Abs(plan.Value-replay.Value)<1e-8&&plan.Waves==replay.Waves&&
            Math.Abs(plan.Value-plan.Decisions.Where(d=>d.Charge!=null).Sum(d=>d.Price??0))<1e-8,
            "Replay changed transfers or priced unknown loot");
        var alt=DigPlanner.Build(run,new([2,15],[1],false));
        Require(!alt.Included.Contains(1)&&alt.Included.Contains(2)&&alt.Included.Contains(15),"Grand route rules ignored");
        run.Readings[1].ClickedRow=1;run.Readings[7].ClickedRow=3;
        var locked=DigPlanner.Build(run);
        Require(locked.Decisions[0].Row==1&&locked.Decisions[6].Row==3,"Changed manual row");
        run.Readings[1].ClickedRow=run.Readings[7].ClickedRow=null;
        run.DisableTransfer=true;
        var off=DigPlanner.Build(run);
        Require(off.Decisions[0].Row==1&&off.Decisions[6].Row==3&&
            off.Decisions.All(d=>d.Supplies==null&&d.BoostedWaves==0),"Disabled Grand transfers");
        Console.WriteLine($"PASS Stagnant Basin unpriced Bond, Power, paid recipes, {plan.Included.Length} R, {plan.Waves} waves, replay, manual lock, skip and Atlas off");

        var det=new Marker(Landmark.Detonator,new(500,500));
        var a=new Marker(Landmark.Remnant,new(465,470));
        var b=new Marker(Landmark.Remnant,new(535,470));
        DigReading first=new(1,[Offer(1,null,3,3),Offer(2,"Bond",2.96,3),Offer(3,"Opulent",2.85,3)]);
        DigReading second=new(2,[Offer(1,null,3,7)]);
        var site=Expedition.Restore(new([det,a,b],2,1920),[a,b],2,[],[],1,[first,second],null);
        var ordered=DigPlanner.Build(site);
        Require(ordered.Decisions[0] is {Charge:1,Row:3,Supplies:"Opulent"}&&
            ordered.Decisions[1] is {Charge:2,BoostedWaves:7}&&Math.Abs(ordered.Value-5.85)<1e-8,
            "Grand should feed the long encounter first, without inventing a price");
        var priced=DigPlanner.Alternative(site,new([],[],false),ordered);
        Require(priced.Value==6&&priced.Decisions[0] is {Row:1,Supplies:null}&&
            DigPlanner.Evaluate(site,priced.Steps.Select(s=>s.Center).ToArray(),[],[],true)?.Value==6&&
            first.ClickedRow==null,"Alternative lost a quote or changed the active recipe");
        first.ClickedRow=2;
        Require(DigPlanner.Alternative(site,new([],[],false),ordered).Decisions[0].Row==2,
            "Price comparison changed a user selection");
        first.ClickedRow=null;
        Require(DigPlanner.Evaluate(site,[b.P,a.P],[],[])!.Decisions[0] is {Row:1,Supplies:null},
            "Paid for a last-charge transfer");
        site.Readings[1]=new(1,[Offer(1,null,3,3),Offer(2,"Opulent",.1,3)]);
        Require(DigPlanner.Build(site).Decisions[0].Row==1,"Lost a large guaranteed price");
        site.Readings[1]=new(1,[Offer(1,"Opulent",1,3)]);
        site.Readings[2]=new(2,[Offer(1,null,1,3),Offer(2,null,.9,6)]);
        Require(DigPlanner.Evaluate(site,[a.P,b.P],[],[])!.Decisions[1] is {Row:2,BoostedWaves:6},
            "Seven-slot option did not benefit from inherited rune");
        var sibling=new Marker(Landmark.Remnant,new(469,470));
        var shared=Expedition.Restore(new([det,a,sibling,b],2,1920),[a,sibling,b],2,[],[],1,
            [first,new(2,[Offer(1,"Opulent",2,4)]),new(3,[Offer(1,null,2,7)])],null);
        var same=DigPlanner.Evaluate(shared,[a.P,b.P],[],[])!;
        Require(same.Decisions[0] is {Row:2,Supplies:"Bond"}&&same.Decisions[1].Supplies=="Opulent"&&
            same.Decisions.Take(2).All(d=>d.BoostedWaves==0)&&same.Decisions[2].BoostedWaves==7,
            "Same explosion fed itself or preferred duplicate rune");
        first.PlacedRow=3;
        var placed=Expedition.Restore(new([det,a,b],1,1920),[a,b],2,[a.P],[1],1,[first,second],null);
        var tail=DigPlanner.Build(placed);
        Require(tail.Decisions[0] is {Reason:DigReason.Placed,Row:3}&&tail.Decisions[1] is {Charge:2,BoostedWaves:7},
            "Confirmed transfer lost during replan");
        Console.WriteLine("PASS Grand Opulent first, seven slots late, last charge, quote guard, shared explosion, duplicates, placed row");

        // Real recipes: Bond is already active on wave 1 of Unique Belt.
        // Power enters Passion of Aldur at inscription 5, i.e. wave 4.
        var belt=Offer(1,"Ward",null,3) with{Name="Unique Belt"};
        var aldur=Offer(1,"Earth",1,6) with{Name="Passion of Aldur"};
        foreach(bool regular in new[]{false,true}){
            var pair=Expedition.Restore(new([det,a,b],2,1920){Regular=regular},[a,b],2,[],[],1,
                [new(1,[Offer(1,null,1,3),Offer(2,"Bond",.97,3)]),new(2,[belt])],null);
            DigPlan Replay()=>DigPlanner.Evaluate(pair,[a.P,b.P],[],[])!;
            var repeat=Replay();
            Require(repeat.Decisions[0] is {Row:1,Supplies:null}&&repeat.Decisions[1].BoostedWaves==0,
                "Paid twice for Bond already in the first wave");
            pair.Readings[1]=new(1,[Offer(1,"Power",1,3)]);
            Require(Replay().Decisions[1].BoostedWaves==3,"Missing price hid real monster waves");
            pair.Readings[2]=new(2,[aldur]);
            var partial=Replay();
            Require(partial.Decisions[1] is {Waves:6,BoostedWaves:3}&&partial.Decisions[0].Supplies=="Power"&&
                partial.Value==2&&partial.Waves==9,"Power should only be extra for the first three waves");
            pair.Readings[1]=new(1,[Offer(1,"Bond",1,3)]);
            pair.Readings[2]=new(2,[belt]);
            Require(Replay().Decisions[0].Supplies==null,"Announced a transfer with no additional effect");
        }
        Console.WriteLine("PASS real recipe order, built-in Bond, late Power and unpriced normal/Grand waves");
    }
}
