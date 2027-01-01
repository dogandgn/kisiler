namespace Kisiler;

static partial class DigPlanner
{
    // Inscription 1 and 2 apply to the first wave. The remaining inscriptions
    // become active one by one. Only expand an exact, unambiguous recipe.
    static class WaveRunes
    {
        static readonly Dictionary<(string Name,int Quantity),ulong[]> profiles=Vision.Combinations
            .GroupBy(r=>(r.Name.ToUpperInvariant(),r.Quantity)).Where(g=>g.Count()==1)
            .ToDictionary(g=>g.Key,g=>{
                var runes=g.First().Runes.Split(' ',StringSplitOptions.RemoveEmptyEntries);
                ulong mask=Buff(runes[0]);
                return runes.Skip(1).Select(r=>mask|=Buff(r)).ToArray();
            });
        internal static ulong[] Local(RecipePick p)=>
            p.Hit.Quantity is int n&&profiles.TryGetValue((p.Name.ToUpperInvariant(),n),out var waves)&&
                waves.Length==p.Waves?waves:[];
        internal static int Added(RecipePick p,ulong incoming){
            if(incoming==0||p.Waves<=0)return 0;
            var own=Local(p);
            return own.Length==0?p.Waves:own.Count(mask=>(incoming&~mask)!=0);
        }
    }
    internal static int ExtraWaves(RecipePick p,string? rune)=>WaveRunes.Added(p,Buff(rune));

    // The geometry search already priced each book's default row. Carry just
    // the difference and the non-monetary preferences for each possible chain.
    sealed record RowPath(ulong Active,ulong Incoming,double Delta,double TransferGain,double FieldDelta,
        RowPath? Previous=null,int Id=0,RecipePick? Pick=null,int Eligible=0,int Prior=0,ExtraRunes? Rolls=null,ExtraRunes? PriorRolls=null)
    {
        internal void Apply(RecipePick[] picks){
            for(var p=this;p?.Pick!=null;p=p.Previous)picks[p.Id-1]=p.Pick;
        }
    }
    sealed class RowSet
    {
        internal readonly RowPath[] Paths;
        internal readonly RowPath Best;
        internal readonly ulong Possible;
        internal readonly int Completed;
        internal readonly double Potential;
        internal RowSet(RowPath[] paths,int completed)
        {
            Completed=completed;
            Paths=paths;
            Best=paths.MaxBy(p=>p.Delta)!;
            // Competing rows in one book can never supply both runes.
            foreach(var path in paths){
                Possible|=path.Active;
                Potential=Math.Max(Potential,path.Delta-Best.Delta+Math.Min(1,GrandRows.WeightOf(path.Active)*2));
            }
        }
    }

    sealed class GrandRows
    {
        readonly record struct Option(RecipePick Pick,ulong Adds,double UtilityDelta,int FieldWaves,ulong[] Local,ulong Pool);
        readonly Option[][] options;
        readonly bool regular;
        readonly double chance;
        readonly ExtraRunes initial=ExtraRunes.Empty;
        readonly Dictionary<(ExtraRunes Previous,ulong Pool),ExtraRunes> pools=[];
        ExtraRunes Add(ExtraRunes previous,ulong pool){
            if(chance==0||pool==0)return previous;
            if(pools.TryGetValue((previous,pool),out var result))return result;
            result=previous.Add(pool,chance);
            if(pools.Count<16384)pools[(previous,pool)]=result;
            return result;
        }
        readonly FarmProfile farm;
        readonly int placedCount,placedEligible;
        // Local to this search. Different routes through empty links often
        // reach the same set of stones with exactly the same modifiers.
        readonly Dictionary<(RowSet Previous,TargetMask Group,double Monsters,int Flags),RowSet> cache=[];
        const int MaxPaths=32,MaxCachedGroups=4096;

