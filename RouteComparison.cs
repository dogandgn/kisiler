using static Kisiler.Style;
using System.Numerics;

namespace Kisiler;

internal sealed class FarmReport
{
    internal readonly HashSet<string> Runes=[];
    internal readonly List<string> Stops=[];
    internal readonly List<int> Links=[],Tight=[],Rim=[],RiskSteps=[],Edges=[];
    internal readonly List<int> Shifted=[];
    internal readonly List<string> Changes=[];
    internal double OffsetSum,MaxOffset;
    internal int Measured;
    internal int LateStones,Specials;
    internal double TabletRolls,UsefulRolls,PotentialRolls,LootEstimate;
    internal int UnknownPools,UnpricedMarks,UnmodelledWaves;
    internal double WaveEstimate,FlagEstimate,ExtraPower,ExtraOpulent;
    internal double MinPower,MaxPower,MinOpulent,MaxOpulent;
    internal double TotalEstimate=>LootEstimate+WaveEstimate+FlagEstimate;
    internal readonly Dictionary<Landmark,int> Counts=[];
    internal int Stones,Waves,Boosted,Chests,Fields,Flags,Entrances,Risks,Missing,MissingWaves,Charges;
    internal double Value,DoubleRolls,AverageInvestment,PeakTraction,SeedChance;
    internal int Powered,OpulentWaves;
}

