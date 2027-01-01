namespace Kisiler;

sealed partial record DigFrame
{
    // Ephemeral photometric data, never part of the saved map.
    internal MapTone? Lighting {get;init;}
}

readonly record struct ToneSample(int X,int Y,double Gain,double R,double G,double B);

sealed class MapTone(ToneSample average,ToneSample[] samples)
{
    ToneSample Local(int x,int y)
    {
        if(samples.Length==0)return average;
        double w=0,gain=0,r=0,g=0,b=0;
        double xx=0,xy=0,yy=0,sx=0,sy=0;
        foreach(var s in samples){
            double dx=x-s.X,dy=y-s.Y;
            double f=1/(dx*dx+dy*dy+6400);
            f*=f;
            w+=f;gain+=f*s.Gain;r+=f*s.R;g+=f*s.G;b+=f*s.B;
            xx+=f*dx*dx;yy+=f*dy*dy;xy+=f*dx*dy;sx+=f*dx;sy+=f*dy;
        }
        // Fit the local slope on each axis and temper extrapolation beyond
        // the convex hull. The ridge term also handles collinear stones.
        xx+=w*900;yy+=w*900;
        double det=xx*yy-xy*xy;
        double a=(sx*yy-sy*xy)/det,beta=(sy*xx-sx*xy)/det;
        double sum=0,lg=0,lr=0,ly=0,lb=0;
        foreach(var s in samples){
            double dx=x-s.X,dy=y-s.Y;
            double f=1/(dx*dx+dy*dy+6400);
            f*=f*(1-a*dx-beta*dy);
            sum+=f;lg+=f*s.Gain;lr+=f*s.R;ly+=f*s.G;lb+=f*s.B;
        }
        double Limit(double fit,double mean,double range)=>mean/w+Math.Clamp(fit/sum-mean/w,-range,range);
        return new(x,y,Limit(lg,gain,.04),Limit(lr,r,14),Limit(ly,g,14),Limit(lb,b,14));
    }

    // Sample the lighting field per tile. The controls and OCR continue to
    // read the original pixels. A tracking buffer must never be modified.
    internal void Apply(int[] input,int[] output,int width,int x0=0,int y0=0)
    {
        int height=input.Length/width;
        const int step=32;
        for(int y=0;y<height;y+=step)
        for(int x=0;x<width;x+=step){
            var sample=Local(x+x0+step/2,y+y0+step/2);
            int gain=(int)Math.Round(256/sample.Gain);
            int ro=128-(int)(gain*sample.R),go=128-(int)(gain*sample.G),bo=128-(int)(gain*sample.B);
            int x1=Math.Min(width,x+step),y1=Math.Min(height,y+step);
            // Some capture paths dim only the world. A panel with brighter
            // highlights or deeper shadows than this exposure cannot share it.
            int outside=0;
            for(int v=y;v<y1&&outside<3;v+=3)
            for(int u=x;u<x1;u+=3){
                int p=input[v*width+u],r=(p>>16)&255,g=(p>>8)&255,b=p&255;
                if(r<sample.R-15||g<sample.G-15||b<sample.B-15||
                   r>sample.R+255*sample.Gain+15||g>sample.G+255*sample.Gain+15||b>sample.B+255*sample.Gain+15)
                    outside++;
            }
            if(outside>=3){
                if(input!=output)for(int v=y;v<y1;v++)
                    Array.Copy(input,v*width+x,output,v*width+x,x1-x);
                continue;
            }
            for(int v=y;v<y1;v++)
            for(int i=v*width+x,end=v*width+x1;i<end;i++){
                int p=input[i];
                int r=Math.Clamp((((p>>16)&255)*gain+ro)>>8,0,255);
                int g=Math.Clamp((((p>>8)&255)*gain+go)>>8,0,255);
                int b=Math.Clamp(((p&255)*gain+bo)>>8,0,255);
                output[i]=unchecked((int)0xff000000)|r<<16|g<<8|b;
            }
        }
    }
}

