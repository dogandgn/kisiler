using System.Text.RegularExpressions;
namespace Kisiler;

record RewardLabel(string Name,string Kind="Item",int? Level=null)
{
    public string Title=>Level is int n?$"{Name} (Level {n})":Name;
}
record Runeshape(string Kind,int Quantity,string Name,string Runes);

sealed partial class Vision
{
    // A recognition vocabulary, not a price list. Preserve the name and level
    // even for results that have no market, so fuzzy lookup won't misprice them.
    internal static readonly Runeshape[] Combinations=ReadCombinations();
    static Runeshape[] ReadCombinations()
    {
        using var reader=new StreamReader(Resource("runeshapes.tsv"));
        return reader.ReadToEnd().Split('\n').Where(x=>x.Contains('\t')).Select(line=>{
            var fields=line.TrimEnd('\r').Split('\t');
            return new Runeshape(fields[0],int.Parse(fields[1]),fields[2],fields[3]);
        }).ToArray();
    }
    static readonly (string Kind,string Name,string Text)[] gemNames=Combinations
        .Where(x=>x.Kind is "Skill" or "Support").Select(x=>(x.Kind,Name:x.Name.Split(" (Level")[0]))
        .Distinct().Select(x=>(x.Kind,x.Name,Canon(x.Name))).ToArray();
    static readonly Dictionary<string,Runeshape> rewards=Combinations
        .DistinctBy(c=>Canon(c.Name)).ToDictionary(c=>Canon(c.Name));
    static string GemName(string kind,string name)
    {
        var text=Canon(name);
        if(text.Length is <3 or >70)return name;
        int limit=Math.Min(3,text.Length/5),best=limit+1,next=100;
        string result=name;
        foreach(var gem in gemNames){
            if(gem.Kind!=kind||Math.Abs(gem.Text.Length-text.Length)>limit)continue;
            if(gem.Text==text)return gem.Name;
            var distance=Distance(text,gem.Text);
            if(distance<best){next=best;best=distance;result=gem.Name;}
            else next=Math.Min(next,distance);
        }
        return best<=limit&&next>=best+2?result:name;
    }
    internal (string? Key,int? Quantity) Reward(string label)
    {
        var result=ParseReward(label);
        return (result.Key,result.Quantity);
    }
    internal (string? Key,int? Quantity,RewardLabel Info) ParseReward(string label)
    {
        label=Regex.Replace(label.Trim(),@"\s+"," ").Replace('’','\'').TrimStart('\'','"',' ');
        var prefix=Regex.Match(label,@"^([1-9]\d{0,4}|[Il|])\s*[xX×]\s*");
        int? count=null;
        if(prefix.Success){
            count=int.TryParse(prefix.Groups[1].Value,out int n)?n:1;
            label=label[prefix.Length..];
        }
        else{
            var suffix=Regex.Match(label,@"\s+[xX×]\s*([1-9]\d{0,4})$");
            if(suffix.Success){count=int.Parse(suffix.Groups[1].Value);label=label[..suffix.Index];}
        }
        const RegexOptions options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
        var gem=Regex.Match(label,@"^(Sk[iıl1][il1|]{1,2}|Supp[o0]rt|Spirit)(?:\s+(?:Leve[li1]?|Lv[l1]?)\s*(\d{1,2})[12|]?(?:\s*[':;.,-]+\s*|\s+)|\s*[:;.-]\s*)(.+)$",options);
        if(gem.Success){
            var kind=gem.Groups[1].Value.ToLowerInvariant() switch{
                var k when k.StartsWith("su")=>"Support","spirit"=>"Spirit",_=>"Skill"};
            int? level=gem.Groups[2].Success?int.Parse(gem.Groups[2].Value):null;
            string name=GemName(kind,gem.Groups[3].Value.Trim().Replace('[','l'));
            var text=Canon(name)+(level?.ToString()??"");
            // The book omits the multiplier for skill and support rewards.
            // An exchange listing alone is not proof of the recipe or its level.
            if(count==null&&rewards.TryGetValue(text,out var gemRecipe)&&
                gemRecipe.Kind==kind&&gemRecipe.Quantity==1)count=1;
            var keys=names.Where(n=>n.Text==text&&n.Key.Split('/')[0] switch{
                "LineageSupportGems" or "SupportGems"=>kind=="Support",
                "SkillGems"=>kind=="Skill","SpiritGems"=>kind=="Spirit",_=>false
            }).Select(n=>n.Key).Distinct().ToArray();
            return (keys.Length==1?keys[0]:null,count,new(name,kind,level));
        }
        var levelFirst=Regex.Match(label,@"^(?:Gem\s+)?(?:Level|Lvl)\s*(\d{1,2})\s*[:;.-]\s*(.+)$",options);
        if(levelFirst.Success)label=levelFirst.Groups[2].Value+" (Level "+levelFirst.Groups[1].Value+")";
        var code=Canon(label);
        if(rewards.TryGetValue(code,out var recipe)){
            var info=new RewardLabel(recipe.Name,recipe.Kind);
            // A pile is a single recipe result, not a quote for its contents.
            if(recipe is {Kind:"Random" or "Pile",Quantity:1})count??=1;
            if(recipe.Kind is "Pile" or "Quest" or "Random")return (null,count,info);
            var exact=names.Where(n=>n.Text==code).ToArray();
            return (exact.Length==1?exact[0].Key:null,count,info);
        }
        if(label.EndsWith(" Pile",StringComparison.OrdinalIgnoreCase))return (null,count,new(label,"Pile"));
        return (Lookup(label,true),count,new(label));
    }