        internal GrandRows(Expedition e,bool preferPrice=false)
        {
            regular=e.Map!.Regular;
            farm=e.Farm;
            chance=e.DisableTransfer||farm.KnownRunesOnly?0:farm.Extra(1)+e.Bonuses.Extra(farm);
            var placed=e.Stones.Select(s=>e.Placed.Where((p,i)=>Blast(p,s.P)<=e.PlacedRadius[i]).Any()).ToArray();
            options=new Option[e.Stones.Length][];
            for(int i=0;i<options.Length;i++){
                var book=e.Readings[i+1];
                var baseline=book.Pick;
                if(placed[i]){
                    placedCount++;
                    if(chance>0)initial=Add(initial,ExtraRunes.Pool(baseline));
                    if(!e.DisableTransfer&&Buff(baseline.Rune)!=0)placedEligible++;
                }
                double Value(RecipePick p)=>e.OfferValue(p);
                Option Make(RecipePick p)=>new(p,e.DisableTransfer?0UL:Buff(p.Rune),Value(p)-Value(baseline),
                    FieldWaves(p)-FieldWaves(baseline),WaveRunes.Local(p),chance>0?ExtraRunes.Pool(p):0);
                // When the user compares priced recipes, keep the largest known
                // payout on each stone. Resolve ties using the same chain model.
                var highest=book.Options.MaxBy(p=>p.Chaos)!;
                bool protect=highest.DivineRate>0&&highest.Chaos>=highest.DivineRate;
                bool priceOnly=preferPrice&&!regular||farm.Mode==FarmMode.Currency||protect;
                bool automatic=(priceOnly||e.Bonuses.WaveValue>0||!e.DisableTransfer||farm.Mode!=FarmMode.Balanced||farm.Investment!=Investment.None||farm.Traction)
                    &&book.ClickedRow==null&&book.PlacedRow==null&&!placed[i];
                double? floor=automatic&&priceOnly?highest.Chaos:null;
                List<Option> choices=[];
                if(floor==null||baseline.Chaos==floor)choices.Add(Make(baseline));
                if(automatic){
                    foreach(var p in book.Options){
                        if(p.Row==baseline.Row)continue;
                        if(floor!=null?p.Chaos!=floor:p.Waves<=0)continue;
                        // A missing market quote does not invalidate an observed
                        // transfer. Keep the unknown-price penalty and never quote
                        // a speculative payout. Currency/Divine floors still win.
                        if(baseline.Chaos.HasValue&&!p.Chaos.HasValue&&
                            (e.DisableTransfer||Buff(p.Rune)==0))continue;
                        choices.Add(Make(p));
                    }
                }
                options[i]=choices.ToArray();
            }
        }

