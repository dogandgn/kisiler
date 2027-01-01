namespace Kisiler;

static partial class FarmChecks
{
    static Expedition RouteCase(int count,params Point[] targets){
        Marker[] stones=targets.Select(p=>new Marker(Landmark.Remnant,p)).ToArray();
        return Expedition.Restore(new DigFrame([new(Landmark.Detonator,Start),..stones],count,1920),stones,
            count,[],[],1,stones.Select((s,i)=>new DigReading(i+1,[Pick("Test",null,3,2)])),null);
    }

    static void EdgesAndRisks(){
        var e=RouteCase(1,A);
        var plain=DigPlanner.Build(e);
        foreach(int scale in new[]{1,2}){
            using var image=new Bitmap(180*scale,100*scale);
            using(var g=Graphics.FromImage(image)){
                g.Clear(Color.Transparent);
                using var line=new Pen(Color.LightBlue,scale);
                g.DrawLine(line,85*scale,8*scale,85*scale,93*scale);
                g.DrawLine(line,120*scale,40*scale,125*scale,40*scale);
                g.FillRectangle(Brushes.LightBlue,10*scale,10*scale,35*scale,35*scale);
            }
            using var ms=new MemoryStream();
            image.Save(ms,System.Drawing.Imaging.ImageFormat.Png);
            e.Edges=GroundEdges.For(new(new(480,450,180,100),[],ms.ToArray()));
            Check(e.NearEdge(A)&&!e.NearEdge(new(505,477))&&!e.NearEdge(new(602,490))&&!e.NearEdge(Start),"Contour scale, fill or fragment");
            Check(DigPlanner.Report(e,plain).Edges.SequenceEqual([1]),"Missing contour warning");
            Check(ReferenceEquals(e.Edges,e.Snapshot().Edges),"Recomputed outline");
            var moved=DigPlanner.Build(e);
            Check(moved.Value==plain.Value&&moved.Included is [1]&&!e.NearEdge(moved.Steps.Single().Center),"Failed gentle contour correction");
            Check(DigPlanner.Evaluate(e,[A],[],[])!=null,"Contour mistaken for hard ground");
        }
        e.Edges=GroundEdges.For(new(new(0,0,200,100),[],[7,8,9]));
        Check(!e.NearEdge(A)&&DigPlanner.Build(e).Included is [1],"Invalid crop blocked search");
        static BuildRisk Read(string s)=>FieldNote.Parse(A,s).Risks;
        Check(Read("M0NSTERS ARE LMMUNE TO FLRE DAM4GE\r\nRunic mon-\nsters regenerate 15% of maximum Life")== (BuildRisk.Fire|BuildRisk.Recovery),"Broken OCR tokens");
        Check(Read("Monsters’ Hits always deal Critical Hits\nMonsters Penetrate 25% of Fire Resistance\nCannot Leech Life or Mana")==
            (BuildRisk.Critical|BuildRisk.Penetration|BuildRisk.Leech),"Combined risk");
        Check(Read("Monsters are immune to Elemental Damage")== (BuildRisk.Fire|BuildRisk.Cold|BuildRisk.Lightning),"Elemental scope");
        Check(Read("Monsters have 15% increased Attack Speed. Monsters have +10% to all maximum Resistances. Monsters deal 20% increased Damage.")==
            (BuildRisk.Speed|BuildRisk.Resistance|BuildRisk.Damage),"Speed, resist and damage");
        Check(Read("Monsters have 30% increased maximum Life\nMonsters have 100% increased Elemental Ailment Threshold\nMonsters have 100% increased chance to Shock")==
            (BuildRisk.Life|BuildRisk.Threshold|BuildRisk.ElementalAilments),"Life or ailments");
        Check(Read("Monsters are not immune to Elemental Damage. Cannot avoid all damage from hits. Monsters have 0% increased Attack Speed. 0% of Damage as extra Fire Damage. Monsters deal 10% reduced Damage.")==0,"False positive risk");
        Check(FieldNote.Conditions.Select(c=>c.Key).Distinct().Count()==22&&
            FieldNote.Conditions.Aggregate(BuildRisk.None,(m,c)=>m|c.Key)==BuildRisk.All,"Risk options out of sync");
        var selected=FieldNote.Parse(A,"Monsters have 30% increased maximum Life\n25% increased Quantity of Items Dropped by Monsters");
        e.Fields=[selected];
        foreach(var mode in Enum.GetValues<FarmMode>()){
            e.Farm=new(){Mode=mode,AlwaysBlock=true,Risks=BuildRisk.Life};
            var blocked=DigPlanner.Build(e);
            Check(blocked.Included.Length==0&&DigPlanner.Alternative(e,new([],[],false),blocked).Included.Length==0&&
                DigPlanner.Evaluate(e,[A],[],[])==null,"Mode bypass "+mode);
            e.Farm=e.Farm with{Risks=BuildRisk.Fire};
            Check(DigPlanner.Build(e).Included is [1]&&selected.Percent==25,"Irrelevant risk blocked "+mode);
        }
        Console.WriteLine("PASS contour scaling, advisory vs blocked ground, corrupt image, 22 risk controls, OCR, combined rewards, six profiles and alternative");
    }

