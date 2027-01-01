using System.Numerics;
namespace Kisiler;

static partial class DigPlanner
{
    // Model, not a known drop table. Given an extra roll, share it equally
    // among distinct other inscriptions of the chosen, unambiguous recipe.
    // Rolls from separate stones are independent. No guesses for unknown pools.
    internal sealed class ExtraRunes
    {
        internal static readonly ExtraRunes Empty=new(0,[]);
        readonly ulong mask;
        readonly double[] odds;
        // A roll picks at most one rune. Two runes in the same pool
        // are not independent. Keep the exact joint probabilities needed
        // by Power without enumerating 2^N sets.
        readonly double[]? together;
        const int PowerIndex=2;
        ExtraRunes(ulong mask,double[] odds,double[]? together=null){
            this.mask=mask;this.odds=odds;this.together=together;
        }
        internal double WithPower(int index)=>together!=null&&index<together.Length?together[index]:0;
        internal static ulong Pool(RecipePick p){
            ulong source=Buff(p.Rune);
            var own=WaveRunes.Local(p);
            return source==0||own.Length==0||(own[^1]&source)==0?0:own[^1]&~source;
        }
        // A known pool permits a range without assuming any particular split
        // between its runes. Keep independent roll chances across sources.
        internal readonly record struct Bounds(double Low,double High){
            internal Bounds Add(ulong pool,ulong target,double chance){
                if((pool&target)==0)return this;
                double p=Math.Clamp(chance,0,1);
                return new(pool==target?Low+(1-Low)*p:Low,High+(1-High)*p);
            }
        }
        internal ExtraRunes Add(ulong pool,double chance){
            if(pool==0||chance<=0)return this;
            double each=Math.Min(1,chance)/BitOperations.PopCount(pool);
            var values=new double[64-BitOperations.LeadingZeroCount(mask|pool)];
            odds.CopyTo(values,0);
            for(ulong left=pool;left!=0;left&=left-1){
                int i=BitOperations.TrailingZeroCount(left);
                values[i]+=(1-values[i])*each;
            }
            double[]? both=null;
            if(((mask|pool)&(ulong)Transfer.Power)!=0){
                both=new double[Math.Min(9,values.Length)];
                var pp=Chance(PowerIndex);
                double newPower=(pool&(ulong)Transfer.Power)!=0?each:0;
                for(int i=0;i<both.Length;i++){
                    if(i==PowerIndex){both[i]=values[i];continue;}
                    double prev=WithPower(i);
                    double newOther=(pool&(1UL<<i))!=0?each:0;
                    both[i]=prev+(pp-prev)*newOther+(Chance(i)-prev)*newPower;
                }
            }
            return new(mask|pool,values,both);
        }
        internal double Count(ulong known){
            double sum=0;
            for(ulong left=mask&~known;left!=0;left&=left-1)
                sum+=odds[BitOperations.TrailingZeroCount(left)];
            return sum;
        }
        internal double Chance(int i)=>i<odds.Length?odds[i]:0;
        internal ulong Remaining(ulong known)=>mask&~known&511;
    }
}
