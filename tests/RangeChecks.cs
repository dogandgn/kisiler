namespace Kisiler;

static partial class ExpeditionChecks
{
    static void CheckRange(RecipePick pick)
    {
        CheckSurveyAndTwins(pick);
        CheckCayRoute();
        // The first three pins of Craggy Peninsula. R1 is very cheap. A
        // bridge can supply its rune without breaking the shared R2/R3 hit.
        Marker[] stones=[new(Landmark.Remnant,new(899,461)),new(Landmark.Remnant,new(835,432)),
            new(Landmark.Remnant,new(825,408))];
        Marker det=new(Landmark.Detonator,new(863,532));
        var map=new DigFrame([det,..stones],2,1920);
        var e=Expedition.Restore(map,stones,2,[],[],1,
            [new(1,[pick with{Chaos=.063,Waves=4,Rune="Oath"}]),
             new(2,[pick with{Waves=4}]),new(3,[pick with{Waves=5}])],null);
        Point[] first=[new(847,479),new(832,426)];
        Point[] extended=[new(881,475),new(839,424)];
        DigPlan Trial(RouteRules? rules=null)=>DigPlanner.RefineRoute(e,
            DigPlanner.Evaluate(e,first,[],[])!,rules);
        Require(DigPlanner.Evaluate(e,extended,[],[])==null&&Trial().Included is [2,3],
            "Default range silently increased");
        e.Bonuses=new(){ExplosiveRadius=25};
        Require(e.RadiusFactor==1.25&&e.LinkFactor==1&&DigPlanner.Evaluate(e,extended,[],[])==null,
            "Radius changed reach");
        e.Bonuses=new(){PlacementRange=15};
        var trial=Trial();
        Require(e.RadiusFactor==1&&DigPlanner.Evaluate(e,extended,[],[])!=null&&trial.Steps.Length==2&&
            trial.Steps[0].Targets is [1]&&trial.Steps[1].Targets is [2,3]&&
            trial.Decisions[0] is {Charge:1,Reason:DigReason.OnWay}&&
            trial.Steps.All(s=>s.Targets.All(id=>DigPlanner.Blast(stones[id-1].P,s.Center)<=.9)),
            "Did not use the free supply on a longer first hop");
        Require(Trial(new([],[1],false)).Included is [2,3],"Overrode skip to fill the link");
        e.Fields=[FieldNote.Parse(stones[0].P,"Monsters are immune to Cold Damage")];
        Require(Trial().Included is [2,3],"Pulled a flagged risk into a bridge");
        e.Fields=[];e.Farm=new(){Mode=FarmMode.Safe};
        Require(Trial().Included is [2,3],"Safe mode picked up unwanted extra waves");
        e.Farm=FarmProfile.Default;
        e.Bonuses=new();
        e.Plan=DigPlanner.Evaluate(e,first,[],[]);
        var auto=e.Snapshot();
        auto.Plan=e.Plan;
        var ring=map with{Preview=new(Placement.Green,460)};
        Require(auto.Track(ring)&&auto.RadiusFactor==1&&auto.Plan!=null&&
            auto.Track(map)&&auto.Track(ring)&&auto.RadiusFactor==1&&auto.Track(ring)&&
            auto.RadiusFactor==1.2&&ReferenceEquals(auto.Plan,e.Plan)&&auto.LinkFactor==1,
            "Instantaneous ring, stale reading or link changed with blast");
        var one=map with{Remaining=1,Marks=[..map.Marks,new(Landmark.Bomb,new(862,467))]};
        Require(e.Track(one)&&e.LinkFactor is >1.13 and <1.15&&e.RadiusFactor==1&&e.Placed.Count==1,
            "Confirmed long hop did not calibrate the chain");
        var unconfirmed=e.Snapshot();unconfirmed.Proposed.Clear();unconfirmed.CalibrateLinks();
        Require(unconfirmed.LinkFactor==1,"Unordered F9 trail guessed a range");
        e.Bonuses=new(){PlacementRange=25,ExplosiveRadius=50};
        Require(e.Track(one with{Preview=new(Placement.Green,300)})&&e.LinkFactor==1.25&&
            e.RadiusFactor==1.5&&e.PlacedRadius is [1],"Manual bonuses stacked with a measurement or changed the prefix");
        var saved=SavedSite.Capture(e,new());
        var restored=System.Text.Json.JsonSerializer.Deserialize<SavedSite>(
            System.Text.Json.JsonSerializer.Serialize(saved))!.Restore(Book.Seed).Session;
        Require(restored.Bonuses==e.Bonuses&&restored.Snapshot().LinkFactor==1.25&&
            !(restored.Bonuses with{ExplosiveRadius=101}).Valid&&!(restored.Bonuses with{PlacementRange=-1}).Valid,
            "Invalid or missing saved geometry");
        restored.Bonuses=new();
        Require(restored.LinkFactor==e.ObservedRange&&restored.RadiusFactor==1&&
            restored.Track(map)&&restored.LinkFactor==1&&restored.Placed.Count==0,
            "Manual setting leaked into auto or undo retained a stale sample");
        Console.WriteLine("PASS Craggy Peninsula R1 then R2+R3, skip, risk, Safe, range/radius, save and undo");
    }
    static void CheckSurveyAndTwins(RecipePick pick)
    {
        var first=new DigFrame([new(Landmark.Detonator,new(600,500)),
            new(Landmark.Remnant,new(700,500)),new(Landmark.Remnant,new(725,565)),
            new(Landmark.Currency,new(704,503)),new(Landmark.Player,new(704,520))],15,1920){
                Preview=new(Placement.Green,460),PreviewPointer=new(1090,538)};
        var second=first with{PreviewPointer=new(1092,538)};
        var paired=second.Verify(first)!;
        Require(paired.SurveyRange is >1.30 and <1.36&&paired.SurveyRadius==1.2,"Paired green preview");
        Require((second with{Preview=new(Placement.Red,460)}).Verify(first)!.SurveyRadius==0&&
            (second with{Preview=new(Placement.Green,460,true)}).Verify(first)!.SurveyRadius==0&&
            (second with{PreviewPointer=new(1480,538)}).Verify(first)!.SurveyRange==1&&
            (second with{Marks=second.Marks[..^1]}).Verify(first)! is {SurveyRange:1,SurveyRadius:1.2}&&
            (second with{Marks=[..second.Marks,new(Landmark.Bomb,new(630,500))]}).Verify(first)!.SurveyRadius==0,
            "Bad preview changed reach");
        var e=new Expedition();
        e.Review(paired);Require(e.Accept()&&e.LinkFactor==paired.SurveyRange&&e.RadiusFactor==1.2,"Survey not applied");
        // TAB pointer binding with no conflicting player marker by the other stone.
        paired=paired with{Marks=paired.Marks[..^1]};
        var rows=new[]{pick,pick with{Row=2,Name="Chaos Orb"}};
        Require(e.Record(paired,rows,e.Stones[0].P)==1&&e.Record(paired,rows,e.Stones[0].P)==1&&e.Refreshed,
            "Same-stone refresh blocked");
        Require(e.Record(paired,rows,e.Stones[1].P)==0&&e.PendingBook?.Id==2&&e.Readings.Count==1&&
            !e.CanRoute&&e.Record(paired,rows,e.Stones[1].P)==0,"Twin silently accepted");
        var restored=SavedSite.Capture(e,new()).Restore(Book.Seed).Session;
        Require(restored.LinkFactor==paired.SurveyRange&&restored.InitialRadius==1.2&&restored.AssignBook(2)&&
            restored.Readings[2].TwinConfirmed&&restored.Complete,"Explicit assignment or survey lost");
        Require(e.Record(paired,rows,e.Stones[1].P,true)==2&&e.Readings[2].TwinConfirmed,"Explicit TAB binding blocked");
        e.Readings.Clear();
        Require(e.Record(paired,[pick],e.Stones[0].P)==1&&e.Record(paired,[pick],e.Stones[1].P,false,id=>id==1)==0,
            "Exact one-row photo reused");
        e.ForgetBook();
        Require(e.Record(paired,[pick],e.Stones[1].P)==2,"Shared one-row price treated as duplicate evidence");
        e.Plan=DigPlanner.Evaluate(e,[new(675,500),new(705,520),new(725,565)],[],[]);
        Require(e.Plan!=null,"Test plan unreachable");
        var shrunk=paired with{Preview=new(Placement.Green,300)};
        Require(e.Track(shrunk)&&e.Track(shrunk)&&e.CoverageWarning().Contains("R1"),"Next blast warning missing");
        var f=paired with{Remaining=14,Marks=[..paired.Marks,new(Landmark.Bomb,new(652,500))]};
        Require(e.Track(f)&&e.CoverageWarning().Contains("R1")&&e.MissedExtras is [(1,Landmark.Currency)],"Missing reward warning");
        var covered=f with{Remaining=13,Marks=[..f.Marks,new(Landmark.Bomb,new(700,500))]};
        Require(e.Track(covered)&&e.CoverageWarning()==""&&e.Track(f)&&e.CoverageWarning().Contains("R1"),
            "Later coverage or undo not reflected");
        Require(e.Track(paired)&&e.RadiusFactor==1.2&&e.LinkFactor==paired.SurveyRange&&e.CoverageWarning()=="",
            "Undo did not recover survey");
        Console.WriteLine("PASS paired survey, rejected false previews, twin confirmation, future/past coverage and undo");
    }

