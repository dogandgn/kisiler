namespace Kisiler;

enum StoneAction { Keep, Early, Late, Reroll, Check, Placed, Skip }
readonly record struct RuneAdvice(StoneAction Action,string Reason)
{
    static string L(string tr,string en)=>Ui.English?en:tr;
    internal string Title=>Action switch{
        StoneAction.Early=>L("Önce patlat","Take early"),StoneAction.Late=>L("Sona sakla","Save for late"),
        StoneAction.Reroll=>L("Yenilemeyi düşün","Consider reroll"),StoneAction.Check=>L("Kontrol et","Verify"),
        StoneAction.Placed=>L("Yerleştirildi","Placed"),StoneAction.Skip=>L("Geç","Skip"),_=>L("Koru","Keep")};
    internal static double Cost(SiteBonuses s,Book market){
        if(s.LiquidCost>0)return (double)s.LiquidCost;
        if(market.Old||market.Chaos<=0||!market.Items.TryGetValue("Verisium/liquid-verisium",out var quote))return 0;
        double cost=market.In(quote,UnitMode.Chaos);
        return double.IsFinite(cost)&&cost>0?cost:0;
    }
    internal static RuneAdvice For(Expedition e,DigReading book,DigDecision? decision,Book market,bool excluded=false){
        if(excluded)return new(StoneAction.Skip,L("Rotadan çıkardın","Excluded by you"));
        int slots=book.Options.Max(o=>o.Waves)+1;
        var samples=LootEntry.Average((e.Farm.Observations??[]).Where(x=>e.Farm.SlotHistory&&slots>=2&&
            x.Key=="average"&&x.Slots==slots&&!x.Regular&&x.League==market.League));
        return For(e,book,decision,market.Chaos,market.Old,Cost(e.Bonuses,market),samples);
    }
    internal static RuneAdvice For(Expedition e,DigReading book,DigDecision? decision,double chaos,bool stale,double cost=0,(int Units,decimal Mean) samples=default){
        string Row(RecipePick r)=>L("Satır ","Row ")+r.Row;
        var pick=book.Options.FirstOrDefault(o=>o.Row==decision?.Row)??book.Pick;
        if(book.PlacedRow!=null||decision?.Reason==DigReason.Placed)
            return new(StoneAction.Placed,Row(pick)+L(" · konum sabit"," · fixed position"));
        if(book.ClickedRow!=null)return new(StoneAction.Keep,Row(pick)+L(" · senin seçimin"," · manual choice"));
        var valuable=book.Options.MaxBy(o=>o.Chaos)!;
        if(chaos>0&&valuable.Chaos is double price&&price>=chaos)
            return new(StoneAction.Keep,Row(valuable)+" · "+Book.Num(price/chaos)+" Div"+(stale?L(" · eski fiyat"," · stale price"):""));
        bool outside=decision is {Charge:null};
        bool farm=e.Farm.Mode is FarmMode.Grand or FarmMode.Balanced;
        var skipped=new RuneAdvice(StoneAction.Skip,L("Mevcut rotanın dışında","Outside this route"));
        bool near=false;
        if(outside){
            if(!farm||e.DisableTransfer||e.Map?.Regular!=false||e.Remaining<2||e.Plan==null||
                decision!.Reason is DigReason.OutOfReach or DigReason.NoMatch||
                book.Id<1||book.Id>e.Stones.Length)return skipped;
            var point=e.Stones[book.Id-1].P;
            near=e.Plan.Steps.Any(s=>e.LinkDistance(s.Center,point)<=1);
            // A site-wide slot floor can justify inspecting a more distant stone.
            // Do not claim that a new route can reach it or ignore a blocked pin.
            if((!near&&e.Bonuses.MinSlots<5)||DigPlanner.Reach(e.Origin,point)>e.Remaining*e.LinkFactor+.38*e.RadiusFactor||
                e.TargetFields.Any(t=>e.Farm.Blocked(t)&&DigPlanner.Blast(t.At,point)<=e.RadiusFactor))return skipped;
        }
        if(e.Map?.Regular!=false)return new(StoneAction.Keep,Row(pick)+L(" · normal alan"," · normal site"));
        int slots=book.Options.Max(o=>o.Waves)+1;
        int minimum=e.Bonuses.MinSlots;
        if(slots<2||slots<minimum)return new(StoneAction.Check,L("Yuva sayısını yeniden okut","Rescan the slot count"));
        string Reach(string rune)=>Row(pick)+" · "+rune+" · "+decision!.SupplyWaves+L(" dalga"," waves");
        if(!e.DisableTransfer){
            string[] priorities=["Opulent","Power","Bond","Death","Time","Oath","Rebirth"];
            if(decision?.Supplies is {} rune&&priorities.Contains(rune))
                return new(StoneAction.Early,Reach(rune));
            if(decision==null)foreach(string name in priorities)
                if(book.Options.FirstOrDefault(o=>o.Rune==name) is {} source)
                    return new(StoneAction.Keep,Row(source)+" · "+name+L(" aktarabilir"," may transfer"));
        }
        bool early=decision==null||decision.Charge<=e.Initial/2;
        bool floorCandidate=minimum>=5&&slots>=minimum&&(slots<7||slots==minimum)&&
            decision?.BoostedWaves is null or 0;
        if(outside&&slots>5&&!floorCandidate)return skipped;
        if(slots>=7&&!(floorCandidate&&farm&&!e.DisableTransfer)){
            var count=slots+L(" yuva"," slots");
            if(pick.Waves>=6&&!e.DisableTransfer&&(decision==null||decision.BoostedWaves>0))
                return new(StoneAction.Late,count+(decision==null?L(" · aktarım bekle"," · await transfers"):
                    " · "+decision.BoostedWaves+L(" dalga güçlendi"," boosted waves")));
            return new(StoneAction.Keep,count+L(" · uzun karşılaşma"," · long encounter"));
        }
        // A transfer already supplied by an earlier charge does not stack.
        bool Duplicate(string? name)=>!e.DisableTransfer&&name!=null&&decision?.Charge is int now&&
            e.Plan!=null&&e.Plan.Decisions.Any(d=>d.Charge<now&&e.Readings.TryGetValue(d.Id,out var prior)&&prior.Options.Any(
                p=>p.Row==d.Row&&p.Rune==name));
        if(book.Options.FirstOrDefault(o=>!Duplicate(o.Rune)&&o.Rune is ("Opulent" or "Power" or "Bond" or "Death" or "Time" or "Oath" or "Rebirth")) is {} useful)
            return new(StoneAction.Keep,decision?.Supplies is {} current?Reach(current):
                Row(pick)+(useful.Row==pick.Row?" · "+useful.Rune:L(" · iyi rün seçeneği var"," · strong rune available")));
        bool unknown=stale||chaos<=0||book.Options.Any(o=>o.Chaos==null||o.Waves<=0||o.Rune==null);
        bool duplicate=Duplicate(pick.Rune);
        bool plannedLate=!outside&&!early&&slots<=5&&decision?.BoostedWaves==0;
        if(!e.DisableTransfer&&farm&&e.Remaining>1&&(floorCandidate||
            slots<=5&&(outside||early||duplicate||plannedLate)))
        {
            if(unknown)return new(StoneAction.Check,L("Veriyi doğrula, şimdilik koru","Verify first, keep for now"));
            string size=slots+L(" yuva"," slots")+
                (outside?near?L(" · yol yakınında"," · near route"):L(" · alan alt sınırı"," · site minimum"):
                duplicate?L(" · tekrarlı rün"," · duplicate rune"):"");
            if(plannedLate&&!duplicate&&!floorCandidate&&samples.Units==0&&e.Bonuses.RollAverage<=0)
                return new(StoneAction.Keep,size+L(" · geç aşama"," · late in chain"));
            if(!double.IsFinite(cost)||cost<=0)
                return new(StoneAction.Check,size+L(" · yenileme maliyeti eksik"," · missing reroll cost"));
            double threshold=cost+valuable.Chaos!.Value;
            if(samples.Units==0&&e.Bonuses.RollAverage<=0)
                return new(StoneAction.Check,size+L(" · ortalama eksik · başa baş "," · missing average · break-even ")+Book.Num(threshold)+" C");
            if(samples.Units>0)size+="  ·  n="+samples.Units;
            double net=(double)(samples.Units>0?samples.Mean:e.Bonuses.RollAverage)-threshold;
            return new(net>.000001?StoneAction.Reroll:StoneAction.Keep,
                size+L(" · tahmini fark "," · estimated change ")+(net>.000001?"+":"")+Book.Num(Math.Round(net,4))+" C");
        }
        if(outside)return skipped;
        if(!e.DisableTransfer&&decision?.Supplies is {} supply)
            return new(StoneAction.Keep,Reach(supply));
        if(unknown&&decision==null)return new(StoneAction.Check,L("Önce veriyi doğrula","Verify the data"));
        return new(StoneAction.Keep,Row(pick)+" · "+slots+L(" yuva"," slots"));
    }
}