sealed partial class Vision
{
    readonly MapTone? lighting;
    Vision(Vision raw,MapTone tone)
    {
        W=raw.W;H=raw.H;scale=raw.scale;lighting=tone;
        rgb=GC.AllocateUninitializedArray<int>(raw.rgb.Length);
        tone.Apply(raw.rgb,rgb,W);
    }
    // Match the facets in greyscale first. Only well-separated, full
    // silhouettes can serve as white/black references. These candidates
    // never create landmarks themselves.
    MapTone? MapLighting(byte[] gray,int[] offsets,int left,int right,int top,int bottom)
    {
        if(scale<.60)return null;
        var sig=Marks.Value.First(m=>m.Kind==Landmark.Remnant);
        bool small=scale<.93;
        var grid=offsets;
        if(small){
            int radius=S(6),side=2*radius+1;
            sig=Project(sig,radius);
            grid=Enumerable.Range(0,side*side).Select(i=>(i/side-radius)*W+i%side-radius).ToArray();
        }
        int[] v=sig.V;
        var peaks=Enumerable.Range(0,v.Length).OrderBy(i=>v[i]).ToArray();
        int a=grid[peaks[^1]],b=grid[peaks[0]],c=grid[peaks[^4]],d=grid[peaks[6]];
        var samples=new List<ToneSample>();
        Span<byte> channel=stackalloc byte[121];
        Span<int> lo=stackalloc int[3],hi=stackalloc int[3];
        for(int y=top;y<bottom;y++)
        for(int k=W*y+left,end=W*y+right;k<end;k++){
            if(gray[k+a]-gray[k+b]<35||gray[k+c]-gray[k+d]<(small?12:25))continue;
            int dot=0,sum=0,sq=0;
            for(int j=0;j<v.Length;j++){
                int value=gray[k+grid[j]];
                dot+=v[j]*value;sum+=value;sq+=value*value;
            }
            double energy=sq-(double)sum*sum/v.Length;
            double corr=dot-(double)sig.Sum*sum/v.Length;
            if(energy<170*v.Length||corr<=0||corr*corr<.83*.83*energy*sig.Energy)continue;
            int x=k%W;
            bool duplicate=false;
            foreach(var s in samples)
                if(Math.Abs(s.X-x)<=10&&Math.Abs(s.Y-y)<=10){duplicate=true;break;}
            if(duplicate)continue;
            // Quantiles within the inset avoid bright ground or an adjacent
            // reward at the corners. Keep a shared slope to retain hues.
            for(int i=0;i<3;i++){
                int n=0;
                for(int dy=1;dy<=11;dy++)
                for(int dx=1;dx<=11;dx++)
                    channel[n++]=(byte)(rgb[k+offsets[dy*13+dx]]>>(16-8*i));
                channel.Sort();
                lo[i]=channel[5];hi[i]=channel[118];
            }
            double gain=(hi[0]+hi[1]+hi[2]-lo[0]-lo[1]-lo[2])/(small?456d:540d);
            if(gain is <.32 or >1.22)continue;
            double r=hi[0]-(small?176:200)*gain,g=hi[1]-(small?205:222)*gain,blue=hi[2]-(small?239:248)*gain;
            if(Math.Abs(lo[0]-(small?48:36)*gain-r)>24||Math.Abs(lo[1]-(small?52:41)*gain-g)>24||
               Math.Abs(lo[2]-(small?64:52)*gain-blue)>24)continue;
            samples.Add(new(x,y,gain,r,g,blue));
            if(samples.Count>48)return null;
        }
        if(samples.Count==0)return null;
        double Median(Func<ToneSample,double> select)=>samples.Select(select).Order().ElementAt(samples.Count/2);
        var mid=new ToneSample(0,0,Median(s=>s.Gain),Median(s=>s.R),Median(s=>s.G),Median(s=>s.B));
        if(mid.Gain>=.81&&Math.Max(mid.R,Math.Max(mid.G,mid.B))<42)return null;
        // A downsampled icon also loses contrast. True exposure changes
        // move the highlights or the whole tint, not just the dark edge.
        if(mid.Gain>.66&&mid.G>=mid.R-5&&mid.B>=mid.G-5&&mid.B-mid.R<49&&
           mid.B+248*mid.Gain>222&&mid.B<62)return null;
        // A change to the low end alone is often just a nearby rock.
        // Require a change to the bright facets as well before interpolating.
        bool gradient=samples.Count>=5&&samples.Any(s=>
            Math.Abs(s.G-mid.G)>10&&Math.Abs((s.G-mid.G)+222*(s.Gain-mid.Gain))>18);
        // At small scales there may be only a handful of independent
        // pixels per facet. Use the observed range of all three channels
        // only if it corroborates the estimate from the symbol(s).
        if(!gradient&&SceneRange(mid) is {} uniform)return new(uniform,[]);
        if(samples.Count<2)return null;
        return new(mid,gradient?[..samples]:[]);
    }

    ToneSample? SceneRange(ToneSample mid)
    {
        Span<int> histogram=stackalloc int[768];
        histogram.Clear();
        for(int y=S(90);y<Math.Min(H,S(835));y+=2)
        for(int k=y*W+1;k<(y+1)*W;k+=2){
            int p=rgb[k];
            histogram[(p>>16)&255]++;histogram[256+G(p)]++;histogram[512+(p&255)]++;
        }
        Span<int> low=stackalloc int[3],range=stackalloc int[3];
        for(int i=0;i<3;i++){
            int first=0,last=255,start=i*256;
            while(first<255&&histogram[start+first]<12)first++;
            while(last>0&&histogram[start+last]<12)last--;
            low[i]=first;range[i]=last-first;
        }
        double gain=(range[0]+range[1]+range[2]+1.5)/765;
        if(gain is <.32 or >.95||Math.Abs(gain-mid.Gain)>.12||
            Math.Abs(range[0]-range[1])>5||Math.Abs(range[2]-range[1])>5||
            Math.Abs(mid.R-low[0])>23||Math.Abs(mid.G-low[1])>23||Math.Abs(mid.B-low[2])>23)return null;
        return new(0,0,gain,low[0],low[1],low[2]);
    }
}
