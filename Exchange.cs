using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Globalization;
using System.Runtime.InteropServices.WindowsRuntime;
namespace Kisiler;

sealed partial class Vision
{
    static int G(int c)=>(c>>8)&255;
    static bool Gold(int p)=>G(p)>132 && ((p>>16)&255)>G(p)-8 && G(p)-(p&255)>24;

    // Each exchange offer has a thin bright upper border, a square icon and a gold label.
    // Derive the rectangle from that border, independently of column, scroll position and tab.
    List<Rectangle> ExchangeRects()
    {
        var list=new List<Rectangle>();
        int dy=Math.Clamp((int)Math.Round(H/1040.0),1,4);
        for(int y=dy;y<H-20;y++)
        {
            int start=-1,end=0;
            for(int x=0;x<=W;x++)
            {
                int i=y*W+x;
                if(x<W && G(rgb[i])>=70 && G(rgb[i])-Math.Min(G(rgb[i+W*dy]),G(rgb[i+W*(dy+1)]))>=16)
                {
                    if(start<0)start=x;
                    end=x;
                    continue;
                }
                if(start<0 || x-end<=dy+1)continue;
                int w=end-start+1,s=start;
                start=-1;
                if(w<98||w>Math.Max(310,H*.25))continue;
                int h=(int)Math.Round(w/5.43);
                if(s<2||y+h+3>=H||s+w>=W-1)continue;
                int count=0,first=w,inside=0;
                for(int v=y+2;v<y+h-1;v++)
                for(int u=h;u<w-2;u++){
                    int c=rgb[v*W+s+u];
                    if(G(c)<100)inside++;
                    if(Gold(c)){count++;first=Math.Min(first,u);}
                }
                if(count<h*.9||first>h*1.45||inside<(w-h)*h*.5)continue;
                var box=new Rectangle(s-1,y,w+2,h);
                var prev=list.FindIndex(b=>b.IntersectsWith(box));
                if(prev<0)list.Add(box);
                else if(Math.Abs(list[prev].Y-y)<=dy+1 && list[prev].Width<=box.Width+dy*2)list[prev]=box;
            }
        }
        return list;
    }
    static string Canon(string name)=>string.Concat(name.ToLowerInvariant().Replace('ı','i').Replace("level","").Replace("lvl","").Where(char.IsLetterOrDigit));
    static int Distance(string a,string b)
    {
        Span<int> row=stackalloc int[b.Length+1];
        for(int i=0;i<=b.Length;i++)row[i]=i;
        for(int i=1;i<=a.Length;i++)
        {
            int diag=row[0];row[0]=i;
            for(int j=1;j<=b.Length;j++)
            {
                int above=row[j];
                row[j]=Math.Min(diag+(a[i-1]==b[j-1]?0:1),Math.Min(above,row[j-1])+1);
                diag=above;
            }
        }
        return row[b.Length];
    }
    readonly (string Key,string Text)[] names=Book.Seed.Items.Select(q=>(q.Key,Canon(q.Value.Name))).ToArray();
    string? Lookup(string label,bool recipe=false)
    {
        var s=Canon(label);if(s.Length<3 || s.Length>70)return null;
        // Levels are trailing numbers. OCR can also turn a possessive apostrophe
        // inside an item name into a digit. Treat that as a spelling error.
        var level=recipe?s.Reverse().TakeWhile(char.IsDigit).ToArray():null;
        int best=100,second=100;string? key=null;
        foreach(var item in names)
        {
            if(Math.Abs(item.Text.Length-s.Length)>s.Length*.33)continue;
            if(level!=null&&!level.SequenceEqual(item.Text.Reverse().TakeWhile(char.IsDigit)))continue;
            var score=Distance(s,item.Text);
            if(score<best){second=best;best=score;key=item.Key;}
            else if(score<second)second=score;
        }
        if(recipe)return second>best&&(best==0||best<=Math.Min(4,s.Length*.2)&&second-best>=2)?key:null;
        return best==0||best<=s.Length*.24 && second>best?key:null;
    }
    static int LabelHeight(Rectangle box,bool parchment)=>
        parchment&&box.Height<=23&&box.Width<=box.Height*12?72:86;
    // Rewards underneath the symbols are shorter and therefore enlarged more.
    // Allocate the full scaled label, including its right-aligned final word.
    internal static int RewardWidth(Rectangle box)=>
        (int)Math.Ceiling(box.Width*(double)LabelHeight(box,true)/box.Height);

