using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Kisiler;

// A visible TAB contour is evidence of an edge, not a collision mesh.
// Only use it to break near-ties between centres and to flag uncertain stops.
// The approved site and its immutable worker snapshots share this calculation.
sealed class GroundEdges(Rectangle bounds,byte[] band)
{
    internal bool Near(Point p)=>bounds.Contains(p)&&band[(p.Y-bounds.Top)*bounds.Width+p.X-bounds.Left]!=0;
    internal static Lazy<GroundEdges?>? For(DeskPicture? map)=>
        map?.Contours is {Length:>0}?new(()=>Read(map)):null;
    static GroundEdges? Read(DeskPicture map)
    {
        var b=map.Bounds;
        if(b.Width is <24 or >8192||b.Height is <24 or >1080)return null;
        using var image=map.TryDecode(true);
        if(image==null)return null;
        int w=image.Width,h=image.Height;
        if(Math.Abs((double)w/b.Width-(double)h/b.Height)>.08)return null;
        var ink=new byte[b.Width*b.Height];
        var row=new int[w];
        var bits=image.LockBits(new(Point.Empty,image.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try{
            for(int y=0;y<h;y++){
                Marshal.Copy(bits.Scan0+bits.Stride*y,row,0,w);
                int start=(int)((y+.5)*b.Height/h)*b.Width;
                for(int x=0;x<w;x++){
                    if((uint)row[x]>>24<96)continue;
                    ink[start+(int)((x+.5)*b.Width/w)]=1;
                }
            }
        }finally{image.UnlockBits(bits);}
        // Reject isolated icon fragments and dense patches. A local line
        // has support on both sides of the centre along its main axis.
        int stride=b.Width;
        byte[] near=new byte[ink.Length];
        for(int y=11;y<b.Height-11;y++)
        for(int x=11;x<stride-11;x++){
            int i=y*stride+x;
            if(ink[i]==0)continue;
            bool Long(int along,int across){
                int good=0;
                for(int t=-10;t<=10;t++){
                    int n=0;
                    for(int j=-10;j<=10;j++)n+=ink[i+along*t+across*j];
                    if(n is >=1 and <=5)good++;
                    if(good+10-t<17)return false;
                }
                return good>=17;
            }
            if(!Long(1,stride)&&!Long(stride,1))continue;
            for(int dy=-3;dy<=3;dy++)for(int dx=-4;dx<=4;dx++)
                if(dx*dx+dy*dy*1.6<=16)near[i+dy*stride+dx]=1;
        }
        return new(b,near);
    }
}