        // Relative routing preferences, not multipliers or currency quotes.
        // A bit can contribute only once, no matter how often it is supplied.
        internal static double WeightOf(ulong active)
        {
            var mask=(Transfer)active;
            double W(Transfer rune,double weight)=>(mask&rune)!=0?weight:0;
            var other=W(Transfer.Opulent,.52)+W(Transfer.Bond,.18)
                +W(Transfer.Time,.115)+W(Transfer.Death,.16)+W(Transfer.Rebirth,.09)
                +W(Transfer.Wisdom,.06)+W(Transfer.Oath,.15)+W(Transfer.Soul,.05);
            // Power upgrades the other modifiers. This is a small preference
            // for combining them, not a measured percentage of item drops.
            return other+W(Transfer.Power,.17+.15*other);
        }
        static readonly double[] weights=Enumerable.Range(0,512).Select(i=>WeightOf((ulong)i)).ToArray();
        double Weight(ulong mask){
            int bits=(int)(mask&511);
            double w=weights[bits];
            if(farm.Mode==FarmMode.Experience&&(mask&(ulong)Transfer.Wisdom)!=0)
                w+=(mask&(ulong)Transfer.Power)!=0?.65:.4;
            if(farm.Investment==Investment.Power&&(mask&(ulong)Transfer.Power)==0)
                w+=.25*(weights[bits|(int)Transfer.Power]-weights[bits]);
            return w;
        }
        double RuneScore(ulong incoming,Option option,RowSet before,ExtraRunes rolls)
        {
            int n=FieldWaves(option.Pick);
            if(n==0)return 0;
            double local=0,extra=0,modifiers=0,distinct=0,useful=0,priority=0;
            const ulong preferred=(ulong)(Transfer.Opulent|Transfer.Power|Transfer.Bond|Transfer.Death|Transfer.Oath);
            for(int wave=0;wave<n;wave++){
                ulong own=wave<option.Local.Length?option.Local[wave]:0;
                ulong known=own|incoming;
                double self=Weight(own),baseWeight=Weight(known);
                local+=self;
                extra+=baseWeight-self;
                distinct+=System.Numerics.BitOperations.PopCount(incoming&~own);
                priority+=System.Numerics.BitOperations.PopCount(incoming&~own&preferred);
                modifiers+=System.Numerics.BitOperations.PopCount(known);
                if(chance<=0||option.Local.Length==0)continue;
                useful+=rolls.Count(known);
                // Include synergy from different earlier rolls only when
                // neither partner is already present on this wave.
                for(ulong bits=rolls.Remaining(known);bits!=0;bits&=bits-1){
                    int index=System.Numerics.BitOperations.TrailingZeroCount(bits);
                    ulong bit=1UL<<index;
                    double single=Weight(known|bit);
                    extra+=rolls.Chance(index)*(single-baseWeight);
                    const ulong power=(ulong)Transfer.Power;
                    if(bit!=power&&(known&power)==0&&rolls.WithPower(index)>0)
                        extra+=rolls.WithPower(index)*(Weight(known|bit|power)-single-Weight(known|power)+baseWeight);
                }
            }
            distinct+=useful;
            modifiers+=useful;
            double exposure=.3+.24*n;
            // Reward a long recipient only for modifiers that actually reach
            // it. Index alone has no value and a duplicate adds no exposure.
            bool grand=!regular&&farm.Mode==FarmMode.Grand;
            bool chain=grand||(!regular&&farm.Mode==FarmMode.Balanced);
            double diversity=grand?Math.Min(4,distinct/n):chain?Math.Min(3,priority/n):0;
            double late=n>=6?.85+.18*(n-6)+.22*diversity:0;
            if(grand){
                // Grand favours actual downstream exposure. Score Opulent
                // only on waves which don't already have it locally.
                extra+=.038*distinct;
                if((incoming&(ulong)Transfer.Opulent)!=0)
                    for(int i=0;i<n;i++)
                        if(i>=option.Local.Length||(option.Local[i]&(ulong)Transfer.Opulent)==0)
                            extra+=.11;
                if(n>=6&&distinct>0)late+=.12*Math.Min(3,distinct/n);
            }
            // Only actual later waves receiving a new modifier earn this
            // preference. A last stop or a second copy cannot farm the bonus.
            if(chain)extra+=.025*priority;
            double runes=(regular?.5:1)*farm.ChainWeight*(local*exposure+extra*Math.Min(3.6,exposure+late))/n;
            double bonus=farm.TractionBonus(before.Completed)*.00045*n;
            // A known wave has farming value even without a market price.
            // Prefer long recipients for distinct inherited effects. None of
            // this is added to the displayed recipe total.
            if(grand)bonus+=.025*n+.018*priority+(n>=6?.022*distinct:0);
            double per=farm.Investment switch{
                Investment.Experience=>farm.Mode==FarmMode.Experience?.0025:.00065,
                Investment.Quantity=>farm.Mode==FarmMode.Currency?.005:.003,_=>0};
            bonus+=farm.PerModifier*(modifiers)*per;
            bonus+=useful*.018;
            if(farm.Mode==FarmMode.Safe)
                bonus-=.016*(modifiers)*(farm.Strategy==Strategy.Impact?.8:1);
            return runes+bonus;
        }