    static void CheckCayRoute()
    {
        var path=Environment.GetEnvironmentVariable("KISILER_CAY_FIXTURE");
        if(string.IsNullOrWhiteSpace(path))return;
        var site=DeskJournal.Read(path,Book.Seed.League)!.Current;
        var (e,_)=site.RestoreFor(Book.Seed,new(){Mode=FarmMode.Grand,KnownRunesOnly=true,Traction=true});
        foreach(var book in site.Books)e.Readings[book.Id]=book.Restore();
        Require(e.Placed.Count==9&&e.CoverageWarning().Contains("#6 R3")&&
            e.MissedExtras.Contains((9,Landmark.Currency))&&e.DuplicateOf(3,e.Readings[3].Options)==2,"Cay saved evidence");
        var fixedPlan=e.Plan!;
        var before=DigPlanner.Evaluate(e,fixedPlan.Steps.Select(s=>s.Center).ToArray(),[],[])!;
        var after=DigPlanner.FinishChain(e,before,null);
        Require(before.Steps[4].Extras.Length==0&&after.Steps.Length==6&&after.Steps[4].Extras.Contains(Landmark.Special)&&
            after.Steps[5].Targets.Contains(5)&&after.Steps[5].Extras.Contains(Landmark.Special)&&
            after.Value>=before.Value&&after.Waves==before.Waves&&ReferenceEquals(e.Plan,fixedPlan)&&
            e.Placed.SequenceEqual(site.Placed),"Cay #14 was empty, R5 moved, or existing route changed");
        Console.WriteLine("PASS Scorched Cay #6 R3, #9 Currency, #14 special, #15 R5, fixed plan untouched");
    }
}
