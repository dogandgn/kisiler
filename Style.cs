using System.Drawing.Drawing2D;
using System.Drawing.Text;
namespace Kisiler;
static class Style
{
    public static Color C(string hex)=>ColorTranslator.FromHtml("#"+hex);
    public static readonly Color Bg=C("100f0e"),Panel=C("211d19"),Border=C("725834"),Ink=C("f3e8cf"),Dim=C("c2b49b"),Mint=C("99dec9"),Gold=C("ffda88"),Dark=C("261606"),Lilac=C("d6b9ff");
    public static Color Currency(UnitMode unit)=>unit==UnitMode.Chaos?Lilac:unit==UnitMode.Divine?Gold:Mint;
    public static float Dpi(Control c)=>(c as PanelWindow??c.Parent as PanelWindow)?.PanelScale??c.DeviceDpi/96f;
    public static Font Font(float n,bool bold=false)=>new("Segoe UI",n,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
    public static void Text(Graphics g,string s,float x,float y,float width,float height,float size,Color color,bool bold=false,bool right=false)
    {
        using var f=Font(size,bold);
        using var pen=new SolidBrush(color);
        using var format=new StringFormat{Alignment=right?StringAlignment.Far:StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap};
        g.DrawString(s,f,pen,new RectangleF(x,y,width,height),format);
    }
    public static void PanelBox(Graphics g,float x,float y,float w,float h,float r,Color color,Color? line=null,bool flat=false)
    {
        using var path=new GraphicsPath();r=Math.Min(r,6);
        path.AddPolygon(new PointF[]{new(x+r,y),new(x+w-r,y),new(x+w,y+r),new(x+w,y+h-r),new(x+w-r,y+h),new(x+r,y+h),new(x,y+h-r),new(x,y+r)});
        using Brush fill=flat?new SolidBrush(color):new LinearGradientBrush(new RectangleF(x,y,w,h),ControlPaint.Light(color,.055f),ControlPaint.Dark(color,.06f),90f);
        g.FillPath(fill,path);
        if(line is Color stroke){using var p=new Pen(stroke);g.DrawPath(p,path);}
    }
    public static void Prepare(Graphics g,float scale)
    {
        g.ScaleTransform(scale,scale);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
    }
    public static void Title(Graphics g,string s,float x,float y,float w,float h,float size,Color c)
    {
        using var f=new Font("Georgia",size,FontStyle.Regular,GraphicsUnit.Pixel);
        using var brush=new SolidBrush(c);
        using var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap};
        g.DrawString(s,f,brush,new RectangleF(x,y,w,h),fmt);
    }
    static LinearGradientBrush SurfaceShade(int w,int h)
    {
        var shade=new LinearGradientBrush(new Rectangle(0,0,w,h),C("30251c"),C("11100e"),90f);
        shade.InterpolationColors=new ColorBlend{Colors=[C("31251b"),C("171512"),C("110f0f"),C("211b15")],Positions=[0,.23f,.89f,1]};
        return shade;
    }
    // A recycled WinForms back buffer may still contain a sibling's pixels.
    // Fill every pixel, including clipped button corners, without asking Windows
    // to simulate transparency by replaying the parent window's paint events.
    public static void PaintBase(Control control,Graphics g,bool inPanel=false)
    {
        var prior=g.SmoothingMode;
        g.SmoothingMode=SmoothingMode.None; // No fractional coverage at the top and left edges.
        if(inPanel||control.Parent is not {} parent){
            using var fill=new SolidBrush(inPanel?Panel:Bg);
            g.FillRectangle(fill,control.ClientRectangle);
        }else{
            using var shade=SurfaceShade(Math.Max(1,parent.ClientSize.Width),Math.Max(1,parent.ClientSize.Height));
            shade.TranslateTransform(-control.Left,-control.Top,MatrixOrder.Append);
            g.FillRectangle(shade,control.ClientRectangle);
        }
        g.SmoothingMode=prior;
    }
    public static void Surface(Graphics g,int w,int h)
    {
        using var shade=SurfaceShade(w,h);
        g.FillRectangle(shade,0,0,w,h);
        using var frame=new Pen(Border);g.DrawRectangle(frame,3,3,w-7,h-7);
        using var line=new Pen(C("ad8852"));
        for(int i=0;i<4;i++){
            var a=g.Save();g.TranslateTransform(i%2==0?4:w-5,i<2?4:h-5);g.ScaleTransform(i%2==0?1:-1,i<2?1:-1);
            g.DrawLines(line,new Point[]{new(0,30),new(4,23),new(4,12),new(12,4),new(23,4),new(30,0)});
            g.DrawLines(line,new Point[]{new(0,14),new(5,5),new(14,0)});
            g.Restore(a);
        }
    }
    public static void Jewel(Graphics g,float x,float y,float s)
    {
        using var p=new Pen(C("c09d60"));
        PointF[] diamond=[new(x-s,y),new(x,y-s*1.32f),new(x+s,y),new(x,y+s*1.32f)];
        using var gradient=new LinearGradientBrush(new PointF(x-s,y-s),new PointF(x+s,y+s),C("e08257"),C("590e0a"));
        g.FillPolygon(gradient,diamond);g.DrawPolygon(p,diamond);
        g.DrawLine(p,x-s,y,x,y+s*.5f);g.DrawLine(p,x+s,y,x,y+s*.5f);
    }
    public static void Mark(Graphics g,float x,float y)
    {
        using var pen=new Pen(C("b18b53"));
        foreach(int d in new[]{1,-1})
        {
            g.DrawLines(pen,new PointF[]{new(x+3*d,y-6),new(x+11*d,y-3),new(x+31*d,y-6),new(x+22*d,y),new(x+9*d,y+1),new(x+4*d,y+6)});
            g.DrawLines(pen,new PointF[]{new(x+24*d,y),new(x+16*d,y+4),new(x+11*d,y+4),new(x+7*d,y+7)});
        }
        Jewel(g,x,y,6);
    }
    public static void Rule(Graphics g,int x,int y,int w){
        using var pen=new Pen(Border);g.DrawLine(pen,x,y,x+w,y);
        Jewel(g,x+w/2f,y,3);
    }
    public static void Card(Graphics g,Hit h,Book b,bool offline=false)
    {
        bool known=b.Items.TryGetValue(h.Key,out var q)&&q.Value>0&&double.IsFinite(q.Value);
        int w=316;
        Surface(g,w,179);
        string name=q?.Name??Book.Seed.Items.GetValueOrDefault(h.Key)?.Name??(h.Reward is {Name.Length:>0}?h.Reward.Title:Ui.Item);
        var group=h.Key.Length==0?h.Reward?.Kind:h.Key.Split('/')[0];
        Text(g,h.Source.ToUpperInvariant()+"   /   "+group,14,10,212,20,11,Dim,true);
        Text(g,h.Variants!=null?Ui.Variants:h.Ange?"× 1":h.Quantity is int qty?"× "+qty:Ui.Unknown,211,10,90,20,12,Dim,true,true);
        if(h.Variants is {} alt)name=alt.Length>3?name.Split(" (Level")[0]:Ui.Similar;
        Title(g,name,12,28,292,29,Math.Clamp(528f/name.Length,12,19),Gold);
        Rule(g,15,62,286);
        if(h.Variants is {} keys)
        {
            var rows=keys.Select(k=>b.Items.GetValueOrDefault(k)).Where(q=>q is {Value:>0}).OrderBy(q=>q!.Value).ToArray();
            if(rows.Length==0)Text(g,Ui.NoLeaguePrice,14,75,284,24,14,Gold);
            if(rows.Length>3)Text(g,Ui.Range,14,66,282,20,12,Dim);
            int y=rows.Length>3?88:69;
            foreach(var item in rows.Length>3?new[]{rows.First(),rows.Last()}:rows)
            {
                Text(g,item!.Name,14,y,209,21,12,Ink);
                Text(g,b.Price(item),208,y,93,21,12,Currency(b.Preferred(item)),true,true);y+=23;
            }
        }
        else if(known)
        {
            var unit=b.Preferred(q!);
            var qtyValue=h.Quantity??1;
            string price=b.Price(q!,qtyValue);
            bool stack=qtyValue>1;
            string basis=Book.Mode!=UnitMode.Auto?Ui.FixedUnit:q!.Market is "chaos" or "divine" or "exalted"?Ui.TopVolume:Ui.Estimate;
            Text(g,stack?Ui.Single:Ui.Display,14,69,79,21,13,Dim);
            Text(g,stack?b.Price(q!):basis,94,69,207,21,13,Ink,stack,true);
            Text(g,stack?Ui.Total:Ui.Each,14,94,96,26,14,Ink,true);
            Text(g,price,94,90,207,32,price.Length>14?17:22,Currency(unit),true,true);
            Text(g,b.Alternate(q!,qtyValue),14,119,287,18,12,Dim,false,true);
        }
        else if(h.Recipe||h.Trial)
        {
            Text(g,h.MissingPrice,14,73,282,25,16,Gold,true);
            Text(g,h.Reward is {Name.Length:0}?Ui.RewardRetry:Ui.RewardNoQuote,14,98,285,27,13,Dim);
        }
        else
        {
            Text(g,Ui.NotFound,14,73,282,25,16,Gold,true);
            Text(g,Ui.CheckExchange,14,98,285,27,13,Dim);
        }
        Rule(g,15,143,286);
        Text(g,"poe.ninja"+(offline?"  ·  "+Ui.Offline:b.Old?"  ·  "+Ui.Stale:""),14,148,157,22,11,offline||b.Old?Gold:Dim);
        Text(g,b.At,169,148,133,22,11,Dim,false,true);
    }
}
class Tip:Form
{
    protected override bool ShowWithoutActivation=>true;
    protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x080800A0;return p;}}
    protected override void WndProc(ref Message m)
    {
        if(m.Msg==0x84){m.Result=new IntPtr(-1);return;} base.WndProc(ref m);
    }
    public Tip()
    {
        AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;BackColor=TransparencyKey=Color.Fuchsia;Opacity=.95;
    }
    Hit? hit; Book? data; string note="";bool offline;
    public void Present(Point cursor,Rectangle area,Hit? h,Book b,bool old,string text="")
    {
        float scale=Math.Clamp(area.Height/1080f,.91f,1.7f);
        var size=new Size((int)Math.Ceiling((h==null?356:316)*scale),(int)Math.Ceiling((h==null?48:179)*scale));
        var origin=h==null?new Point(area.Left+(area.Width-size.Width)/2,area.Top+(int)(area.Height*.135)):OverlaySession.Place(area,cursor,size,(int)(22*scale));
        if(h is {Trial:true}){
            // Keep the whole 2x2 grid and both columns of prices visible.
            var cell=h.Box;
            cell.Offset(area.Location);
            var badge=Badges.BadgeBox(cell,h);
            int x=h.TrialColumn==0?badge.Left-size.Width-10:badge.Right+10;
            if(x>=area.Left&&x+size.Width<=area.Right)
                origin=new Point(x,Math.Clamp(cell.Top,area.Top,Math.Max(area.Top,area.Bottom-size.Height)));
        }
        bool changed=hit!=h||data!=b||text!=note||offline!=old||Size!=size;
        hit=h;data=b;note=text;offline=old;factor=scale;Bounds=new(origin,size);
        if(changed)Invalidate();
        if(!Visible)Show();
    }
    float factor=1;
    protected override void OnPaint(PaintEventArgs e)
    {
        Style.Prepare(e.Graphics,factor);
        if(hit!=null && data!=null)Style.Card(e.Graphics,hit,data,offline);
        else{
            Style.PanelBox(e.Graphics,1,1,353,45,10,Style.Bg,Style.Border);
            Style.Text(e.Graphics,note,14,3,328,40,13,Style.Mint,true);
        }
    }
}