static partial class DigPlanner
{
    // Rebuild first hits from both confirmed and planned centres. Placed markers
    // are no longer in Steps and their measured radii may differ from the plan.
    internal static FarmReport Report(Expedition e,DigPlan plan)
    {
        var f=e.Farm;
        var r=new FarmReport{Value=plan.Value,Stones=plan.Included.Length,Waves=plan.Waves};
        var marks=e.RouteMarks.Where(m=>Weight(m.Kind)>0).Distinct().ToHashSet();
        var notes=e.TargetFields.ToHashSet();
        int completed=0,eligible=0;
        double tablet=e.DisableTransfer?0:e.Bonuses.Extra(f);
        double chance=e.DisableTransfer?0:f.Extra(1)+tablet;
        var rolls=ExtraRunes.Empty;
        ExtraRunes.Bounds power=default,opulent=default;
        Point previous=e.Origin;
        ulong active=0;
        var names=new Dictionary<ulong,string>();
        double totalMods=0,totalFlagMods=0;
        foreach(var at in e.Placed.Concat(plan.Steps.Select(s=>s.Center))){
            double radius=r.Charges<e.Placed.Count?e.PlacedRadius[r.Charges]:e.RadiusFactor;
            int n=++r.Charges;
            var trace=new List<string>();
            if(e.Proposed.TryGetValue(n-1,out var suggested)&&n<=e.Placed.Count){
                double drift=DigFrame.Distance(at,suggested);
                r.OffsetSum+=drift;r.Measured++;r.MaxOffset=Math.Max(drift,r.MaxOffset);
                if(drift>6)r.Shifted.Add(n);
                var delta=new List<string>();
                void Compare(Point point,string title){
                    bool expected=Blast(suggested,point)<=radius,observed=Blast(at,point)<=radius;
                    if(expected!=observed)delta.Add((observed?"+":"−")+title);
                }
                for(int j=0;j<e.Stones.Length;j++){
                    var p=e.Stones[j].P;
                    if(!e.Placed.Take(n-1).Where((prev,k)=>Blast(prev,p)<=e.PlacedRadius[k]).Any())
                        Compare(p,"R"+(j+1));
                }
                foreach(var mark in marks)Compare(mark.P,MapSymbols.Short(mark.Kind));
                foreach(var note in notes.Where(t=>t.Confirmed==null))Compare(note.At,MapSymbols.Short(Landmark.Field));
                if(delta.Count>0)r.Changes.Add("#"+n+"  "+string.Join("  ",delta));
            }
            bool pending=n>e.Placed.Count;
            if(pending&&e.LinkDistance(previous,at)>.98)r.Tight.Add(n);
            if(pending&&e.NearEdge(at))r.Edges.Add(n);
            previous=at;
            void CheckRim(Point p){
                if(pending&&Blast(at,p)>SafeHit*radius&&!r.Rim.Contains(n))r.Rim.Add(n);
            }
            foreach(var m in marks.Where(m=>Blast(at,m.P)<=radius).ToArray()){
                trace.Add(MapSymbols.Short(m.Kind));marks.Remove(m);CheckRim(m.P);
                r.Counts[m.Kind]=r.Counts.GetValueOrDefault(m.Kind)+1;
                double estimate=e.Bonuses.Estimate(m.Kind);
                if(estimate>0)r.LootEstimate+=estimate;else r.UnpricedMarks++;
                if(m.Kind==Landmark.Special)r.Specials++;
                if(FieldNote.Chest(m.Kind))r.Chests++;
                if(m.Kind==Landmark.Light)r.Entrances++;
            }
            foreach(var note in notes.Where(t=>Blast(at,t.At)<=radius).ToArray()){
                notes.Remove(note);CheckRim(note.At);
                if(note.Confirmed==null&&note.Kind!=FieldKind.Other)trace.Add(note.Title);
                if(note.Risks!=0)trace.Add(FieldNote.Danger(note.Text));
                if(note.Risks!=0){r.Risks++;if(!r.RiskSteps.Contains(n))r.RiskSteps.Add(n);}
                if(note.Kind==FieldKind.RunicFlag){
                    r.Flags++;
                    totalFlagMods+=BitOperations.PopCount(active)+rolls.Count(active);
                }else r.Fields+=note.Effects.Count(t=>t.Confirmed==null&&t.Kind is not (FieldKind.Other or FieldKind.Sentry or FieldKind.Tomb)
                    &&(!t.NeedsPercent||t.Percent>0));
            }
            ulong next=active;
            var following=rolls;
            var laterPower=power;
            var laterOpulent=opulent;
            if(plan.Decisions.Any(d=>d.Charge==n&&d.Waves>0)){
                r.DoubleRolls=f.Extra(eligible);r.TabletRolls=tablet*eligible;
            }
            int newStones=0,newSources=0;
            foreach(var d in plan.Decisions.Where(d=>d.Charge==n)){
                trace.Insert(newStones,"R"+d.Id);newStones++;CheckRim(e.Stones[d.Id-1].P);
                var book=e.Readings[d.Id];
                var pick=book.Options.FirstOrDefault(p=>p.Row==d.Row)??book.Pick;
                if(pick.Chaos==null)r.Missing++;
                if(pick.Waves==0)r.MissingWaves++;
                r.PeakTraction=Math.Max(r.PeakTraction,f.TractionBonus(completed));
                var own=WaveRunes.Local(pick);
                if(pick.Waves>=6&&(own.Length==0?active!=0:own.Any(o=>(active&~o)!=0)))r.LateStones++;
                for(int i=0;i<pick.Waves;i++){
                    ulong local=i<own.Length?own[i]:0;
                    ulong added=active&~local;
                    if(added!=0){
                        r.Boosted++;
                        foreach(var (bit,name) in names)if((added&bit)!=0)r.Runes.Add(name);
                    }
                    if(((local|active)&(ulong)Transfer.Power)!=0)r.Powered++;
                    if((added&(ulong)Transfer.Opulent)!=0)r.OpulentWaves++;
                    double net=own.Length==0?0:rolls.Count(local|active);
                    if(own.Length==0&&eligible>0&&chance>0)r.UnmodelledWaves++;
                    if(own.Length!=0){
                        if(((local|active)&(ulong)Transfer.Power)==0){
                            r.ExtraPower+=rolls.Chance(2);r.MinPower+=power.Low;r.MaxPower+=power.High;
                        }
                        if(((local|active)&(ulong)Transfer.Opulent)==0){
                            r.ExtraOpulent+=rolls.Chance(0);r.MinOpulent+=opulent.Low;r.MaxOpulent+=opulent.High;
                        }
                    }
                    r.UsefulRolls+=net;
                    r.PotentialRolls+=chance*eligible;
                    totalMods+=BitOperations.PopCount(local|active)+net;
                }
                ulong supply=Buff(pick.Rune);
                if(!e.DisableTransfer&&supply!=0){
                    next|=supply;newSources++;names[supply]=pick.Rune!;
                    if(chance>0){
                        var candidates=ExtraRunes.Pool(pick);
                        if(candidates==0)r.UnknownPools++;
                        following=following.Add(candidates,chance);
                        laterPower=laterPower.Add(candidates,(ulong)Transfer.Power,chance);
                        laterOpulent=laterOpulent.Add(candidates,(ulong)Transfer.Opulent,chance);
                    }
                }
            }
            completed+=newStones;eligible+=newSources;active=next;rolls=following;
            power=laterPower;opulent=laterOpulent;
            if(trace.Count==0)r.Links.Add(n);
            r.Stops.Add(trace.Count==0?(Ui.English?"Link":"Bağlantı"):string.Join(" · ",trace));
        }
        r.WaveEstimate=r.Waves*(double)e.Bonuses.WaveValue;
        r.FlagEstimate=r.Flags*(double)e.Bonuses.FlagValue;
        r.AverageInvestment=r.Waves>0?f.PerModifier*totalMods/r.Waves:0;
        if(e.Map!.Regular&&r.Flags>0)r.SeedChance=f.SeedChance(totalFlagMods/r.Flags);
        return r;
    }
}