    string[] Labels(List<Rectangle> boxes,bool parchment=false,int? retryHeight=null,bool mapTitle=false)
    {
        string[] ret=new string[boxes.Count];Array.Fill(ret,"");
        if(boxes.Count==0)return ret;
        try
        {
            var ocr=OcrEngine.TryCreateFromLanguage(new Language("en-US"))??OcrEngine.TryCreateFromUserProfileLanguages()
                ??OcrEngine.AvailableRecognizerLanguages.Select(OcrEngine.TryCreateFromLanguage).FirstOrDefault();
            if(ocr==null)return ret;
            const int margins=42;
            int width=parchment||mapTitle?boxes.Max(b=>retryHeight is int h?(int)Math.Ceiling(b.Width*(double)h/b.Height):RewardWidth(b))+margins:420;
            const int line=110;
            for(int offset=0;offset<boxes.Count;offset+=24)
            {
                int n=Math.Min(boxes.Count-offset,24);
                byte[] buffer=new byte[width*line*n];
                Array.Fill(buffer,(byte)255);
                for(int r=0;r<n;r++)
                {
                    var b=boxes[r+offset];
                    int target=retryHeight??LabelHeight(b,parchment);
                    double f=b.Height/(double)target;
                    for(int y=0;y<target-1;y++)
                    for(int x=0;x<width-margins;x++)
                    {
                        int u=b.Left+(parchment?0:b.Height)+(int)(x*f);
                        if(u>=b.Right-(parchment?0:1))break;
                        var p=rgb[(b.Top+(int)(y*f))*W+u];
                        if(mapTitle){
                            if((p>>16&255)>G(p)+28&&G(p)>(p&255)+30)
                                buffer[(line*r+12+y)*width+x+17]=(byte)Math.Clamp(315-G(p)*4,0,255);
                        }
                        else if(parchment)
                            buffer[(line*r+12+y)*width+x+17]=(byte)Math.Clamp(retryHeight.HasValue?(G(p)-65)*2.8:(G(p)-35)*2.4,0,255);
                        else if(b.Height<37)
                        {
                            int c=G(p);
                            if(c>78&&c-(p&255)>16&&((p>>16)&255)>c+2)
                                buffer[(line*r+12+y)*width+x+17]=(byte)Math.Clamp(390-c*2.15,0,255);
                        }
                        else if(Gold(p))buffer[(line*r+12+y)*width+x+17]=(byte)Math.Clamp(260-G(p)*1.16,0,255);
                    }
                }
                using var sb=new SoftwareBitmap(BitmapPixelFormat.Gray8,width,line*n,BitmapAlphaMode.Ignore);
                sb.CopyFromBuffer(buffer.AsBuffer());
                var read=ocr.RecognizeAsync(sb).AsTask().GetAwaiter().GetResult();
                foreach(var l in read.Lines)
                foreach(var word in l.Words){
                    var b=word.BoundingRect;int row=(int)((b.Y+b.Height/2)/line);
                    if(row>=0&&row<n)ret[offset+row]+=word.Text+" ";
                }
            }
        }
        catch(Exception e){if(Trace)Console.WriteLine("OCR "+e.Message);}
        return ret;
    }
    List<Hit> Exchange()
    {
        var boxes=ExchangeRects();
        List<Hit> results=[];
        if(boxes.Count==0||boxes.Count>120)return results;
        boxes=boxes.Where(b=>boxes.Count(c=>Math.Abs(c.Width-b.Width)<=4)>=3 || b.Width>=W*.095).ToList();
        var group=boxes.OrderByDescending(b=>boxes.Count(c=>Math.Abs(c.Width-b.Width)<=4)).FirstOrDefault();
        if(group.Width>0 && boxes.Count(b=>Math.Abs(b.Width-group.Width)<=4)>=4)
        {
            double pitch=group.Width*223.0/216;
            for(int i=0;i<boxes.Count;i++)
            {
                var b=boxes[i];int x=(int)Math.Round(group.Left+Math.Round((b.Left-group.Left)/pitch)*pitch);
                if(Math.Abs(b.Left-x)<group.Width*.22 && b.Width>=group.Width*.68 && b.Width<group.Width-3 && x>0 && x+group.Width<W && b.Y+group.Height<H)
                    boxes[i]=new(x,b.Y,group.Width,group.Height);
            }
        }
        var cells=boxes.Where(b=>Math.Abs(group.Width-b.Width)<=4).ToArray();
        if(cells.Length>=5)
        {
            // Reconstruct the columns when part of a border was hidden or softened by scaling.
            int tol=Math.Max(4,group.Width/25);
            var columns=cells.Select(b=>b.Left).Order().ToArray();
            List<int> xs=[];
            foreach(var x in columns)
            {
                if(xs.Any(v=>Math.Abs(v-x)<tol))continue;
                var set=columns.Where(v=>Math.Abs(v-x)<tol).ToArray();
                if(set.Length>=2)xs.Add(set[set.Length/2]);
            }
            if(xs.Count is 2 or 3)
            {
                int pitch=(int)Math.Round(group.Width*47.2/216);
                foreach(int y in cells.SelectMany(b=>new[]{b.Y,b.Y+pitch,b.Y-pitch}).Distinct())
                foreach(int x in xs)
                {
                    if(y<0||boxes.Any(b=>Math.Abs(x-b.Left)<tol&&Math.Abs(y-b.Y)<group.Height*.85))continue;
                    if(x+group.Width>=W||y+group.Height>=H)continue;
                    int n=0,dark=0;for(int j=2;j<group.Height-1;j++)for(int u=group.Height;u<group.Width;u++)
                    {
                        int color=rgb[(y+j)*W+x+u];
                        if(Gold(color))n++;
                        if(G(color)<80)dark++;
                    }
                    if(n>group.Height*1.5&&dark>group.Width*group.Height*.48)boxes.Add(new(x,y,group.Width,group.Height));
                }
                boxes=boxes.Where(b=>xs.Any(x=>Math.Abs(b.Left-x)<tol)||Math.Abs(b.Width-group.Width)>6).ToList();
            }
        }
        var texts=Labels(boxes);
        for(int i=0;i<boxes.Count;i++)
        {
            var b=boxes[i];
            var name=Lookup(texts[i]);
            int side=b.Height-1;
            var icon=name==null?Read(new Rectangle(b.Left+1,b.Top+1,side,side),true):null;
            if(Trace)Console.WriteLine($"Ange {b} '{texts[i]}' {name} image={icon?.Key}");
            string? key=name??(icon?.Score>(cells.Length>=5?.89:.93)?icon.Key:null);
            if(key==null)continue;
            results.Add(new(b,key,null,false,name!=null?1:icon!.Score,true,icon?.Variants));
        }
        return results;
    }
}
