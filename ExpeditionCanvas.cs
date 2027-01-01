using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using static Kisiler.Style;

namespace Kisiler;

sealed class ExpeditionCanvas:Control
{
    readonly Dashboard app;
    readonly ExpeditionWindow window;
    Bitmap? image,contours;
    DeskPicture? photo;
    DigFrame? frame;
    float fit=1,zoom=1,unit=1;
    PointF center,pan;
    Point anchor;
    PointF panStart;
    bool pressed,drag;
    int pressedStone,moving=-1,hover,focusStone;
    internal bool Original,Texture=true,Loot=true,Special=true,Entrances=true,Route=true,Trail=true;
    readonly Dictionary<int,RectangleF> labels=[];
    readonly Dictionary<Marker,(PointF Center,float Radius)> symbols=[];
    readonly ToolTip tip=new(){InitialDelay=180,AutoPopDelay=6000};
    DigPlan? dragPlan,preview;
    Point proposed;
    float ScaleMap=>fit*zoom;
    static string L(string tr,string en)=>Ui.English?en:tr;
    static readonly Color cyan=C("83d8bd"),sky=C("88c4ff"),skip=C("f49e8b"),bg=C("11191b");
    internal ExpeditionCanvas(ExpeditionWindow window,Dashboard app)
    {
        this.app=app;this.window=window;TabStop=true;DoubleBuffered=true;ResizeRedraw=true;
        SetStyle(ControlStyles.Selectable,true);
        BackColor=bg;
        Disposed+=(_,_)=>{image?.Dispose();contours?.Dispose();tip.Dispose();};
    }
    internal void Reset()
    {
        image?.Dispose();image=null;contours?.Dispose();contours=null;photo=null;frame=null;pressed=false;drag=false;moving=-1;
        labels.Clear();symbols.Clear();tip.SetToolTip(this,"");
    }
    internal void UpdateMap(DeskPicture? next,float scale)
    {
        unit=scale;AccessibleName=L("Expedition haritası","Expedition map");
        AccessibleDescription=L("Oklarla taş seç. Enter ile incele. Home ile sığdır.","Select a stone with arrows. Enter to inspect. Home to fit.");
        if(frame!=app.Board||!ReferenceEquals(photo,next)){
            Reset();photo=next;frame=app.Board;
            if(next!=null){image=next.TryDecode();if(next.Contours!=null)contours=next.TryDecode(true);}
            focusStone=hover=0;FitMap();
        }
    }
    protected override void OnResize(EventArgs e){base.OnResize(e);if(frame!=null)FitMap();}
    internal void FitMap()
    {
        pan=default;zoom=1;
        if(frame!=null){
            var pts=frame.Marks.Where(m=>m.Kind!=Landmark.Player).Select(m=>m.P).ToList();
            if(pts.Count>0){
                int left=pts.Min(p=>p.X),top=pts.Min(p=>p.Y),right=pts.Max(p=>p.X),bottom=pts.Max(p=>p.Y);
                center=new((right+left)*.5f,(bottom+top)*.5f);
                fit=Math.Max(.05f,Math.Min((Width-60*unit)/(right-left+96),(Height-120*unit)/(bottom-top+80)));
            }
        }
        Invalidate();
    }
    internal PointF ToView(Point p)=>new(Width*.5f+pan.X+(p.X-center.X)*ScaleMap,Height*.5f+10*unit+pan.Y+(p.Y-center.Y)*ScaleMap);
    Point World(Point p)=>Point.Round(new PointF(center.X+(p.X-Width*.5f-pan.X)/ScaleMap,center.Y+(p.Y-Height*.5f-10*unit-pan.Y)/ScaleMap));
    internal void Zoom(double factor,Point? screen=null)
    {
        var p=screen??new(Width/2,Height/2);
        var before=World(p);zoom=Math.Clamp(zoom*(float)factor,.5f,5);
        var after=ToView(before);pan.X+=p.X-after.X;pan.Y+=p.Y-after.Y;Invalidate();
    }
    internal void Highlight(int id){hover=id;Invalidate();}
    internal void EnsureVisible(Point p)
    {
        var v=ToView(p);
        if(v.X<32||v.Y<58||v.X>Width-35||v.Y>Height-41){pan.X+=Width/2-v.X;pan.Y+=Height/2-v.Y;Invalidate();}
    }
    static float Dist(PointF p,PointF q)=>MathF.Sqrt((p.X-q.X)*(p.X-q.X)+(p.Y-q.Y)*(p.Y-q.Y));
    internal Marker? RewardAt(Point point)
    {
        if(!ClientRectangle.Contains(point)||point.Y>Height-30*unit)return null;
        foreach(var box in labels.Values)if(box.Contains(point))return null;
        foreach(var (mark,symbol) in symbols)
            if(Dist(point,symbol.Center)<=symbol.Radius)return mark;
        return null;
    }
    internal int At(Point point)
    {
        foreach(var (id,r) in labels)if(r.Contains(point))return id;
        // While assigning a book, the stone under a reward takes priority.
        if(app.dig.PendingBook==null&&RewardAt(point)!=null)return 0;
        var stones=app.BoardStones;
        int best=0;float distance=13*unit;
        for(int i=0;i<stones.Length;i++){
            float gap=Dist(point,ToView(stones[i].P));
            if(gap<distance){distance=gap;best=i+1;}
        }
        return best;
    }
    int Charge(Point p)
    {
        if(!Route||app.Reviewing||app.Planning||app.dig.PendingBook!=null||app.dig.Plan==null||RewardAt(p)!=null)return -1;
        return Array.FindIndex(app.dig.Plan.Steps,s=>Dist(ToView(s.Center),p)<14*unit);
    }
    protected override void OnMouseWheel(MouseEventArgs e){Zoom(e.Delta>0?1.18:.847,e.Location);}
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);Focus();
        if((e.Button==MouseButtons.Right||window.ChoosingPoint&&e.Button==MouseButtons.Left)&&frame!=null&&!app.Reviewing){
            int id=At(e.Location);
            window.EditField(RewardAt(e.Location)?.P??(id>0?app.BoardStones[id-1].P:World(e.Location)));
            return;
        }
        if(e.Button!=MouseButtons.Left||frame==null)return;
        pressed=true;Capture=true;drag=false;panStart=pan;anchor=e.Location;pressedStone=At(anchor);
        moving=(ModifierKeys&Keys.Shift)!=0?-1:Charge(anchor);dragPlan=app.dig.Plan;
        tip.SetToolTip(this,"");
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if(pressed){
            drag|=Dist(anchor,e.Location)>3;
            if(!drag)return;
            if(moving>=0&&dragPlan!=null){
                proposed=World(e.Location);
                var path=dragPlan.Steps.Select(s=>s.Center).ToArray();path[moving]=proposed;
                preview=DigPlanner.Evaluate(app.dig,path,app.Notes.Include,app.Notes.Skip,app.Notes.More);
                Cursor=preview==null?Cursors.No:Cursors.SizeAll;
            }else{pan=new(panStart.X+e.X-anchor.X,panStart.Y+e.Y-anchor.Y);Cursor=Cursors.SizeAll;}
            Invalidate();return;
        }
        int next=At(e.Location),step=Charge(e.Location);
        string hint="";
        if(next!=0){
            hint="R"+next;
            if(!app.Reviewing&&app.dig.Readings.TryGetValue(next,out var book)){
                var d=app.dig.Plan?.Decisions.FirstOrDefault(x=>x.Id==next);
                var r=book.Options.FirstOrDefault(o=>o.Row==d?.Row)??book.Pick;
                hint+="   "+r.Name+"   "+(r.Chaos.HasValue?Book.Num(r.Chaos.Value)+" C":"—");
                if(d!=null)hint+="\n"+DigOverlay.ReasonText(d);
            }
        }else if(step>=0)hint=L("Patlayıcıyı sürükle","Drag charge")+" #"+(step+1+app.dig.Placed.Count);
        else if(RewardAt(e.Location) is {} hit)hint=window.Describe(hit);
        else if(frame?.Triggers().Any(p=>Dist(e.Location,ToView(p))<10*unit)==true)
            hint=DigOverlay.Label(Landmark.Detonator);
        Cursor=step>=0?Cursors.SizeAll:next>0||RewardAt(e.Location)!=null?Cursors.Hand:Cursors.Default;
        if(tip.GetToolTip(this)!=hint)tip.SetToolTip(this,hint);
        if(hover!=next)Highlight(next);
    }
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);if(!pressed)Highlight(0);}
    protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture&&pressed)EndDrag();}
    void EndDrag(){pressed=drag=false;moving=-1;dragPlan=preview=null;Capture=false;Cursor=Cursors.Default;Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if(!pressed)return;
        if(drag&&moving>=0){
            if(preview!=null&&ReferenceEquals(app.dig.Plan,dragPlan)&&!app.Planning)app.EditDesk(preview);
            else app.DeskStatus(L("Menzil veya taş seçimi uygun değil. Eski konum korundu.","Out of reach or violates a choice. Position kept."));
        }else if(!drag){
            if(frame?.NeedsChoice==true&&frame.SelectSite(World(e.Location)).Site is {} site)app.SwitchSite(site.Selected);
            else if(pressedStone>0)window.SelectStone(pressedStone);
            else if(RewardAt(e.Location) is {} hit)window.SelectTarget(hit);
        }
        EndDrag();
    }
    internal bool OpenFocused()
    {
        if(focusStone<=0||focusStone>app.BoardStones.Length)return false;
        window.SelectStone(focusStone);return true;
    }
    protected override bool IsInputKey(Keys key)=>key is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Enter||base.IsInputKey(key);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        int count=app.BoardStones.Length;
        if(e.KeyCode is Keys.Add or Keys.Oemplus)Zoom(1.2);
        else if(e.KeyCode is Keys.Subtract or Keys.OemMinus)Zoom(.83);
        else if(count!=0&&e.KeyCode is Keys.Left or Keys.Right or Keys.Up or Keys.Down){
            int delta=e.KeyCode is Keys.Left or Keys.Up?-1:1;
            focusStone=focusStone==0?1:(focusStone+delta+count-1)%count+1;
            EnsureVisible(app.BoardStones[focusStone-1].P);Highlight(focusStone);
        }else if(e.KeyCode==Keys.Enter){e.Handled=OpenFocused();return;}
        else{base.OnKeyDown(e);return;}
        e.Handled=true;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(bg);labels.Clear();symbols.Clear();
        if(photo!=null&&image!=null){
            var at=ToView(photo.Bounds.Location);
            var dest=new RectangleF(at.X,at.Y,photo.Bounds.Width*ScaleMap,photo.Bounds.Height*ScaleMap);
            if(Texture||Original)g.DrawImage(image,dest);
            if(!Original){
                using var wash=new SolidBrush(Color.FromArgb(185,8,15,18));
                g.FillRectangle(wash,ClientRectangle);
                if(contours!=null)g.DrawImage(contours,dest);
            }
        }
        using var grid=new Pen(Color.FromArgb(20,148,180,175));
        int spacing=Math.Max(32,(int)(62*unit));
        if(!Original||frame==null){
            for(int x=Width/2%spacing;x<Width;x+=spacing)g.DrawLine(grid,x,0,x,Height);
            for(int y=Height/2%spacing;y<Height;y+=spacing)g.DrawLine(grid,0,y,Width,y);
        }
        if(frame==null){
            var c=new PointF(Width/2,Height*.43f);
            using var outer=new Pen(C("4a534d"),1.4f);
            for(int i=0;i<3;i++)Circle(g,outer,c,(41+11*i)*unit);
            for(int i=0;i<16;i++){
                double a=i*Math.PI/8;
                PointF V(int r)=>new(c.X+(float)Math.Cos(a)*r*unit,c.Y+(float)Math.Sin(a)*r*unit);
                g.DrawLine(outer,V(48),V(i%4==0?72:57));
            }
            using var needle=new SolidBrush(Gold);
            g.FillPolygon(needle,new PointF[]{new(c.X+13,c.Y-36),new(c.X+5,c.Y+6),new(c.X-13,c.Y+36),new(c.X-5,c.Y-6)});
            Center(g,L("TAB haritasını aç","Open the TAB map"),Width/2,c.Y+95*unit,22,Gold);
            Center(g,Shortcuts.Current.MapName+L(" ile Expedition alanını kaydet"," to capture your Expedition"),Width/2,c.Y+128*unit,14,Dim);
        }else DrawBoard(g,frame);
        using var border=new Pen(Focused?Gold:C("4b5149"));g.DrawRectangle(border,0,0,Width-1,Height-1);
    }
    void Center(Graphics g,string title,float x,float y,int size,Color ink){
        using var f=Style.Font(size*unit,true);using var brush=new SolidBrush(ink);
        using var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};
        g.DrawString(title,f,brush,x,y,fmt);
    }
    static void Circle(Graphics g,Pen pen,PointF p,float r)=>g.DrawEllipse(pen,p.X-r,p.Y-r,r*2,r*2);
    // Spread only the drawn symbols. The route, map and hit locations of
    // charges and stones stay in map coordinates even when zoomed out.
    internal bool Showing(Landmark k)=>k switch{Landmark.Light=>Entrances,Landmark.Special=>Special,Landmark.Field=>true,_=>Loot};
    void DrawRewards(Graphics g,List<RectangleF> occupied,PointF[] stones)
    {
        static RectangleF Box(PointF p,float pad)=>new(p.X-pad,p.Y-pad,2*pad,2*pad);
        var displaced=new List<Marker>();
        foreach(var mark in window.MapItems){
            if(!Showing(mark.Kind))continue;
            var p=ToView(mark.P);
            var box=Box(p,9*unit);
            if(occupied.Exists(o=>o.IntersectsWith(box))){displaced.Add(mark);continue;}
            symbols[mark]=(p,9*unit);occupied.Add(box);
        }
        using var line=new Pen(Ink,1.25f*unit);
        foreach(var mark in displaced){
            var origin=ToView(mark.P);
            // Keep tight pairs together. Only the clickable glyph may move.
            float pad=stones.Any(s=>Dist(s,origin)<15*unit)?7*unit:9*unit;
            var nearest=occupied.MinBy(b=>Dist(origin,new(b.X+b.Width/2,b.Y+b.Height/2)));
            float angle=MathF.Atan2(origin.Y-nearest.Y-nearest.Height/2,origin.X-nearest.X-nearest.Width/2);
            PointF p=origin;
            for(int i=0;i<16*24;i++){
                int direction=(i%16+1)/2*(i%2==0?-1:1);
                int ring=1+i/16;
                float dist=(ring<=12?ring*2:(ring-6)*4)*unit,a=angle+direction*MathF.PI/8;
                p=new(origin.X+dist*MathF.Cos(a),origin.Y+dist*MathF.Sin(a));
                var box=Box(p,pad);
                if(!occupied.Exists(o=>o.IntersectsWith(box)))break;
            }
            symbols[mark]=(p,pad);occupied.Add(Box(p,pad));
            line.Color=MapSymbols.Tint(mark.Kind);
            g.DrawLine(line,origin,p);
        }
        foreach(var (mark,symbol) in symbols){
            var p=symbol.Center;
            MapSymbols.Draw(g,mark.Kind,p,symbol.Radius/9,app.dig.IsGround(mark));
            if(mark==window.Picked){
                using var selected=new Pen(Gold,2*unit);
                Circle(g,selected,p,12*unit);Circle(g,selected,ToView(mark.P),2*unit);
            }
        }
    }
    void Legend(Graphics g)
    {
        var groups=symbols.Keys.GroupBy(m=>(m.Kind,Blocked:app.dig.IsGround(m))).ToArray();
        float slot=Math.Min(115*unit,Width/(float)groups.Length);
        bool full=slot>=99*unit;
        float start=(Width-slot*groups.Length)/2;
        foreach(var group in groups){
            float mid=Height-15*unit;
            MapSymbols.Draw(g,group.Key.Kind,new(start+(full?11:slot*.28f/unit)*unit,mid),Math.Min(unit,slot/33f),group.Key.Blocked);
            string name=full?(group.Key.Blocked?L("Engel","Block"):MapSymbols.Short(group.Key.Kind))+"  ":"";
            Center(g,name+group.Count(),start+slot*.5f+9*unit,mid,12,Ink);
            start+=slot;
        }
    }
    void DrawBoard(Graphics g,DigFrame map)
    {
        var run=app.dig;var plan=app.Reviewing||!Route?null:run.Plan;
        bool editing=moving>=0&&drag&&plan==dragPlan;
        if(editing&&preview!=null)plan=preview;
        using var under=new Pen(bg,4*unit);
        var triggers=map.Triggers();
        var points=app.BoardStones.Select(s=>ToView(s.P)).ToArray();
        var occupied=points.Select(p=>new RectangleF(p.X-6*unit,p.Y-6*unit,12*unit,12*unit)).ToList();
        foreach(var start in triggers){
            var p=ToView(start);
            float r=9*unit;
            PointF[] pts=[new(p.X,p.Y-r),new(p.X+r,p.Y),new(p.X,p.Y+r),new(p.X-r,p.Y)];
            using var b=new SolidBrush(Gold);g.DrawPolygon(under,pts);g.FillPolygon(b,pts);
            var caption=triggers.Length==2?(start==triggers[0]?"A":"B"):"Detonator";
            float w=(caption.Length>1?80:28)*unit;
            float left=triggers.Length==1?Math.Max(4*unit,p.X-w+8*unit):p.X-w/2;
            var rect=new RectangleF(left,p.Y-34*unit,w,21*unit);
            if(occupied.Exists(o=>o.IntersectsWith(rect))){
                foreach(var (dx,dy) in new[]{(-.5f,-34),(0f,-34),(-1f,-34),(-.5f,13),(0f,13),(-1f,13)}){
                    var alt=new RectangleF(p.X+w*dx,p.Y+dy*unit,w,rect.Height);
                    if(!ClientRectangle.Contains(Rectangle.Ceiling(alt))||occupied.Exists(o=>o.IntersectsWith(alt)))continue;
                    rect=alt;break;
                }
            }
            occupied.Add(rect);occupied.Add(new(p.X-r,p.Y-r,r*2,r*2));
            PanelBox(g,rect.Left,rect.Top,w,rect.Height,3,bg,Gold,true);
            Center(g,caption,rect.Left+w/2,rect.Top+10*unit,12,Gold);
        }
        if(!app.Reviewing&&run.Terrain.Length>0){
            using var stripes=new HatchBrush(HatchStyle.ForwardDiagonal,Color.FromArgb(145,skip),Color.FromArgb(56,Color.DarkRed));
            using var rim=new Pen(skip,1.5f*unit);
            foreach(var zone in run.Terrain){
                var p=ToView(zone.At);
                float rx=(float)(DigPlanner.RadiusX*zone.ZoneRadius*ScaleMap),ry=(float)(DigPlanner.RadiusY*zone.ZoneRadius*ScaleMap);
                g.FillEllipse(stripes,p.X-rx,p.Y-ry,2*rx,2*ry);
                g.DrawEllipse(rim,p.X-rx,p.Y-ry,2*rx,2*ry);
            }
        }
        var placements=new List<(PointF P,Color Tint,int Number)>();
        if(!app.Reviewing&&triggers.Length==1){
            var from=ToView(triggers[0]);
            void DrawCharge(Point at,double size,int n,Color color,bool dashed){
                var point=ToView(at);
                using var stroke=new Pen(color,1.9f*unit);
                using var fog=new SolidBrush(Color.FromArgb(29,color));
                g.DrawLine(under,from,point);g.DrawLine(stroke,from,point);
                float rx=(float)(DigPlanner.RadiusX*size*ScaleMap),ry=(float)(DigPlanner.RadiusY*size*ScaleMap);
                if(dashed)stroke.DashStyle=DashStyle.Dash;
                g.FillEllipse(fog,point.X-rx,point.Y-ry,2*rx,2*ry);
                g.DrawEllipse(stroke,point.X-rx,point.Y-ry,2*rx,2*ry);
                placements.Add((point,color,n));
                occupied.Add(new(point.X-12*unit,point.Y-12*unit,24*unit,24*unit));
                from=point;
            }
            if(Trail)for(int i=0;i<run.Placed.Count;i++)DrawCharge(run.Placed[i],run.PlacedRadius[i],i+1,sky,false);
            else from=ToView(run.Origin);
            if(plan!=null)for(int i=0;i<plan.Steps.Length;i++)
                DrawCharge(editing&&i==moving?proposed:plan.Steps[i].Center,run.RadiusFactor,run.Placed.Count+i+1,
                    editing&&preview==null&&i==moving?skip:i==0?Gold:cyan,i!=0);
        }
        foreach(var (p,tint,n) in placements){
            using var brush=new SolidBrush(tint);float r=10.5f*unit;
            Circle(g,under,p,r);g.FillEllipse(brush,p.X-r,p.Y-r,r*2,r*2);
            Center(g,n.ToString(),p.X,p.Y,12,bg);
        }
        DrawRewards(g,occupied,points);
        for(int i=0;i<points.Length;i++){
            int id=i+1;var p=points[i];
            bool selected=app.SelectedStone==id||hover==id;
            var tint=app.Reviewing?Lilac:!run.Readings.ContainsKey(id)?Gold:plan==null?cyan:
                !plan.Included.Contains(id)?skip:plan.Decisions[id-1].Reason switch{
                    DigReason.Placed=>sky,DigReason.Check=>Gold,_=>cyan};
            bool onBomb=placements.Any(b=>Dist(b.P,p)<13*unit);
            using var stroke=new Pen(tint,selected?2.4f:1.2f);
            if(selected)Circle(g,stroke,p,(onBomb?16:10)*unit);
            if(!onBomb){
                using var dot=new SolidBrush(tint);
                Circle(g,under,p,5*unit);g.FillEllipse(dot,p.X-5*unit,p.Y-5*unit,10*unit,10*unit);
            }
            RectangleF box=default;
            foreach(int radius in new[]{27,42,58,76,96,118}){
                foreach(var (dx,dy) in new[]{(1,0),(-1,0),(0,-1),(0,1),(1,-1),(-1,-1),(1,1),(-1,1)}){
                    box=new(p.X+(dx*radius-17)*unit,p.Y+(dy*radius*.83f-10)*unit,34*unit,20*unit);
                    if(!occupied.Any(o=>o.IntersectsWith(box)))break;
                }
                if(!occupied.Any(o=>o.IntersectsWith(box)))break;
            }
            labels[id]=box;occupied.Add(RectangleF.Inflate(box,1,1));
            var b=new PointF(box.X+box.Width/2,box.Y+box.Height/2);
            float len=Dist(b,p),start=onBomb?12*unit:5*unit;
            g.DrawLine(stroke,p.X+(b.X-p.X)*start/len,p.Y+(b.Y-p.Y)*start/len,b.X,b.Y);
            PanelBox(g,box.Left,box.Top,box.Width,box.Height,3,selected?tint:bg,tint,true);
            Center(g,"R"+id,b.X,b.Y,11,selected?bg:tint);
        }
        // Mark the true coordinate even when the stone dot would cover the
        // end of the leader. Keep charge numbers and stone centres readable.
        foreach(var (mark,symbol) in symbols){
            var pin=ToView(mark.P);
            if(pin==symbol.Center||placements.Any(b=>Dist(b.P,pin)<9*unit))continue;
            float r=2*unit;
            using var ink=new SolidBrush(MapSymbols.Tint(mark.Kind));
            using var rim=new Pen(bg,1.4f*unit);
            g.FillEllipse(ink,pin.X-r,pin.Y-r,2*r,2*r);
            Circle(g,rim,pin,r);
        }
        string text=editing?(preview==null?L("Menzil dışı veya seçimle çelişiyor","Out of reach or violates a constraint"):
            $"{preview.Included.Length} R   ·   {Book.Num(preview.Value)} C   ·   {preview.Waves} "+L("dalga","waves")):
            L("Mavi  Yerleşti     Sarı  Sıradaki     Yeşil  Plan","Blue  Placed     Gold  Next     Green  Planned");
        if(plan==null&&!editing)text=app.Reviewing?L("Mor  Remnant","Purple  Remnant"):
            L("Sarı  Eksik     Yeşil  Kayıtlı","Gold  Missing     Green  Saved");
        using var bar=new SolidBrush(Color.FromArgb(225,bg));g.FillRectangle(bar,0,Height-30*unit,Width,30*unit);
        if(!editing&&symbols.Count>0&&(app.Reviewing||window.Targets))Legend(g);
        else Center(g,text,Width/2,Height-15*unit,12,editing&&preview==null?skip:Ink);
    }
}