internal sealed class RouteComparison:FarmDialog
{
    internal readonly DigPlan Selected;
    internal readonly DigPlan? Alternative;
    internal RouteComparison(Control owner,Expedition e,DigPlan plan,DigPlan? other,int width=734,int dialogHeight=706)
        :base(owner,L("Rota karşılaştırması","Route comparison"),
            FarmProfile.Title(e.Farm.Mode)+L("   ·   Fiyat yalnızca bilinen tarifleri içerir.","   ·   Price includes quoted recipes only."),width,dialogHeight)
    {
        Selected=plan;Alternative=other;
        var a=DigPlanner.Report(e,plan);
        var b=other==null?null:DigPlanner.Report(e,other);
        int w=wide-48,left=(int)(w*.40),col=(w-left)/2;
        int line=0;
        void Row(string label,Func<FarmReport,string> value,int h=34,bool head=false){
            if(!head){
                int Need(string text,int size,Font face)=>(int)Math.Ceiling(TextRenderer.MeasureText(text,face,new Size(S(size),int.MaxValue),TextFormatFlags.WordBreak).Height/scale)+8;
                h=Math.Max(h,Math.Max(Need(label,left-18,Font),Math.Max(Need(value(a),col-11,Font),b==null?0:Need(value(b),col-11,Font))));
            }
            var panel=new Panel{BackColor=head?C("27443e"):line++%2==0?C("202627"):C("191f20")};
            Add(page,panel,14,y,w,h);
            LabelAt(panel,label,10,0,left-14,h,head?Mint:Sub,head?3:0);
            LabelAt(panel,head?L("Seçili rota","Selected"):value(a),left,0,col-7,h,Mint,head?3:1);
            LabelAt(panel,head?L("Alternatif","Alternative"):b==null?"—":value(b),left+col,0,col-7,h,Light,head?3:1);
            y+=h;
        }
        Section("summary",L("Rota","Route"));
        Row(L("Harita özeti","Map summary"),_=>"",36,true);
        Row(L("Tarif değeri","Recipe value"),r=>r.Missing==r.Stones?"—":Book.Num(r.Value)+" C"+(r.Missing>0?" *":""));
        Row(L("Taş / patlayıcı","Stones / charges"),r=>r.Stones+" / "+r.Charges);
        Row(L("Toplam dalga","Total waves"),r=>r.Waves+(r.MissingWaves>0?"+":""));
        Row(L("Aktarım alan dalga","Waves gaining a rune"),r=>r.Boosted.ToString());
        Row(L("Aktarılan rünler","Runes passed on"),r=>r.Runes.Count==0?"—":string.Join(", ",r.Runes),39);
        Row(L("Power etkili dalga","Waves with Power"),r=>r.Powered.ToString());
        Row(L("Sandık / yeraltı girişi","Chests / entrances"),r=>r.Chests+" / "+r.Entrances);
        Row(L("Etki / runik bayrak","Effects / Runic flags"),r=>r.Fields+" / "+r.Flags);
        string Numbers(List<int> ns)=>ns.Count==0?"—":"#"+string.Join(", ",ns);
        Row(L("Aktarım alan 7+ yuvalı taş","Boosted 7+ slot stones"),r=>r.LateStones.ToString());
        Row(L("Özel mekanikler","Special encounters"),r=>r.Specials.ToString());
        if(a.Missing>0||b?.Missing>0){
            LabelAt(page,L("* Fiyatı bilinmeyen tarifler toplama katılmadı.","* Unpriced recipes excluded from totals."),22,y,w-16,35,Gold,0);y+=37;
        }
        if(!e.Map!.Regular){
            var opulent=plan.Decisions.FirstOrDefault(d=>d.Supplies=="Opulent"&&d.SupplyWaves>0);
            bool available=e.Readings.Values.Any(x=>x.Options.Any(p=>p.Rune=="Opulent"));
            string status=e.DisableTransfer?L("Rün aktarımı kapalı.","Rune transfer disabled."):
                opulent!=null?$"Opulent   ·   R{opulent.Id}   ·   #{opulent.Charge}   ·   {opulent.SupplyWaves}"+L(" sonraki dalga"," subsequent waves"):
                a.Runes.Contains("Opulent")?L("Önceden yerleştirilen Opulent rünü etkin.","A previously placed Opulent rune is active."):
                available?L("Opulent seçeneği var. Bu rotada sonraki dalgalara ulaşmıyor.","Opulent is available but does not reach later waves on this route."):
                L("Okunan tariflerde aktarılabilir Opulent yok.","No transferable Opulent in scanned recipes.");
            LabelAt(page,status,22,y,w-16,43,opulent!=null?Mint:Gold,3);y+=46;
        }
        Section("targets",L("Ganimet","Loot"));
        Row(L("İlk kez kapsanan hedef","First hits"),_=>"",36,true);
        foreach(var kind in MapSymbols.Order.Where(k=>k!=Landmark.Field&&k!=Landmark.Golden&&k!=Landmark.Violet)){
            string Detail(FarmReport report){
                int count=report.Counts.GetValueOrDefault(kind);
                double amount=e.Bonuses.Estimate(kind)*count;
                return count+(amount>0?"   ·   ≈ "+Book.Num(amount)+" C":"");
            }
            Row(MapSymbols.Short(kind),Detail);
        }
        string Estimate(double amount)=>amount>0?"≈ "+Book.Num(amount)+" C":"—";
        Row(L("Harita hedefleri","Map targets"),r=>Estimate(r.LootEstimate));
        Row(L("Canavar dalgaları","Monster waves"),r=>r.Waves+"   ·   "+Estimate(r.WaveEstimate));
        Row(L("Runik bayraklar","Runic flags"),r=>r.Flags+"   ·   "+Estimate(r.FlagEstimate));
        Row(L("Kişisel ganimet tahmini","Personal loot estimate"),r=>Estimate(r.TotalEstimate));
        Row(L("Tarif + tahmini ganimet","Recipes + estimated loot"),r=>r.TotalEstimate>0?Estimate(r.Value+r.TotalEstimate):"—");
        Row(L("Fiyatı eksik tarif","Unpriced recipe"),r=>r.Missing.ToString());
        Row(L("Tahminsiz hedef / dalga / bayrak","Unvalued target / wave / flag"),r=>
            r.UnpricedMarks+" / "+(e.Bonuses.WaveValue==0?r.Waves:0)+" / "+(e.Bonuses.FlagValue==0?r.Flags:0),44);
        LabelAt(page,L("Her hedef bir kez sayılır. Kendi ortalamalarını Farm hedefi → Ganimet bölümüne girebilirsin. Bu tutarlar tarif değerinden ayrı tutulur.",
            "Targets count once. Enter your averages under Farming goal → Loot. These amounts are separate from recipe prices."),22,y+6,w-16,62,Sub,0);y+=74;
        Section("limits",L("Yerleşim","Placement"));
        string SizeNote(double factor,bool manual)=>factor.ToString("0.##×")+
            (manual?L(" · elle"," · manual"):L(" · otomatik"," · auto"));
        Row(L("Yerleştirme menzili","Placement range"),_=>SizeNote(e.LinkFactor,e.Bonuses.PlacementRange>0));
        Row(L("Patlama yarıçapı","Blast radius"),_=>SizeNote(e.RadiusFactor,e.Bonuses.ExplosiveRadius>0));
        Row(L("Patlayıcı numaraları","Charge numbers"),_=>"",36,true);
        if(e.Placed.Count>0)Row(L("Öneriyle karşılaştırılan","Compared to plan"),r=>r.Measured+" / "+e.Placed.Count);
        if(a.Measured>0){
            Row(L("Ort. / en büyük sapma","Avg. / peak offset"),r=>Book.Num(r.OffsetSum/r.Measured)+" / "+Book.Num(r.MaxOffset)+" px");
            Row(L("6 px üzeri sapma","Offset over 6 px"),r=>Numbers(r.Shifted));
            Row(L("Kapsam değişimi","Coverage changes"),r=>r.Changes.Count==0?"—":string.Join("\n",r.Changes));
            LabelAt(page,L("TAB koordinatında ölçülür. − Beklenen hedef dışarıda. + Yeni hedef içeride. Gerçek ganimeti oyunda kontrol et.",
                "In TAB coordinates. − Expected hit missed. + New hit. Check the actual reward in game."),22,y,w-16,52,Sub,0);y+=55;
        }
        Row(L("Riskli patlamalar","Blasts with risks"),r=>Numbers(r.RiskSteps),42);
        Row(L("Kapsama sınırında","Near blast rim"),r=>Numbers(r.Rim),42);
        Row(L("Bağlantı sınırında","Near link limit"),r=>Numbers(r.Tight),42);
        Row(L("Boş bağlantılar","Empty links"),r=>r.Links.Count==0?"0":r.Links.Count+"   ·   #"+string.Join(", ",r.Links),48);
        Row(L("Harita çizgisine yakın","Near map contour"),r=>Numbers(r.Edges),42);
        Row(L("Zemin engeli","Terrain exclusions"),_=>e.Terrain.Length.ToString());
        LabelAt(page,L("Bağlantılar bir sonraki hedefe ulaşmayı sağlar. Kapsama %90’ı, bağlantı %98’i aşınca işaretlenir.",
            "Links bridge gaps. Warnings start above 90% blast radius or 98% link range."),22,y+6,w-16,56,Sub,0);y+=66;
        LabelAt(page,L("Harita çizgisi bir ipucudur. Yeşil halkayı oyunda kontrol et. Engel varsa + Etki → Yerleştirilemez zemin ile işaretle.",
            "Map contours are hints. Check the green circle in game. Mark invalid positions with + Effect → Blocked ground."),22,y,w-16,55,Gold,0);y+=62;
        Row(L("İlk kapsanan hedefler","First hits"),_=>"",36,true);
        for(int index=0;index<Math.Max(a.Charges,b?.Charges??0);index++)
            Row("#"+(index+1)+(index<e.Placed.Count?L("   ·   Yerleşti","   ·   Placed"):""),
                r=>index<r.Stops.Count?r.Stops[index]:"—",31);
        Section("bonus",L("Pasifler","Passives"));
        Row(L("Rün ve alan etkileri","Runes and area"),_=>"",36,true);
        Row("Double or Nothing",_=>AtlasTree.TransferLabel(e.Farm));
        if(e.LocalTransferOff.HasValue&&e.DisableTransfer!=(e.Farm.Transfer==Propagation.Nothing))
            Row(L("Bu alanda aktarım","Transfer in this area"),_=>e.DisableTransfer?L("Kapalı","Off"):L("Açık","On"));
        Row("Calculated Investment",_=>e.Farm.Investment==Investment.None?"—":e.Farm.Investment.ToString());
        if(e.Farm.Traction)Row(L("En yüksek canavar nadirliği¹","Peak added monster rarity¹"),r=>"+"+r.PeakTraction+"%");
        if(!e.DisableTransfer&&e.Farm.Transfer==Propagation.Double)
            Row(L("Son taşa ek aktarım¹","Extra rolls to final stone¹"),r=>Book.Num(r.DoubleRolls));
        if(!e.DisableTransfer&&e.Bonuses.RunicChance>0)
            Row(L("Tablet · son taşa ek aktarım¹","Tablet · extra rolls to last stone¹"),r=>Book.Num(r.TabletRolls));
        if(!e.DisableTransfer&&(e.Farm.Transfer==Propagation.Double||e.Bonuses.RunicChance>0)){
            Row(L("Ek şans · taş başına","Extra chance per source"),_=>Book.Num(100*(e.Farm.Extra(1)+e.Bonuses.Extra(e.Farm)))+"%");
            Row(L("Dalga başına ek deneme¹","Extra rolls per wave¹"),r=>r.Waves==0?"—":"≈ "+Book.Num(r.PotentialRolls/r.Waves));
            Row(L("Dalga başına yeni rün¹","New runes per wave¹"),r=>r.Waves==0?"—":"≈ "+Book.Num(r.UsefulRolls/r.Waves));
            string Range(double lo,double hi,double mean)=>Math.Abs(lo-hi)<1e-7?Book.Num(lo):
                Book.Num(lo)+" – "+Book.Num(hi)+(e.Farm.KnownRunesOnly?"":"  (≈ "+Book.Num(mean)+")");
            Row(L("Ek Power · beklenen dalga¹","Added Power · expected waves¹"),r=>Range(r.MinPower,r.MaxPower,r.ExtraPower),48);
            Row(L("Ek Opulent · beklenen dalga¹","Added Opulent · expected waves¹"),r=>Range(r.MinOpulent,r.MaxOpulent,r.ExtraOpulent),48);
            Row(L("Model dışı dalga","Unmodelled waves"),r=>r.UnmodelledWaves.ToString());
            Row(L("Ek rünlerin rotaya etkisi","Extra rune scoring"),_=>e.Farm.KnownRunesOnly?
                L("Yalnızca bilgi","Report only"):L("Tahmin puanlanır","Estimate scored"));
            Row(L("Havuzu bilinmeyen taş","Sources with unknown pool"),r=>r.UnknownPools.ToString());
        }
        if(e.Farm.PerModifier>0)
            Row(e.Farm.Investment==Investment.Experience?L("Ort. XP artışı¹","Avg. XP bonus¹"):L("Ort. eşya miktarı artışı¹","Avg. item quantity bonus¹"),
                r=>r.Waves==0?"—":"+"+Book.Num(r.AverageInvestment)+"%");
        if(e.Farm.Investment==Investment.Power)
            Row(L("Power şansı olan dalga¹","Waves eligible for Power¹"),r=>(r.Waves-r.Powered)+" × 25%");
        if(e.Map!.Regular&&e.Farm.Seeds)
            Row(L("Sown Seeds · ort. artış¹","Sown Seeds · avg. bonus¹"),r=>r.Flags==0?"—":"+"+Book.Num(r.SeedChance)+"%");
        if(e.Map.Regular&&e.Farm.LogbookNodes>0)
            Row(L("Logbook miktarı¹","Logbook quantity¹"),r=>r.Flags==0?"—":"+"+5*e.Farm.LogbookNodes+"%");
        if(!e.Map.Regular&&e.Farm.Quest)
            Row("The Quest Continues",_=>L("+1 seviye  ·  en çok 3 etki","+1 level  ·  up to 3 mods"),48);
        if(!e.Map.Regular&&e.Farm.Biome!=OceanBiome.None)
            Row("Cultivate the Sea",_=>e.Farm.Biome+(e.Farm.BiomeAdept?" Adept":""));
        if(!e.Map.Regular&&e.AreaDuplicates)
            Row(L("Alan etkisi","Area modifier"),_=>L("Runik canavar kopyası","Runic duplication"),46);
        if(e.Bonuses.TwinsChance>0){
            double copies=e.Bonuses.Twins(e.Farm);
            int whole=(int)copies;
            Row("of Twins   ·   "+Book.Num(100*copies)+"%",_=>whole+L(" kesin"," guaranteed")+
                (copies>whole?L("  ·  ek %","  ·  extra ")+Book.Num(100*(copies-whole))+(Ui.English?"%":""):""),47);
            if(e.AreaDuplicates)Row(L("Kopya hesabı","Duplication"),_=>L("Yüksek olan geçerli","Higher value used"));
        }
        if(e.Bonuses.Pressure(e.Farm) is >0 and var mods)
            Row("Evolutionary Pressure",_=>L("Nadirlik +","Rarity +")+mods+L("% · Etkinlik +","% · Effect +")+2*mods+"%",48);
        if(e.Farm.Master==AtlasMaster.Jado&&e.Bonuses.Factor(e.Farm)>1)
            Row("Partial Translations",_=>"+"+e.Bonuses.TabletEffect+"%");
        var site=e.Bonuses;
        if(site.AdjustedTablets)Row(L("Tablet girişi","Tablet input"),_=>L("Artış dahil","Already adjusted"));
        else if(e.Farm.Master==AtlasMaster.Hilda&&e.Farm.Inscriptions)
            Row("Ancient Inscriptions",_=>site.TabletTypes+" × 8%   ·   +"+(site.TabletTypes*8)+"%");
        if(e.Farm.BreedingActive)Row("Breeding Season",_=>L("Nadir +%15 · Ek mod +%25","Rare +15% · Mods +25%"),48);
        double tabletScale=site.Factor(e.Farm);
        int pressure=site.Pressure(e.Farm);
        void Modifier(string tr,string en,double amount){
            if(amount>0)Row(L(tr,en),_=>"+"+Book.Num(amount)+"%");
        }
        Modifier("Alan · eşya miktarı","Area item quantity",site.ItemQuantity);
        Modifier("Alan · eşya nadirliği","Area item rarity",site.ItemRarity+tabletScale*site.TabletItemRarity);
        Modifier("Canavardan eşya miktarı","Monster item quantity",site.MonsterQuantity);
        Modifier("Canavardan eşya nadirliği","Monster item rarity",site.MonsterRarity+pressure);
        Modifier("Canavar nadirliği","Monster rarity",site.MonsterTier+tabletScale*site.TabletTier);
        Modifier("Etkinlik","Effectiveness",site.Effectiveness+2*pressure+tabletScale*site.TabletEffectiveness);
        Modifier("Nadir canavar sayısı","Rare monsters",site.RareBonus(e.Farm));
        Modifier("Büyülü canavar sayısı","Magic monsters",site.MagicCount);
        Modifier("Grup büyüklüğü","Pack size",site.PackSize);
        Modifier("Nadir canavar ek mod şansı","Rare monster modifier chance",site.RareModifiers(e.Farm));
        Modifier("Sandık eşya miktarı","Chest item quantity",site.Chests);
        Modifier("Çift sandık içeriği","Double contents",site.DoubleChest);
        if(e.Map.Regular)Modifier("Tablet · Logbook","Tablet · Logbooks",site.Logbooks*tabletScale);
        LabelAt(page,L("¹ Aralık, bilinen tariflerde ek rünün seçilme ihtimaline göre değişen beklenen dalga sayısıdır. Yaklaşık değerler eşit şans varsayar. Aktarım sonraki patlamada başlar.",
            "¹ Ranges show expected waves across possible rune choices in known recipes. Approximate values assume equal odds. Transfer starts on the next blast."),22,y+6,w-16,82,Sub,0);
        y+=94;
        if(e.Map is {Regular:false}&&owner is ExpeditionWindow window){
            Section("advice",L("Taş önerileri","Stone advice"));
            var economy=window.Economy;
            LabelAt(page,L("Seçili rota  ·  taş önerileri","Selected route  ·  stone advice"),22,y,w-16,33,Mint,3);y+=35;
            double cost=RuneAdvice.Cost(e.Bonuses,economy);
            string info=cost>0?Book.Num(cost)+" C"+(site.LiquidCost>0?L(" (elle)"," (manual)"):L(" (piyasa)"," (market)")):L("Güncel fiyat yok","No live price");
            LabelAt(page,"Liquid Verisium   ·   "+info,22,y,w-16,27,Gold,3);y+=30;
            string result=site.RollAverage>0?L("Ortalama ","Average ")+Book.Num((double)site.RollAverage)+L(" C üzerinden fark hesaplanır."," C is used to calculate net change."):
                L("Başa baş tutarı en değerli tarif ve tek yenileme maliyetinin toplamıdır.","Break-even is the best current recipe plus one reroll.");
            if(e.Farm.SlotHistory)result=L("n, bu ligde aynı yuva sayısıyla kaydettiğin yenileme adedidir. Kayıt yoksa genel ortalama kullanılır.",
                "n counts rerolls at the same slot count in this league. Otherwise the general average applies.");
            if(cost<=0)result=L("Maliyeti Farm hedefi → Ganimet bölümünden girebilirsin.","Enter the cost in Farming goal → Loot.");
            LabelAt(page,result,22,y,w-16,46,Sub,0);y+=48;
            LabelAt(page,L("Rota dışındaki taşta önce erişimi kontrol et. Yenilenen sonuç kilitlenir. F7 ile tekrar okut ve oyundaki satırı seç.",
                "Check reach before rerolling off-route. The result locks. Rescan with F7 and select the in-game row."),22,y,w-16,54,Gold,0);y+=56;
            foreach(var d in plan.Decisions.OrderBy(t=>t.Charge??int.MaxValue).ThenBy(t=>t.Id)){
                var advice=RuneAdvice.For(e,e.Readings[d.Id],d,economy,window.IsExcluded(d.Id));
                int reasonHeight=TextRenderer.MeasureText(advice.Reason,Font,new Size(S(w-269),int.MaxValue),TextFormatFlags.WordBreak).Height;
                int height=Math.Max(wide<630?59:44,(int)Math.Ceiling(reasonHeight/scale)+10);
                var panel=new Panel{BackColor=line++%2==0?C("202627"):C("191f20")};
                Add(page,panel,14,y,w,height);
                LabelAt(panel,"R"+d.Id+(d.Charge==null?"":"  ·  #"+d.Charge),10,0,88,height,Light,3);
                LabelAt(panel,advice.Title,102,0,144,height,advice.Action is StoneAction.Reroll or StoneAction.Check?Gold:Mint,3);
                LabelAt(panel,advice.Reason,250,0,w-260,height,Sub,0);y+=height;
            }
            y+=8;
        }
        CompleteSections();
        Cancel(L("Kapat","Close"),wide-135);
        if(b!=null){
            var choose=ActionButton("choose",L("Alternatifi seç","Use alternative"),wide-329,183,true);
            choose.DialogResult=DialogResult.OK;
            choose.Click+=(_,_)=>Finish(DialogResult.OK);
        }else LabelAt(footer,L("Farklı bir rota bulunamadı.","No distinct alternative available."),22,9,wide-183,43,Sub,0);
        Shown+=(_,_)=>((Control)CancelButton!).Focus();
    }
}
