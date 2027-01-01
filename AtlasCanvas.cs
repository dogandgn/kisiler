using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using static Kisiler.AtlasTree;
using static Kisiler.Style;

namespace Kisiler;

internal sealed class AtlasCanvas:Control
{
    readonly Bitmap texture,dimmed;
    internal FarmProfile Draft=FarmProfile.Default;
    internal int Selected=-1;
    internal int[] Matches=[];
    internal Action<int,bool>? Activate;
    internal Action<int>? Inspect;
    int hover=-1;
    float zoom=1;
    PointF pan;
    Point? down;
    PointF original;
    bool dragging;
    internal AtlasCanvas(){
        Name="tree";TabStop=true;DoubleBuffered=true;ResizeRedraw=true;BackColor=C("090909");
        AccessibleRole=AccessibleRole.Diagram;
        AccessibleName="Expedition passive tree";
        AccessibleDescription="Arrows to move, Enter to allocate, Delete to refund";
        using var stream=Vision.Resource("ExpeditionTree.png");
        using var raw=new Bitmap(stream);
        texture=new Bitmap(raw);
        dimmed=new(texture.Width,texture.Height);
        using var g=Graphics.FromImage(dimmed);
        using var attr=new ImageAttributes();
        var matrix=new ColorMatrix{Matrix00=.34f,Matrix11=.38f,Matrix22=.43f,Matrix44=1};
        attr.SetColorMatrix(matrix);
        g.DrawImage(texture,new Rectangle(0,0,texture.Width,texture.Height),0,0,texture.Width,texture.Height,GraphicsUnit.Pixel,attr);
    }
    float Factor=>Math.Max(.01f,Math.Min(Width/780f,Height/700f)*zoom);
    float X=>(Width-780*Factor)/2+pan.X;
    float Y=>(Height-700*Factor)/2+pan.Y;
    internal Point Pixel(int i)=>Point.Round(new PointF(X+Nodes[i].X*Factor,Y+Nodes[i].Y*Factor));
    internal int Hit(Point p){
        int found=-1;
        float best=float.MaxValue;
        for(int i=0;i<Nodes.Length;i++){
            var center=Pixel(i);
            float d=MathF.Pow(p.X-center.X,2)+MathF.Pow(p.Y-center.Y,2);
            if(d<best&&d<=MathF.Pow(Math.Max(11,(Nodes[i].Radius+5)*Factor),2)){best=d;found=i;}
        }
        return found;
    }
    internal void Fit(){pan=PointF.Empty;zoom=1;hover=-1;Invalidate();}
    void Limit(){
        float dx=Math.Max(0,(780*Factor-Width)/2),dy=Math.Max(0,(700*Factor-Height)/2);
        pan=new(Math.Clamp(pan.X,-dx,dx),Math.Clamp(pan.Y,-dy,dy));
    }
    internal void Zoom(float by,Point? anchor=null){
        var p=anchor??new Point(Width/2,Height/2);
        float x=(p.X-X)/Factor,y=(p.Y-Y)/Factor;
        zoom=Math.Clamp(zoom*by,1,3.8f);
        pan=new(pan.X+p.X-X-x*Factor,pan.Y+p.Y-Y-y*Factor);
        Limit();hover=-1;Invalidate();
    }
    internal void Reveal(int i){
        var p=Pixel(i);float m=42*Factor;
        if(p.X<m||p.X>Width-m||p.Y<m||p.Y>Height-m){
            pan=new(pan.X+Width/2-p.X,pan.Y+Height/2-p.Y);Limit();
        }
        hover=-1;Invalidate();
    }
    protected override void OnMouseWheel(MouseEventArgs e)=>Zoom(e.Delta>0?1.2f:1/1.2f,e.Location);
    protected override void OnMouseDown(MouseEventArgs e){
        Focus();
        if(e.Button==MouseButtons.Left){down=e.Location;original=pan;Capture=true;dragging=false;}
        if(e.Button==MouseButtons.Right&&Hit(e.Location) is int i&&i>=0)Activate?.Invoke(i,true);
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(down is Point p&&e.Button==MouseButtons.Left){
            if(dragging||Math.Abs(e.X-p.X)+Math.Abs(e.Y-p.Y)>5){
                dragging=true;hover=-1;Cursor=Cursors.SizeAll;
                pan=new(original.X+e.X-p.X,original.Y+e.Y-p.Y);Limit();Invalidate();
            }
            return;
        }
        int next=Hit(e.Location);
        Cursor=next>=0?Cursors.Hand:Cursors.Default;
        if(next!=hover){hover=next;Invalidate();}
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(e.Button!=MouseButtons.Left)return;
        int hit=Hit(e.Location);
        bool click=!dragging&&hit>=0&&down is Point p&&Hit(p)==hit;
        down=null;Capture=false;dragging=false;Cursor=Cursors.Default;
        if(click){
            if((ModifierKeys&Keys.Alt)!=0)Inspect?.Invoke(hit);
            else Activate?.Invoke(hit,false);
        }
    }
    protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();base.OnMouseLeave(e);}
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(key is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.Home or Keys.End){
            int i=key==Keys.Home?0:key==Keys.End?23:Selected<0?0:(Selected+(key is Keys.Left or Keys.Up?23:1))%24;
            Inspect?.Invoke(i);return true;
        }
        if(key is Keys.Enter or Keys.Space or Keys.Delete or Keys.Back){
            if(Selected>=0)Activate?.Invoke(Selected,key is Keys.Delete or Keys.Back);
            else Inspect?.Invoke(0);
            return true;
        }
        if(key is Keys.Add or Keys.Oemplus or Keys.Subtract or Keys.OemMinus or Keys.D0){
            if(key==Keys.D0)Fit();else Zoom(key is Keys.Add or Keys.Oemplus?1.2f:1/1.2f);
            return true;
        }
        return base.ProcessCmdKey(ref msg,key);
    }
    static GraphicsPath Edge(Node n){
        var start=n.Parent<0?Root:Nodes[n.Parent].Center;
        var path=new GraphicsPath();
        path.AddBezier(start.X,start.Y,(start.X+2*n.BendX)/3f,(start.Y+2*n.BendY)/3f,
            (n.X+2*n.BendX)/3f,(n.Y+2*n.BendY)/3f,n.X,n.Y);
        return path;
    }
    static Rectangle Circle(Point p,int r)=>new(p.X-r,p.Y-r,2*r,2*r);
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        var state=g.Save();g.TranslateTransform(X,Y);g.ScaleTransform(Factor,Factor);
        if(Draft.TreeMask!=All){
            g.DrawImage(dimmed,0,0,780,700);
            using var lit=new Region();lit.MakeEmpty();
            using var band=new Pen(Color.White,27);
            for(int i=0;i<Nodes.Length;i++){
                var n=Nodes[i];
                if(!Has(Draft.TreeMask,i))continue;
                using var path=Edge(n);path.Widen(band);lit.Union(path);
                using var area=new GraphicsPath();area.AddEllipse(Circle(n.Center,n.Radius+5));lit.Union(area);
            }
            using var root=new GraphicsPath();root.AddEllipse(Circle(Root,20));lit.Union(root);
            var clip=g.Save();g.SetClip(lit,CombineMode.Intersect);g.DrawImage(texture,0,0,780,700);g.Restore(clip);
        }else g.DrawImage(texture,0,0,780,700);
        using var disk=new SolidBrush(C("101a27"));
        using var serif=new Font("Georgia",25,FontStyle.Bold,GraphicsUnit.Pixel);
        using var align=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};
        using var preview=new Pen(Color.FromArgb(163,Gold),2.6f);
        uint pathMask=hover<0?0:PathTo(hover)&~Draft.TreeMask;
        for(int i=0;i<Nodes.Length;i++){
            var n=Nodes[i];
            if(Has(pathMask,i)){using var path=Edge(n);g.DrawPath(preview,path);}
            int option=Option(Draft,i);
            if(n.Example!=0&&option!=n.Example){
                g.FillEllipse(disk,Circle(n.Center,19));
                g.DrawString(option==0?"?":option.ToString(),serif,option==0?Brushes.SlateGray:Brushes.Wheat,Circle(n.Center,23),align);
            }
            bool match=Matches.Contains(i);
            if(Selected==i||hover==i||match){
                using var pen=new Pen(hover==i?Color.White:Selected==i?Mint:Gold,Math.Max(2.5f,2/Factor));
                g.DrawEllipse(pen,Circle(n.Center,n.Radius+7));
            }
        }
        g.Restore(state);
        if(Focused){using var line=new Pen(C("826945"));g.DrawRectangle(line,0,0,Width-1,Height-1);}
        if(hover>=0)Tooltip(g,hover);
    }
    void Tooltip(Graphics g,int i){
        var p=Pixel(i);var node=Nodes[i];int opt=Option(Draft,i);
        string name=Caption(i,opt);
        string desc=Description(i);
        int cost=System.Numerics.BitOperations.PopCount(PathTo(i)&~Draft.TreeMask);
        int remove=System.Numerics.BitOperations.PopCount(Descendants(i)&Draft.TreeMask);
        string hint=cost>0?$"Path cost   {cost}":$"Allocated   ·   Right click refunds {remove}";
        float d=Math.Clamp(Width/700f,.88f,1.5f);
        using var f=Style.Font(14*d);using var b=Style.Font(15*d,true);
        int w=Math.Min(Width-8,(int)(394*d)),inner=w-24;
        if(inner<=0)return;
        var rows=new List<(string Text,Font Face,Color Ink,int Height)>();
        void Line(string text,Font font,Color color){
            int height=(int)Math.Ceiling(g.MeasureString(text,font,inner).Height+5*d);
            rows.Add((text,font,color,height));
        }
        Line(name,b,Gold);
        Line(desc,f,Color.WhiteSmoke);
        for(int j=1;j<=node.Options.Length;j++){
            string line=Description(i,j);
            Line($"{j}   {line}"+(j==opt?"   ✓":""),f,j==opt?Gold:C("bbbedc"));
        }
        Line(hint,f,Mint);
        int h=rows.Sum(row=>row.Height)+14;
        if(h>Height-8){
            rows.Clear();
            Line(name,b,Gold);
            Line(Description(i,opt),f,Color.WhiteSmoke);
            Line(hint,f,Mint);
            h=rows.Sum(row=>row.Height)+14;
        }
        int off=(int)((node.Radius+9)*Factor);
        int x=Math.Clamp(p.X-w/2,4,Math.Max(4,Width-w-4)),y=p.Y-off-h;
        if(y<3)y=Math.Max(2,Math.Min(Height-h-3,p.Y+off));
        PanelBox(g,x,y,w,h,6,C("101415"),Border,true);
        int top=y+8;
        foreach(var row in rows){
            using var brush=new SolidBrush(row.Ink);
            g.DrawString(row.Text,row.Face,brush,new RectangleF(x+12,top,inner,row.Height));
            top+=row.Height;
        }
    }
    protected override void Dispose(bool disposing){if(disposing){texture.Dispose();dimmed.Dispose();}base.Dispose(disposing);}
}
