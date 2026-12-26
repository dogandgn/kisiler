namespace Kisiler;

sealed partial class Vision
{
    internal (string? Key,int? Quantity) Reward(string label)
    {
        label=label.Trim();
        var prefix=System.Text.RegularExpressions.Regex.Match(label,@"^([1-9]\d{0,4}|[Il|])\s*[xX×]\s*");
        int? count=null;
        if(prefix.Success){
            count=int.TryParse(prefix.Groups[1].Value,out int n)?n:1;
            label=label[prefix.Length..];
        }
        return (Lookup(label,true),count);
    }

    // Expedition shows ingredients on the left and the reward in black on light
    // parchment. Locate the bright strips independently of their vertical order.
    IEnumerable<Hit> Recipes()
    {
        if(scale<.45)return [];
        int left=S(258),right=S(540),step=S(4);
        List<Rectangle> rows=[];
        int start=-1,solid=0;
        for(int y=S(105);y<S(735);y++){
            int light=0,total=0;
            for(int x=left;x<right;x+=step){
                int p=rgb[y*W+x],g=G(p);
                if(g>=145&&g-(p&255)>5&&((p>>16)&255)>=g)light++;
                total++;
            }
            // Text crosses the middle of each strip. Only the two margins
            // are expected to be nearly solid parchment.
            if(light*100>=total*28){
                if(start<0){start=y;solid=0;}
                if(light*100>=total*82)solid++;
                continue;
            }
            if(start<0)continue;
            int height=y-start;
            if(height>=S(31)&&height<=S(43)&&solid>=S(12)){
                int pad=S(3);
                rows.Add(new(left,start+pad,right-left,height-2*pad));
            }
            start=-1;
        }
        if(rows.Count==0||rows.Count>15)return [];
        var labels=Labels(rows,true);
        List<Hit> hits=[];
        for(int i=0;i<rows.Count;i++){
            var b=rows[i];
            var (key,count)=Reward(labels[i]);
            if(Trace)Console.WriteLine($"Recipe {b} '{labels[i]}' => {key}");
            if(key==null)continue;
            var row=Rectangle.FromLTRB(S(50),b.Top-S(4),S(544),b.Bottom+S(4));
            hits.Add(new(row,key,count,false,1,Recipe:true));
        }
        return hits;
    }
}