        internal RowSet Start(ulong placed)=>new([new(placed,placed,0,0,0,Eligible:placedEligible,Rolls:initial)],placedCount);
        internal RowSet Append(RowSet rows,IReadOnlyList<int> ids,double monsters,int flags=0)
        {
            if(!regular||!farm.Seeds)flags=0;
            if(ids.Count==0&&flags==0)return rows;
            TargetMask group=0;
            foreach(int id in ids)group|=TargetMask.Bit(id-1);
            var key=(rows,group,monsters,flags);
            if(cache.TryGetValue(key,out var saved))return saved;
            var paths=rows.Paths;
            if(flags!=0){
                paths=paths.Select(p=>{
                    double gain=flags*farm.FlagBonus(System.Numerics.BitOperations.PopCount(p.Active)+p.Rolls!.Count(p.Active));
                    return p with{Delta=p.Delta+gain,FieldDelta=p.FieldDelta+gain};
                }).ToArray();
            }
            for(int i=0;i<ids.Count;i++){
                int id=ids[i];
                var next=new Dictionary<(ulong Active,ulong Incoming,int Sources,int Prior,ExtraRunes Rolls,ExtraRunes? Past),RowPath>();
                foreach(var previous in paths){
                    // Freeze the incoming runes throughout a shared explosion.
                    ulong incoming=i==0?previous.Active:previous.Incoming;
                    int prior=i==0?previous.Eligible:previous.Prior;
                    var past=(i==0?previous.Rolls:previous.PriorRolls)!;
                    foreach(var option in options[id-1]){
                        ulong active=previous.Active|option.Adds;
                        int suppliers=previous.Eligible+(chance>0&&option.Adds!=0?1:0);
                        var rolls=Add(previous.Rolls!,option.Pool);
                        double transfer=RuneScore(incoming,option,rows,past);
                        double field=monsters*option.FieldWaves;
                        double delta=previous.Delta+transfer+field+option.UtilityDelta;
                        var state=(active,i+1==ids.Count?0:incoming,suppliers,i+1==ids.Count?0:prior,rolls,i+1==ids.Count?null:past);
                        if(next.TryGetValue(state,out var better)&&better.Delta>=delta-1e-8)continue;
                        next[state]=new(active,incoming,delta,previous.TransferGain+transfer,
                            previous.FieldDelta+field,previous,id,option.Pick,suppliers,prior,rolls,past);
                    }
                }
                // Bound work even when every book offers a different transfer.
                if(next.Count<=MaxPaths)paths=next.Values.ToArray();
                else{
                    // Always keep the best realised result in case this is the
                    // last explosion. Other slots may anticipate a later payoff.
                    var current=next.Values.MaxBy(p=>p.Delta)!;
                    paths=[current,..next.Values.Where(p=>!ReferenceEquals(p,current))
                        .OrderByDescending(p=>p.Delta+WeightOf(p.Active)).Take(MaxPaths-1)];
                }
            }
            var result=new RowSet(paths,rows.Completed+ids.Count);
            if(cache.Count<MaxCachedGroups)cache[key]=result;
            return result;
        }

        internal RowSet Replay(Expedition e,DigStep[] steps)
        {
            ulong active=0;
            var fields=new HashSet<FieldNote>();
            double monsters=e.AreaMonsterWeight;
            bool duplicated=e.AreaDuplicates;
            int Collect(Point p,double radius){
                int flags=0;
                foreach(var f in e.TargetFields)
                    if(!farm.Blocked(f)&&Blast(p,f.At)<=radius&&fields.Add(f)){
                        var impact=FieldImpact.Of(e,f);
                        monsters+=impact.Waves;
                        if(impact.Duplicate&&!duplicated){duplicated=true;monsters+=e.DuplicateGain;}
                        if(f.Kind==FieldKind.RunicFlag)flags++;
                    }
                return flags;
            }
            for(int i=0;i<e.Placed.Count;i++){
                Collect(e.Placed[i],e.PlacedRadius[i]);
                for(int j=0;j<e.Stones.Length;j++)
                    if(Blast(e.Placed[i],e.Stones[j].P)<=e.PlacedRadius[i])active|=options[j][0].Adds;
            }
            var rows=Start(active);
            foreach(var step in steps){
                int flags=Collect(step.Center,e.RadiusFactor);
                rows=Append(rows,step.Targets,Math.Min(.30,monsters),flags);
            }
            return rows;
        }
    }
}