    // Expedition shows ingredients on the left and the reward in black on light
    // parchment. Locate the bright strips independently of their vertical order.
    internal List<Rectangle> RewardRows()
    {
        if(scale<.45)return [];
        int left=S(258),right=S(540),step=S(4);
        List<Rectangle> rows=[];
        int start=-1,solid=0,previousTop=-H;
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
                // A stacked reward starts one symbol row below the ingredients.
                // Compare tops because the divider can blend into either strip.
                int pitch=start-previousTop;
                bool stacked=pitch>=S(37)&&pitch<=S(43)&&height<=S(36)&&rows.Count>0;
                int textLeft=stacked?S(56):left;
                if(stacked)rows.RemoveAt(rows.Count-1);
                rows.Add(new(textLeft,start+pad,right-textLeft,height-2*pad));
                previousTop=stacked?-H:start;
            }
            start=-1;
        }
        return rows.Count>15?[]:rows;
    }
    // The number of ingredients varies. Preserve long reward names that
    // begin where the fourth or fifth tile would have been.
    bool TileEdge(int pos,int center)
    {
        for(int x=S(pos-2);x<=S(pos+2);x++){
            int dark=0;
            for(int y=center-S(12);y<=center+S(12);y++)
                if(G(rgb[y*W+x])<145)dark++;
            if(dark>=S(17))return true;
        }
        return false;
    }
    List<Hit> Recipes(bool requireTiles=false)
    {
        var rows=RewardRows();
        if(rows.Count==0)return [];
        bool panel=false;
        for(int i=0;i<rows.Count;i++){
            var b=rows[i];
            bool stacked=b.Left==S(56);
            int center=stacked?b.Top-S(26):b.Top+b.Height/2;
            if(!TileEdge(56,center)||!TileEdge(89,center)||!TileEdge(97,center))continue;
            panel=true;
            if(stacked||!TileEdge(130,center)||TileEdge(251,center))continue;
            int left=TileEdge(211,center)?S(217):TileEdge(170,center)?S(176):S(136);
            // Only widen when there is black lettering in the extra space.
            for(int x=left;x<b.Left;x++)
                if(G(rgb[center*W+x])<70){
                    rows[i]=Rectangle.FromLTRB(left,b.Top,b.Right,b.Bottom);break;
                }
        }
        if(requireTiles&&!panel)return [];
        var labels=Labels(rows,true);
        var retry=scale<.8?Labels(rows,true,68):null;
        List<Hit> hits=[];
        for(int i=0;i<rows.Count;i++){
            var b=rows[i];
            var (key,count,info)=ParseReward(labels[i]);
            if(retry!=null&&key==null){
                var other=ParseReward(retry[i]);
                if(Trace)Console.WriteLine($"retry '{retry[i]}' => {other.Info.Title}");
                // Only recover quotes from an exact, unambiguous second read.
                // Never substitute another level, type, or stack multiplier.
                bool exactRetry=other.Key!=null&&info.Kind=="Item"&&other.Info.Kind=="Item"
                    &&other.Quantity==count&&rewards.ContainsKey(Canon(other.Info.Title))
                    &&!rewards.ContainsKey(Canon(info.Title))&&
                    Canon(info.Title).Where(char.IsDigit).SequenceEqual(Canon(other.Info.Title).Where(char.IsDigit));
                if(exactRetry||other.Info.Kind=="Pile"||other.Info.Kind!="Item"&&
                   (info.Kind=="Item"||info.Kind==other.Info.Kind&&info.Level==other.Info.Level)&&
                   !gemNames.Any(m=>m.Kind==info.Kind&&m.Name==info.Name)&&
                   gemNames.Any(m=>m.Kind==other.Info.Kind&&m.Name==other.Info.Name))
                    (key,count,info)=other;
            }
            if(Trace)Console.WriteLine($"Recipe {b} '{labels[i]}' => {key} {info.Title}");
            panel|=key!=null||info.Kind!="Item"||rewards.ContainsKey(Canon(info.Title));
            // Keep the row even if no exchange listing exists. Recheck the
            // active book when painting, including after a price refresh.
            var row=Rectangle.FromLTRB(S(50),b.Top-S(4),S(544),b.Bottom+S(4));
            hits.Add(new(row,key??"",count,false,1,Recipe:true,Reward:info));
        }
        return panel?hits:[];
    }
}