    static void StageTwo(){
        EdgesAndRisks();
        Point at=new(575,500),end=new(650,500);
        RouteRules require=new([1],[],false);
        var e=RouteCase(2,end);
        e.Farm=new(){Mode=FarmMode.Safe};
        var risk=FieldNote.Parse(at,"Monsters are Immune to Fire Damage");
        e.Fields=[risk];
        var p=DigPlanner.Build(e,require);
        Check(p.Steps.Length==2&&require.Met(p)&&p.Steps.All(s=>DigPlanner.Blast(s.Center,at)>1),"Could not bend around forbidden blast");
        Check(DigPlanner.Evaluate(e,[at,end],[1],[])==null,"Drag into forbidden blast");
        Check(DigPlanner.Evaluate(e,p.Steps.Select(s=>s.Center).ToArray(),[1],[])!=null,"Risk bypass replay");
        Check(p.Steps.Select(s=>s.Center).SequenceEqual(DigPlanner.Build(e,require).Steps.Select(s=>s.Center)),"Unstable rerun");
        e=RouteCase(2,end,at);
        var skip=new RouteRules([1],[2],false);
        Check(skip.Met(DigPlanner.Build(e,skip)),"Unwanted stone cut off target");
        e=RouteCase(3,end);
        var zone=new FieldNote(at,FieldKind.BlockedGround,62,false,"");
        e.Fields=[zone];
        p=DigPlanner.Build(e,require);
        Check(p.Steps.Length==3&&require.Met(p)&&p.Steps.All(s=>e.CanPlace(s.Center)),"Missing extra link around large exclusion");
        e.Remaining=2;
        Check(!require.Met(DigPlanner.Build(e,require)),"Exceeded charge budget");
        e=RouteCase(1,A);e.Fields=[risk with{At=new(A.X+10,A.Y),Avoid=true}];
        p=DigPlanner.Build(e,require);
        Check(require.Met(p)&&DigPlanner.Blast(p.Steps[0].Center,e.Fields[0].At)>1,"No legal off-centre landing");
        e.Fields=[risk with{At=A,Avoid=true}];
        Check(!require.Met(DigPlanner.Build(e,require)),"Impossible exclusions ignored");
        e=RouteCase(1,new Point(540,491),new Point(584,491),new Point(562,518));
        var all=new RouteRules([1,2,3],[],false);
        p=DigPlanner.Build(e,all);
        Check(all.Met(p)&&p.Steps.Length==1&&DigPlanner.Report(e,p).Rim.Count==0,"Three stone interior");
        var fork=RouteCase(1,new Point(430,500),new Point(570,493),new Point(570,506));
        fork.Readings[1]=new(1,[Pick("Premium",null,3,100)]);
        p=DigPlanner.Build(fork);
        var alt=DigPlanner.Alternative(fork,new([],[],false),p);
        Check(p.Included is [1]&&alt.Included.SequenceEqual([2,3])&&alt.Value==4,"Expensive stone masked coverage alternative");
        alt=DigPlanner.Alternative(fork,new([1],[],false),p);
        Check(alt.Included is [1],"Alternative ignored mandatory stone");
        var resumed=RouteCase(4,A,new(715,500),new(776,500),new(777,500),new(778,500));
        resumed.Placed.Add(A);resumed.PlacedRadius.Add(.85);resumed.Origin=A;resumed.Remaining=3;
        resumed.Fields=[risk with{At=new(640,500)},new(A,FieldKind.Experience,40,false,"")];
        resumed.Farm=new(){AlwaysBlock=true};
        var suffix=DigPlanner.Build(resumed,require);
        Check(suffix.Steps.Length==3&&suffix.Included.Length==5&&suffix.Decisions[0].Charge==1&&
            suffix.Steps.All(step=>DigPlanner.Blast(step.Center,new(640,500))>1)&&resumed.Placed.SequenceEqual([A])&&
            DigPlanner.Evaluate(resumed,suffix.Steps.Select(s=>s.Center).ToArray(),[1],[])?.Value==suffix.Value,"Prefix-aware alternative lost trail");
        Console.WriteLine("PASS high price vs coverage, forced stone and measured prefix with risk");
        Console.WriteLine("PASS off-centre blast, risk + skip detours, extra link, impossible path, repeat and triple hit");
    }
}
