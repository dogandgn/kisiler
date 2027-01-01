namespace Kisiler;

sealed partial class Vision
{
    // At 720p a one-pixel stroke can land on either side of a pixel centre.
    // Recheck only the survey, with translated references and independent
    // colour evidence. This never participates in live tracking or counting.
    List<Marker> SmallSymbols(byte[] gray,int[] grid,int left,int right,int top,int bottom)
    {
        var matches=new List<Marker>();
        int radius=S(6),n=grid.Length;
        var shapes=Marks.Value.Where(s=>s.Kind is Landmark.Light or Landmark.Special
            or Landmark.Waystone or Landmark.Mystery or Landmark.Currency or Landmark.Rare or Landmark.Violet or Landmark.Golden)
            .Select(s=>(Start:Project(s,radius),Phases:(from dx in new[]{-.36,0,.36} from dy in new[]{-.36,0,.36}
                where dx!=0||dy!=0 select Project(s,radius,dx,dy)).ToArray())).ToArray();
        foreach(var (start,phases) in shapes){
            int hi=grid[Array.IndexOf(start.V,start.V.Max())],lo=grid[Array.IndexOf(start.V,start.V.Min())];
            int diff=Math.Max(20,(int)((start.V.Max()-start.V.Min())*.22));
            var kind=start.Kind;
            for(int y=top;y<bottom;y++)
            for(int k=W*y+left;k<W*y+right;k++){
                int peak=gray[k+hi];
                if(kind!=Landmark.Violet&&peak-gray[k+lo]<diff)continue;
                int px=rgb[k+hi],r=px>>16&255,g=G(px),b=px&255;
                if(!(kind switch{
                    Landmark.Light=>b>166&&g>150&&b>r,
                    Landmark.Special=>b>130&&b>r&&g>113,
                    Landmark.Currency or Landmark.Rare or Landmark.Golden=>r>b+28&&g>104,
                    Landmark.Mystery=>r>b+10&&r>124,
                    Landmark.Violet=>b>72&&b>g+8&&r>g+6,
                    _=>peak>105
                }))continue;
                int sum=0,sq=0,dot=0;
                for(int i=0;i<n;i++){
                    int v=gray[k+grid[i]];
                    sum+=v;sq+=v*v;dot+=start.V[i]*v;
                }
                double mean=(double)sum/n,energy=sq-mean*sum;
                if(energy<150*n)continue;
                double score=(dot-mean*start.Sum)/Math.Sqrt(energy*start.Energy);
                if(score<(kind==Landmark.Violet?.35:.56))continue;
                foreach(var sig in phases){
                    dot=0;
                    for(int i=0;i<n;i++)dot+=gray[k+grid[i]]*sig.V[i];
                    score=Math.Max(score,(dot-mean*sig.Sum)/Math.Sqrt(energy*sig.Energy));
                }
                if(score<(kind switch{Landmark.Currency=>.84,Landmark.Rare or Landmark.Golden=>.90,
                    Landmark.Light=>.85,Landmark.Violet=>.74,_=>.82}))continue;
                int evidence=0,gold=0;
                foreach(int off in grid){
                    int p=rgb[k+off];r=p>>16&255;g=G(p);b=p&255;
                    if(r>=222&&g>175&&b<140)gold++;
                    if(kind switch{
                        Landmark.Light=>b>144&&b>r+30,
                        Landmark.Special=>b>150&&g>129&&b>=r,
                        Landmark.Currency or Landmark.Rare=>r>112&&r>b+35&&g>b+13&&g>=85,
                        Landmark.Golden=>r>178&&r>b+75&&g>110,
                        Landmark.Violet=>b>89&&b>g+26&&r>g+12,
                        Landmark.Mystery=>r>156&&r>b+21&&g>120,
                        _=>gray[k+off]>142&&Math.Abs(r-b)<50
                    })evidence++;
                }
                if(evidence*(kind switch{
                    Landmark.Currency or Landmark.Rare=>6,
                    Landmark.Mystery or Landmark.Waystone=>24,Landmark.Violet=>12,_=>8
                })<n)continue;
                if(kind==Landmark.Violet){
                    bool clearShape=score>=.94;
                    if(evidence*(clearShape?13:10)<n)continue;
                    int central=0;
                    for(int dy=-1;dy<=1;dy++)
                    for(int dx=-1;dx<=1;dx++){
                        int tint=rgb[k+dy*W+dx];
                        if((tint&255)>G(tint)+22&&(tint>>16&255)>G(tint)+9)central++;
                    }
                    if(central<(clearShape?2:3))continue;
                }
                if(kind==Landmark.Currency&&score<.90){
                    int dark=0,bright=0;
                    foreach(int off in grid){
                        if(gray[k+off]<54)dark++;
                        if(gray[k+off]>166)bright++;
                    }
                    // A shaded coin can lose every specular highlight. It
                    // must still have a bright cap, gold body and dark foot.
                    bool shaded=score>=.85&&peak-gray[k+lo]>=100&&evidence*5>=2*n;
                    if(dark*5<n||(!shaded&&bright<2)||gray[k]>150||evidence*4<n)continue;
                }
                var detected=kind is Landmark.Currency or Landmark.Rare?(gold*11>=n?Landmark.Rare:Landmark.Currency):kind;
                if(kind is Landmark.Currency or Landmark.Rare&&!ChestCore(k,radius,detected==Landmark.Rare))continue;
                matches.Add(new(detected,new((int)Math.Round(k%W/scale),(int)Math.Round(y/scale)),score));
            }
        }
        // The red stamp can be darker than the ground. Require a free rim,
        // a filled left edge, both horizontal edges and an opening on the right.
        bool Red(int p)=>(p>>16&255)>70&&(p>>16&255)*5>9*G(p)&&(p&255)<59;
        var stamps=Marks.Value.Where(m=>m.Kind==Landmark.Unique).Select(m=>Project(m,radius)).ToArray();
        int side=2*radius+1;
        for(int y=top;y<bottom;y++)
        for(int k=W*y+left;k<W*y+right;k++){
            if(!Red(rgb[k-S(2)-W])||!Red(rgb[k+W*S(2)])||Red(rgb[k+W*radius]))continue;
            int rim=0,body=0,stem=0,gap=0,cap=0,foot=0,sideEdge=0;
            for(int i=0;i<n;i++){
                int p=rgb[k+grid[i]];
                double x=(i%side-radius)/scale,v=(i/side-radius)/scale;
                if(x>=1&&x<=3&&v>=-2&&v<=.5&&!RedStroke(p))gap++;
                if(!Red(p))continue;
                if(Math.Abs(x)>4.6||v< -6.1||v>3.6){rim++;continue;}
                if(RedStroke(p))body++;
                if(x< -1)stem++;
                if(x>2)sideEdge++;
                if(v< -2.5)cap++;
                if(v>1)foot++;
            }
            if(rim>3||body<n*.19||stem<n*.11||cap<n*.055||foot<n*.055||sideEdge<n*.06||gap<1)continue;
            bool silhouette=false;
            foreach(var stamp in stamps){
                if(PatchScore(gray,k,grid,stamp.V)>.29){silhouette=true;break;}
            }
            int hole=k+S(2);
            if(!silhouette||gap==1&&Math.Min(gray[hole],gray[hole+W])>60)continue;
            matches.Add(new(Landmark.Unique,new((int)Math.Round(k%W/scale),(int)Math.Round(y/scale)),.76));
        }
        return matches;
    }

    // Bright metallic spikes and flags can have the same outline as gold
    // loot. Check for a warm, saturated core inside the dark rim.
    bool ChestCore(int k,int radius,bool rare)
    {
        int side=radius/2,n=0,warm=0,blue=0,red=0;
        for(int y=-side;y<=side;y++)
        for(int x=-side;x<=side;x++){
            int p=rgb[k+y*W+x],r=p>>16&255,g=G(p),b=p&255;
            if(r>b+38&&g>b+15)warm++;
            n++;blue+=b;red+=r;
        }
        return warm*3>=n&&red-blue>n*(rare?95:39)&&blue<n*90;
    }
}
