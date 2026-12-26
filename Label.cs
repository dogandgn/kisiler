namespace HoverPrice;

// Only the narrow white, black-outlined stack font is read. Numbers are never inferred from price.
sealed class Label
{
    static readonly string[] patterns={
        "--++#+--,-+####+-,+##--+##,+#+---##,+#+---+#,+#+---+#,+#+---+#,-##---##,-##+-+##,--#####-",
        "--++,+###,++##,--##,--##,--##,--##,--##,--##,--##",
        "--+#+--,-#####-,-#--##-,----##-,----##-,---+#+-,---#+--,--##---,-#+----,+#####+",
        "--++---,+####+-,+#--##-,----##-,---##--,--+##+-,----##-,----##+,----##-,---+##-,+####--,-++----",
        "-----#--,----##--,---###--,--+###--,--#+##--,-+#-##--,-#+-##--,+#######,+######-,----##--,----##--,-----+--",
        "-++++-,#####-,#-----,#-----,###+--,--###-,---##-,---##+,---##-,--+##-,+###--,++----",
        "--+###-,-+##++#,-##----,##-----,##+##+-,##++##+,##---##,##---##,##---##,+##--#+,-####+-,---+---",
        "++++++-,+#####+,--++##-,----#+-,---+#--,---##--,---#---,--##---,--#+---,-+#----,-#+----,-+-----",
        "-+###--,+#+-##-,##--+#-,##+-+#-,-####--,-+###--,+#-###-,#+--##+,#+---##,##--+#-,+####+-,--++---",
        "--+###-,-##--##,-#---##,##---##,##---##,+##++##,-+##+##,-----##,----##-,#++##+-,+###+--"
    };
    static readonly string[][] glyphs=patterns.Select(s=>s.Split(',')).ToArray();
    readonly float[,] ink=new float[52,52];
    readonly int size;
    public Label(int[] p,int w,Rectangle b)
    {
        size=b.Width;
        for(int y=0;y<52;y++)for(int x=0;x<52;x++)
        {
            int c=p[(b.Y+(int)((y+.5)*size/52))*w+b.X+(int)((x+.5)*size/52)];
            int r=(c>>16)&255,g=(c>>8)&255,bl=c&255;
            int min=Math.Min(r,Math.Min(g,bl)),max=Math.Max(r,Math.Max(g,bl));
            if(max-min<=28) ink[x,y]=Math.Clamp((min-80)/130f,0,1);
        }
    }
    public int Tier()
    {
        // Count contiguous vertical white strokes of the II / III markers.
        List<int> bars=[];bool last=false;int weak=0;
        for(int x=31;x<=49;x++)
        {
            int n=0;for(int y=33;y<=46;y++)if(ink[x,y]>.32)n++;
            bool strong=n>=7;
            if(strong&&!last)bars.Add(x);
            if(n>=5)weak++;
            last=strong;
        }
        if(bars.Count==0 && weak<=1)return 0;
        if(bars.Count is 2 or 3 && bars[^1]>=42 && bars.Zip(bars.Skip(1),(a,b)=>b-a).All(n=>n>=3&&n<=7))return bars.Count-1;
        return -1;
    }
    (int digit,int next,float score) Find(int left,int right)
    {
        (int digit,int next,float score) best=(-1,0,0);
        for(int d=0;d<10;d++)
        {
            var grid=glyphs[d];int w=grid[0].Length,h=grid.Length;
            for(int start=left;start<=right&&start+w<51;start++)
            for(int top=3;top<=7;top++)
            {
                float hit=0,total=0;
                for(int y=0;y<h;y++)
                for(int x=0;x<w;x++)
                {
                    float t=grid[y][x]=='#'?1:grid[y][x]=='+'?.62f:0,v=ink[start+x,top+y];
                    total+=t*t+v*v;hit+=t*v;
                }
                float edge=0;
                for(int y=top;y<top+h;y++)edge+=ink[start-1,y]+ink[start+w,y];
                float score=2*hit/(total+edge*.62f);
                if(score>best.score)best=(d,start+w,score);
            }
        }
        return best;
    }
    public int? Count()
    {
        if(size<35)return null;
        int value=0,last=0;
        for(int i=0;i<5;i++)
        {
            var (digit,next,score)=Find(i==0?4:last,i==0?8:last+2);
            if(score<(size<46?.87:.78) || digit<0)
            {
                if(i==0)return null;
                int n=0;for(int x=last;x<=Math.Min(last+5,50);x++)
                for(int y=5;y<=15;y++)if(ink[x,y]>.55)n++;
                // A bright, nearly solid patch of icon artwork cannot be another outlined digit.
                if(n>36)return value;
                return score>.63||n>19?null:value;
            }
            if(i==0&&digit==0)return null;
            value=value*10+digit;last=next;
        }
        return value;
    }
}
