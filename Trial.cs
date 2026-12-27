namespace Kisiler;

sealed partial class Vision
{
    // The reward frame follows the Trialmaster. Its top may be behind a tooltip.
    // Look for the two gold rails, dark inset and copper bands along the bottom.
    internal Rectangle TrialGrid()
    {
        int size=S(111),pad=S(24);
        if(size<44)return Rectangle.Empty;
        int startX=Math.Max(pad,W/2-S(675)),endX=Math.Min(W-pad,W/2+S(675))-size;
        int startY=Math.Max(pad,H/2-S(380)),endY=Math.Min(H-pad,H/2+S(215))-size;
        bool Copper(int p)
        {
            int r=(p>>16)&255,g=(p>>8)&255,b=p&255;
            return r>=49 && r>g*1.23 && g>b*1.18 && r>b*1.7;
        }
        int Band(int origin,int step,int stride,int width)
        {
            int count=0;
            for(int j=1;j<=10;j++){
                int p=origin+(j*size/11)*step;
                for(int i=0;i<width;i++,p+=stride)
                    if(Copper(rgb[p]))count++;
            }
            return count*100/(10*width);
        }
        int Dark(int origin,int step)
        {
            int n=0;
            for(int j=1;j<=10;j++){
                int p=rgb[origin+j*size/11*step];
                if((p&255)<32 && G(p)<32 && ((p>>16)&255)<38)n++;
            }
            return n;
        }
        // The thin central divider is lighter than the inset. It gives the
        // cell origin to within a pixel even when the border is antialiased.
        int Divider(int origin,int step,int stride)
        {
            int sum=0;
            for(int j=1;j<=10;j++){
                int p=origin+j*size/11*step;
                int light=G(rgb[p]),edge=G(rgb[p-S(2)*stride]);
                sum+=Math.Clamp(light-edge,0,45);
            }
            return sum/10;
        }
        int first=S(2),width=S(6),far=S(15),outer=S(5),inset=S(3);
        int best=0,edgeOffset=S(5)*W;
        Rectangle grid=Rectangle.Empty;
        for(int y=startY;y<endY;y++)
        for(int x=startX;x<endX;x++)
        {
            int left=y*W+x,right=left+size,bottom=left+size*W;
            // Fast rejection before sampling the whole perimeter.
            int edge=bottom+edgeOffset;
            if(!Copper(rgb[edge+size/4])||!Copper(rgb[edge+size*3/4])||
               !Copper(rgb[edge+size/2]))continue;
            int dark=Dark(bottom-inset*W,1);
            if(dark<7)continue;
            int lower=Band(bottom+first*W,1,W,width);
            if(lower<38)continue;
            int a=Band(left-first,W,-1,width),b=Band(right+first,W,1,width);
            if(a<32||b<32)continue;
            int outerBand=Band(bottom+far*W,1,W,outer);
            if(outerBand<35)continue;
            int sides=Dark(left+inset,W)+Dark(right-inset,W);
            if(sides<13)continue;
            int vertical=Divider(left+size/2,W,1),horizontal=Divider(left+size/2*W,1,W);
            if(Math.Min(vertical,horizontal)<7)continue;
            int score=a+b+lower+outerBand+5*(dark+sides)+6*(vertical+horizontal)
                +3*(Dark(left+size/2-inset,W)+Dark(left+(size/2-inset)*W,1));
            if(score>best){grid=new(x,y,size,size);best=score;}
        }
        return grid;
    }

    Hit[] TrialRewards(Rectangle grid)
    {
        var hits=new List<Hit>(4);
        int k=grid.Width/2,margin=S(4);
        for(int row=0;row<2;row++)
        for(int col=0;col<2;col++)
        {
            var box=new Rectangle(grid.X+col*(grid.Width-k),grid.Y+row*(grid.Height-k),k,k);
            var hit=Read(box,trial:true);
            if(hit==null){
                // Empty slots have a faint dark relief. Do not assign the nearest
                // icon's price to visible artwork that didn't match confidently.
                int bright=0;
                for(int j=margin;j<k-margin;j++)
                for(int i=margin;i<k-margin;i++){
                    int p=rgb[(box.Top+j)*W+box.Left+i];
                    if(((p>>16)&255)+G(p)+(p&255)>240)bright++;
                }
                if(bright<k*k*.008)continue;
                hit=new(box,"",null,false,0,Reward:new(""));
            }
            hits.Add(hit with {Inventory=false,TrialColumn=col});
        }
        return hits.ToArray();
    }
}
