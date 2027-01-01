using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Numerics;
using System.Text;

namespace Kisiler;

record Hit(Rectangle Box, string Key, int? Quantity, bool Inventory, double Score,bool Ange=false,string[]? Variants=null,bool Recipe=false,RewardLabel? Reward=null,int TrialColumn=-1)
{
    public bool Trial=>TrialColumn>=0;
    public bool HasBadge=>Ange||Recipe||Trial;
    public string Source=>Trial?"Trial of Chaos":Recipe?"Expedition":Ange?"Ange":Inventory?"Inventory":"Stash";
    public string MissingPrice=>Reward is {Name.Length:0}?Ui.Unreadable:
        Reward is {Kind:"Random"}&&Reward.Name.Contains("Unique",StringComparison.OrdinalIgnoreCase)
            ?(Ui.English?"No fixed price":"Sabit fiyat yok"):Ui.UnknownPrice;
}
record Shape(string[] Keys, float[] Hue,float[] Contrast);
sealed partial class Vision
{
    internal static Stream Resource(string name) => typeof(Vision).Assembly.GetManifestResourceStream("Kisiler."+name)!;
    static readonly Shape[] library=Load();
    static readonly Lazy<Shape[]> trialLibrary=new(()=>Load(true));
    static readonly int[] pixels=(from y in Enumerable.Range(0,16) from x in Enumerable.Range(0,16)
        where !(y<=5 && x<10) && !(y>=10 && x>=10) select y*16+x).ToArray();
    static Shape[] Load(bool trial=false)
    {
        using var s=Resource("features.bin");
        List<Shape> result=[];
        while(s.Position<s.Length)
        {
            List<byte> sb=[]; int b;
            while((b=s.ReadByte())!=10 && b>=0) sb.Add((byte)b);
            byte[] image=new byte[768]; s.ReadExactly(image);
            var keys=Encoding.UTF8.GetString(sb.ToArray()).Split('|');
            if(trial&&!keys.Any(k=>k.StartsWith("Currency/")||k.StartsWith("SoulCores/")))continue;
            List<float> v=[];
            for(int i=0;i<256;i++)
            {
                int y=i/16,x=i%16;
                if((y<=5 && x<10)||(y>=10 && x>=10)) continue;
                // The stored icons use a blue stash background. Neutralise that
                // tint in dark areas when matching the black Trial slots.
                for(int j=0;j<3;j++){
                    float value=image[i*3+j];
                    if(trial&&j==2)value=Math.Max(0,value-Math.Clamp(30-image[i*3]*.8f,0,28));
                    v.Add(value);
                }
            }
            float norm=MathF.Sqrt(v.Sum(z=>z*z));
            var hue=v.Select(z=>z/norm).ToArray();
            result.Add(new(keys,hue,Contrast(hue)));
        }
        return result.ToArray();
    }
    readonly int W,H;
    readonly int[] rgb;
    byte[]? slotMask;
    readonly FrameBuffer? buffer;
    // Owned by a single tracking loop. No pixels are retained by DigFrame.
    internal sealed class FrameBuffer
    {
        internal int[] Pixels=[];
        internal byte[] Gray=[];
        internal void Clear()
        {
            Array.Clear(Pixels);Array.Clear(Gray);
        }
        internal void Resize(int count)
        {
            if(Pixels.Length==count)return;
            Pixels=new int[count];Gray=new byte[count];
        }
    }
    readonly double scale;
    public Vision(Bitmap bmp,Book? live=null,FrameBuffer? reuse=null,double? mapScale=null)
    {
        if(live!=null)names=names.Concat(live.Items.Where(k=>!Book.Seed.Items.ContainsKey(k.Key)).Select(q=>(q.Key,Canon(q.Value.Name)))).ToArray();
        W=bmp.Width; H=bmp.Height;
        if(W<500||H<300||W>10000||H>5000) throw new ArgumentOutOfRangeException(nameof(bmp));
        scale=mapScale??Math.Min(H/1080d,W/1350d);
        buffer=reuse;
        buffer?.Resize(W*H);
        rgb=buffer?.Pixels??new int[W*H];
        var locked=bmp.LockBits(new(0,0,W,H),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try{for(int y=0;y<H;y++)Marshal.Copy(locked.Scan0+y*locked.Stride,rgb,y*W,W);}
        finally{bmp.UnlockBits(locked);}
    }
    byte[] SlotMask()
    {
        if(slotMask!=null)return slotMask;
        var blue=new byte[rgb.Length];
        for(int i=0;i<rgb.Length;i++)
        {
            int p=rgb[i],r=(p>>16)&255,g=(p>>8)&255,b=p&255;
            if((b>=17 && b<65 && b-g>=10 && b-r>=8 && Math.Abs(r-g)<14)
                || (g>20 && g<85 && g-r>12 && g-b>9 && Math.Abs(b-r)<22))blue[i]=1;
        }
        return slotMask=blue;
    }
    int S(double n)=>Math.Max(1,(int)Math.Round(n*scale));
    // Look for filled slot corners, not for specific items at fixed coordinates.
    IEnumerable<(Rectangle box,int merit)> Slots(int x0,int x1,int y0,int y1)
    {
        var blue=SlotMask();
        int a=S(3), d=S(2), lo=S(23),hi=S(55);
        int Corner(int i,int x,int y)=>blue[i]+blue[i+x]+blue[i+y]+blue[i+y+x];
        for(int y=y0;y<y1;y++)
        for(int x=x0;x<x1;x++)
        {
            int i=y*W+x;
            if(blue[i]==0)continue;
            // Try each orientation. Stack labels and bright artwork can mask any one corner.
            int sx=blue[i-1]==0?1:blue[i+1]==0?-1:0;
            int sy=blue[i-W]==0?1:blue[i+W]==0?-1:0;
            if(sx==0||sy==0||Corner(i,a*sx,a*sy*W)<3)continue;
            int xMax=sx==1?x1-x:x-x0+1,yMax=sy==1?y1-y:y-y0+1;
            for(int k=Math.Min(hi,Math.Min(xMax,yMax));k>=lo;k--)
            {
                int down=sy*W;
                int right=i+(k-1)*sx,bottom=i+(k-1)*down,end=bottom+(k-1)*sx;
                int tr=Corner(right,-a*sx,a*down),bl=Corner(bottom,a*sx,-a*down),br=Corner(end,-a*sx,-a*down);
                if(tr+bl+br<7 || Math.Min(tr,bl)<2)continue;
                int outside=blue[right+sx]+blue[bottom+down]+blue[end+sx]+blue[end+down]+
                    blue[right+sx+d*down]+blue[bottom+down+d*sx]+blue[end+sx-d*down]+blue[end+down-d*sx];
                if(outside>5)continue;
                yield return(new(x+(sx<0?1-k:0),y+(sy<0?1-k:0),k,k),tr+bl+br-outside+(int)(k/scale/8));
            }
        }
    }
    static float Dot(float[] a,float[] b)
    {
        var sum=Vector<float>.Zero; int n=Vector<float>.Count,i=0;
        for(;i<=a.Length-n;i+=n)sum+=new Vector<float>(a,i)*new Vector<float>(b,i);
        float r=Vector.Sum(sum);
        for(;i<a.Length;i++)r+=a[i]*b[i];
        return r;
    }
    // Many Essence icons share a silhouette. Give differences in colour extra weight
    // when two shapes are nearly tied, while keeping luminance for grey icons.
    static float[] Contrast(float[] v)
    {
        float[] dst=new float[v.Length];float len=0;
        for(int i=0;i<v.Length;i+=3)
        {
            float avg=(v[i]+v[i+1]+v[i+2])*.285f;
            for(int c=i;c<i+3;c++){float t=v[c]-avg;dst[c]=t;len+=t*t;}
        }
        var k=1f/MathF.Sqrt(Math.Max(.00001f,len));
        for(int i=0;i<dst.Length;i++)dst[i]*=k;
        return dst;
    }
    float[] Sample(int x,int y,int k)
    {
        var f=new float[pixels.Length*3]; int t=0;
        Span<int> pos=stackalloc int[17];
        for(int i=0;i<=16;i++)pos[i]=(int)Math.Round(i*k/16d);
        float norm=0;
        foreach(int z in pixels)
        {
            int col=z%16,row=z/16;
            int r=0,g=0,b=0;
            for(int j=pos[row];j<pos[row+1];j++)
            for(int i=pos[col];i<pos[col+1];i++)
            { int p=rgb[(y+j)*W+x+i];r+=(p>>16)&255;g+=(p>>8)&255;b+=p&255; }
            float inv=1f/((pos[row+1]-pos[row])*(pos[col+1]-pos[col]));
            f[t++]=r*inv;f[t++]=g*inv;f[t++]=b*inv;
            norm+=(r*r+g*g+b*b)*inv*inv;
        }
        float mul=1/MathF.Sqrt(Math.Max(1,norm));
        for(int i=0;i<f.Length;i++)f[i]*=mul;
        return f;
    }
    internal static bool Trace { get; set; }
    Hit? Read(Rectangle r,bool exchange=false,bool grid=false,bool trial=false)
    {
        int x=r.X,y=r.Y,k=r.Width;
        if(k<18 || r.Bottom+S(6)>=H || r.Right+S(6)>=W || x<S(5)||y<S(5))return null;
        int bright=0;
        for(int j=1;j<k;j+=2)for(int i=1;i<k;i+=2)
        {
            int p=rgb[(y+j)*W+x+i];if(((p>>16)&255)+((p>>8)&255)+(p&255)>265)bright++;
        }
        if(!exchange && bright<k*k*.003)return null;
        var a=Sample(x,y,k);
        var top=(trial?trialLibrary.Value:library).Select(m=>(m,v:Dot(m.Hue,a))).OrderByDescending(q=>q.v).Take(7).ToArray();
        if(top[0].v<(grid?.79:.70))return null;
        // Slight differences in border thickness, DPI and artwork alignment.
        int step=Math.Max(1,(int)Math.Round(k/52d));
        var opts=new List<float[]>{a};
        foreach(int size in new[]{k-step,k,k+step,k+step*2,k+step*3})
        for(int dx=-step;dx<=step;dx+=step)
        for(int dy=-step;dy<=step;dy+=step)
            opts.Add(Sample(x+dx-(size-k)/2,y+dy-(size-k)/2,size));
        var ranking=top.Select(m=>(m.m,v:opts.Max(o=>Dot(o,m.m.Hue)))).OrderByDescending(q=>q.v).ToArray();
        var best=ranking[0];float gap=best.v-ranking[1].v;
        if(gap<.015 && best.v>.94)
        {
            var colors=opts.Select(Contrast).ToArray();
            var ranked=ranking.Where(q=>best.v-q.v<.035).Select(q=>(q.m,q.v,combined:q.v*.50f+.50f*colors.Max(c=>Dot(c,q.m.Contrast)))).OrderByDescending(q=>q.combined).ToArray();
            if(ranked[0].combined>.95 || trial&&ranked[0].combined>.92)
            {
                best=(ranked[0].m,ranked[0].v);
                gap=(ranked[0].combined-ranked[1].combined)*1.7f;
            }
        }
        Rectangle textBox=r;
        if(trial || k>=S(47) && k<=S(54))
        {
            int n=S(52);
            textBox=new Rectangle(x+(k-n)/2,y+(k-n)/2,n,n);
        }
        var label=new Label(rgb,W,textBox);
        bool tiered=best.m.Keys.Length==3&&best.m.Keys[0].StartsWith("Currency/");
        int tier=tiered?label.Tier():0;
        int? count=label.Count();
        if(count==null && k!=textBox.Width)count=new Label(rgb,W,r).Count();
        if(Trace)Console.WriteLine($"{x,4} {y,4} {k,2} {best.m.Keys[0],-36} {best.v:F3} +{gap:F3} tier={tier} x{count} {ranking[1].m.Keys[0]}");
        if(best.v<(exchange?.86:trial?.935:grid?.955:.92))return null;
        if(gap<(best.v>.978?.004:.009))
        {
            if(best.v<.965 || exchange)return null;
            var choices=ranking.Where(t=>t.v>best.v-.012).SelectMany(t=>t.m.Keys).Distinct().ToArray();
            if(choices.Length<2)return null;
            return new(r,choices[0],null,x>W/2,best.v,false,choices);
        }
        if(best.m.Keys.Length>1&&(!tiered||tier<0||exchange))
            return new(r,best.m.Keys[0],null,x>W/2,best.v,false,best.m.Keys);
        return new(r,best.m.Keys[tier],count,x>W/2,best.v);
    }
    public Hit[] Scan(bool angeOnly=false)
    {
        if(angeOnly)return Exchange().OrderBy(h=>h.Box.Y).ThenBy(h=>h.Box.X).ToArray();
        var trial=TrialGrid();
        // Scenery can resemble the small Trial grid behind an open book.
        // Only override it for a parchment row with actual ingredient tiles.
        if(!trial.IsEmpty){
            var book=Recipes(requireTiles:true);
            return book.Count!=0?book.ToArray():TrialRewards(trial);
        }
        // Even when all rewards are unpriced the panel is still Expedition.
        // Do not reinterpret runes or HUD elements as stash/Ange items.
        var recipes=Recipes();
        if(recipes.Count>0)return recipes.ToArray();
        int panel=Math.Min(W/2,S(680)),pad=S(6);
        var slots=Slots(pad,panel,S(86),Math.Min(H-pad,S(861)))
            .Concat(Slots(W-panel,W-pad,S(554),Math.Min(H-pad,S(881))))
            .OrderByDescending(s=>s.merit).ToArray();
        List<Rectangle> selected=[];
        foreach(var (b,_) in slots)
        {
            if(selected.Any(a=>a.Contains(b.X+b.Width/2,b.Y+b.Height/2)))continue;
            selected.Add(b);
        }
        var rows=Exchange();
        var found=selected.AsParallel().WithDegreeOfParallelism(Math.Min(6,Environment.ProcessorCount))
            .Select(r=>Read(r)).OfType<Hit>().AsSequential().Where(h=>!rows.Any(q=>q.Box.IntersectsWith(h.Box))).Concat(rows).ToList();
        var more=GridCells(found).AsParallel().WithDegreeOfParallelism(Math.Min(6,Environment.ProcessorCount))
            .Select(r=>Read(r,false,true)).OfType<Hit>().OrderByDescending(h=>h.Score).ToArray();
        foreach(var h in more)
            if(!found.Any(o=>o.Box.Contains(h.Box.X+h.Box.Width/2,h.Box.Y+h.Box.Height/2)))found.Add(h);
        return found.OrderBy(h=>h.Box.Y).ThenBy(h=>h.Box.X).ToArray();
    }
    // Fallback for adjacent cells without an exposed corner. Reject dim placeholders.
    IEnumerable<Rectangle> GridCells(List<Hit> found)
    {
        var blue=SlotMask();
        foreach(var (x0,y0,cols,rows,pitch) in new[]{(W-648.5*scale,590.6*scale,12,5,52.6*scale),
            (17.0*scale,126.5*scale,12,12,52.6*scale),(17.0*scale,126.5*scale,24,24,26.3*scale)})
        {
            int k=(int)Math.Round(pitch)-1;
            if(k<18)continue;
            for(int j=0;j<rows;j++)for(int i=0;i<cols;i++)
            {
                int x=(int)Math.Round(x0+i*pitch),y=(int)Math.Round(y0+j*pitch);
                if(x<2||y<2||x+k>=W||y+k>=H||found.Any(q=>q.Box.Contains(x+k/2,y+k/2)))continue;
                int colored=0,bright=0;
                for(int v=1;v<k;v+=2)for(int u=1;u<k;u+=2)
                {
                    int z=(y+v)*W+x+u;
                    colored+=blue[z];
                    if(G(rgb[z])>98||((rgb[z]>>16)&255)>145)bright++;
                }
                if(bright>=k*k*.005 && colored>k*k*.018)yield return new(x,y,k,k);
            }
        }
    }
}
