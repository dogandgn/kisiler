using System.Drawing.Drawing2D;
using static Kisiler.Style;
namespace Kisiler;

enum DigStage { Loading,Error,Incomplete,Review,AwaitingApproval,Ready,Reward,Unmatched,Pair,Assigned,MissingBook,Route,Lost,Finish }

// This layer never takes focus or intercepts clicks. TAB remains the actual map background.
sealed class DigOverlay:Tip
{
    internal DigStage Stage;
    internal long ShownAt {get;private set;}
    Expedition dig=null!;
    Book book=null!;
    Point shownOffset;
    internal Point ShownOffset=>shownOffset;
    internal bool RouteOnly {get;private set;}
    internal bool PinsAligned {get;private set;}=true;
    internal DigFrame? AnchorMap=>Stage is DigStage.Route or DigStage.Lost or DigStage.Finish?dig.Map:ReviewFrame;
    // Move only the projection. A replan may be in progress, so keep the
    // already displayed trail and future steps together as one snapshot.
    internal void ProjectPins(Point? position)
    {
        if(position==null){
            if(PinsAligned){PinsAligned=false;Invalidate();}
            return;
        }
        if(PinsAligned&&DigFrame.Distance(position.Value,shownOffset)<=1.5)return;
        PinsAligned=true;shownOffset=position.Value;
        if(!RouteOnly)ArrangePanel(translated:true);
        Invalidate();
    }
    DigPlan? shownPlan;
    internal DigPlan? VisiblePlan=>Stage is DigStage.Route or DigStage.Lost?shownPlan:null;
    internal RectangleF PanelBounds {get;private set;}
    internal int DecisionPage {get;private set;}
    internal int PageCount {get;private set;}=1;
    internal void AdvancePage()
    {
        if(Stage!=DigStage.Route||PageCount<2)return;
        DecisionPage=(DecisionPage+1)%PageCount;
        ArrangePanel();
        Invalidate();
    }
    Placement placement;
    double shownRadius;
    static readonly Color TrailBlue=C("7ebdff");
    Point[] trail=[];
    double[] radii=[];
    Point detonator;
    internal IReadOnlyList<Point> Trail=>trail;
    static string L(string tr,string en)=>Ui.English?en:tr;
    int nearbyStone;
    (DigFrame? Frame,int Read,int Remaining,int? Pending,bool Ready,bool English) lastView;
    internal void Present(Rectangle area,Expedition session,DigStage stage,Book data,Point previewOffset=default,int nearby=0,bool routeOnly=false)
    {
        var offset=stage is DigStage.Review or DigStage.Incomplete or DigStage.Pair or DigStage.Ready?previewOffset:session.Offset;
        bool same=Visible&&PinsAligned&&stage==Stage&&ReferenceEquals(dig,session)&&Bounds==area&&RouteOnly==routeOnly;
        RouteOnly=routeOnly;
        PinsAligned=true;
        if(same&&DigFrame.Distance(shownOffset,offset)<=2)offset=shownOffset;
        var view=(session.Draft??session.Partial??session.Map,session.Readings.Count,session.Remaining,
            session.PendingBook?.Id,session.CanRoute,Ui.English);
        if(same&&stage is DigStage.Review or DigStage.Incomplete or DigStage.Pair or DigStage.Ready&&
            shownOffset==offset&&lastView==view&&nearbyStone==nearby)return;
        if(same&&stage is DigStage.Route or DigStage.Lost or DigStage.Finish&&shownOffset==offset&&
            lastView==view&&shownPlan==session.Plan&&placement==session.Placement&&book==data&&
            shownRadius==session.RadiusFactor&&trail.SequenceEqual(session.Placed))return;
        shownRadius=session.RadiusFactor;
        if(stage!=DigStage.Route||!ReferenceEquals(shownPlan,session.Plan))DecisionPage=0;
        lastView=view;Stage=stage;dig=session;book=data;shownPlan=dig.Plan;nearbyStone=nearby;
        ShownAt=Environment.TickCount64;
        shownOffset=offset;
        // Keep the already painted route and its numbering together during an
        // asynchronous replan. Never apply a new map offset to an old trail.
        trail=[];radii=[];
        if(session.Map!=null&&stage is DigStage.Route or DigStage.Lost or DigStage.Finish or DigStage.Ready){
            trail=session.Placed.ToArray();
            radii=session.PlacedRadius.ToArray();
            detonator=session.Map.Of(Landmark.Detonator).Single().P;
        }else if(stage==DigStage.Review&&session.Draft is {} draft&&session.Placed.Count>0&&
            session.Map?.OffsetTo(draft) is Point shift){
            trail=session.Placed.Select(p=>Point.Add(p,(Size)shift)).ToArray();
            radii=session.PlacedRadius.ToArray();
            detonator=draft.Of(Landmark.Detonator).Single().P;
        }
        placement=dig.Placement;Bounds=area;AccessibleName="Expedition Help";
        if(RouteOnly){
            PanelBounds=RectangleF.Empty;DecisionPage=0;PageCount=1;
            AccessibleDescription=L("Planlayıcı rotası","Planner route");
        }else ArrangePanel();
        if(!Visible)Show();
        Invalidate();
    }
    static string Price(double? c)=>c is double v?Book.Num(v)+" C":L("Fiyat belirsiz","No quote");
    internal static string Label(Landmark kind)=>kind switch{
        Landmark.Detonator=>"Detonator",Landmark.Rare=>L("Nadir Currency","Rare Currency"),Landmark.Waystone=>L("Harita sandığı","Map chest"),
        Landmark.Currency=>"Currency",Landmark.Special=>L("Özel mekanik","Special mechanic"),Landmark.Unique=>L("Unique sandığı","Unique chest"),
        Landmark.Bomb=>L("Yerleştirildi","Placed"),Landmark.Mystery=>L("Genel sandık","Generic chest"),
        Landmark.Violet=>L("Mor simge","Purple icon"),Landmark.Golden=>L("Altın simge","Gold icon"),
        Landmark.Light=>L("Yeraltı girişi","Cave entrance"),Landmark.Field=>L("Alan etkisi","Site effect"),_=>""
    };
    List<(string Text,Color Color)> lines=[];
    DigDecision[] decisions=[];
    int rowsPerPage;
    float panelScale;
    float MapScale=>Math.Min(ClientSize.Height/1080f,ClientSize.Width/1350f);
    DigFrame? ReviewFrame=>Stage switch{DigStage.Incomplete=>dig.Partial,DigStage.Review=>dig.Draft,
        DigStage.Pair=>dig.Map,DigStage.Ready when !dig.CanRoute=>dig.Map,_=>null};
    // Snapshot the displayed label before hiding the overlay for capture.
    // The fresh F7 frame must still have the same translation and visible icon.
    internal (Point Stone,Point Shift)? PointedLabel(Point screen)
    {
        if(RouteOnly||!Visible||!PinsAligned||Stage is not (DigStage.Pair or DigStage.Route)||dig.PendingBook==null||
            dig.Map is not {} map||MapScale<=0)return null;
        var client=Point.Subtract(screen,(Size)Bounds.Location);
        Point p=new((int)(client.X/MapScale)-shownOffset.X,(int)(client.Y/MapScale)-shownOffset.Y);
        if(CounterBoxes(map,shownOffset).Any(r=>r.Contains(p)))return null;
        foreach(var (symbol,box,_,_) in MapLabels(map,dig.Stones,shownOffset,VisiblePlan,trail))
            if(symbol.Kind==Landmark.Remnant&&box.Contains(p))return (symbol.P,shownOffset);
        return null;
    }
    // Hotkeys can arrive before the first paint. Resolve the layout when the
    // plan is presented, and keep it stable while the game window repaints.
    void ArrangePanel(bool translated=false)
    {
        float scale=MapScale;
        if(!translated)lines=Describe();
        decisions=Stage==DigStage.Route?shownPlan?.Decisions??[]:[];
        bool table=decisions.Length>0;
        float w=table?440:380,h=65+lines.Count*26;
        float factor=Math.Clamp(scale,.84f,1.7f);
        if(table&&ClientSize.Width<1120)factor=Math.Clamp(ClientSize.Width/1440f,.66f,.84f);
        factor=Math.Min(factor,Math.Min(ClientSize.Width/(w+36),ClientSize.Height/(h+(table?114:20))));
        int pageSize=Math.Clamp((int)((ClientSize.Height/factor-h-88)/DecisionHeight),1,22);
        bool byBook=Stage is DigStage.Reward or DigStage.Unmatched or DigStage.MissingBook or DigStage.AwaitingApproval;
        var x=byBook?ClientSize.Width-(w+18)*factor:18*factor;
        float y=Math.Min((byBook?304:105)*scale,ClientSize.Height-(h+10)*factor);
        var visible=ReviewFrame??(VisiblePlan!=null||trail.Length>0?dig.Map:null);
        if(visible!=null){
            // On a small client prefer another page over covering the next charge.
            // Choose the same corner and capacity on every page of this view.
            int best=int.MaxValue;
            int capacity=table?Math.Min(pageSize,decisions.Length):0;
            for(int count=capacity;count>=0;count--){
                float height=(h+(table?56+count*DecisionHeight:0))*factor;
                float end=ClientSize.Height-height;
                int fewest=int.MaxValue;
                foreach(float top in new[]{Math.Min(105*scale,end-10*factor),Math.Max(0,end-90*factor),end-10*factor,10*factor})
                foreach(float col in Stage==DigStage.Pair?new[]{ClientSize.Width-(w+18)*factor,18*factor}:new[]{18*factor,ClientSize.Width-(w+18)*factor}){
                    var panel=new RectangleF(col-40*scale,top-24*scale,w*factor+80*scale,height+48*scale);
                    bool Covered(Point p)=>panel.Contains((p.X+shownOffset.X)*scale,(p.Y+shownOffset.Y)*scale);
                    int hits=visible.Marks.Count(m=>Covered(m.P));
                    if(visible.Site is {} site&&Covered(site.Other))hits++;
                    int steps=trail.Count(Covered);
                    if(VisiblePlan is {} guide)
                        for(int i=0;i<guide.Steps.Length;i++)
                            if(Covered(guide.Steps[i].Center))steps+=i==0?100:1;
                    fewest=Math.Min(fewest,steps);
                    int cost=steps*10000+hits+(capacity-count)*130;
                    if(translated&&Math.Abs(col-PanelBounds.X)<1&&Math.Abs(top-PanelBounds.Y)<1)cost-=2;
                    if(cost>=best)continue;
                    (x,y,best)=(col,top,cost);
                    if(table)pageSize=count;
                }
                if(fewest==0||count<=1)break;
            }
        }
        PageCount=Math.Max(1,(decisions.Length+pageSize-1)/pageSize);
        DecisionPage=Math.Min(DecisionPage,PageCount-1);
        if(table)h+=56+Math.Min(pageSize,decisions.Length-DecisionPage*pageSize)*DecisionHeight;
        PanelBounds=new RectangleF(x,y,w*factor,h*factor);
        rowsPerPage=pageSize;
        panelScale=factor;
        AccessibleDescription=string.Join(". ",lines.Select(l=>l.Text).Concat(decisions.Select(d=>
            $"R{d.Id} {ActionText(d)} · {L("Satır","Row")} {d.Row} · {Price(d.Price)} · {ReasonText(d)}")));
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if(!RouteOnly&&panelScale<=0)return;
        var g=e.Graphics;
        Prepare(g,MapScale);
        if(PinsAligned)PaintPins(g);
        if(RouteOnly){
            if(PinsAligned&&dig.CoverageWarning() is {Length:>0} alert){
                float x=(Width/MapScale-390)/2;
                PanelBox(g,x,14,390,32,6,Bg,Border,true);
                Style.Text(g,alert,x+10,15,370,30,14,Gold,true);
            }
            return;
        }
        g.ResetTransform();
        g.TranslateTransform(PanelBounds.X,PanelBounds.Y);g.ScaleTransform(panelScale,panelScale);
        float w=PanelBounds.Width/panelScale,h=PanelBounds.Height/panelScale;
        PanelBox(g,0,0,w,PinsAligned?h:88,8,Bg,Border,true);
        int current=Stage switch{DigStage.Loading or DigStage.Review or DigStage.Error or DigStage.Incomplete or DigStage.AwaitingApproval=>2,
            DigStage.Ready or DigStage.Reward or DigStage.Assigned or DigStage.Unmatched or DigStage.Pair or DigStage.MissingBook=>3,_=>4};
        for(int i=0;i<4;i++){
            using var brush=new SolidBrush(i+1==current?Gold:i+1<current?Mint:Border);
            float pitch=(w-28)/4;
            g.FillRectangle(brush,16+i*pitch,9,pitch-5,3);
        }
        Style.Text(g,"EXPEDITION HELP   ·   "+Updates.DisplayVersion,16,18,237,24,13,Gold,true);
        Style.Text(g,$"{current} / 4",256,18,w-276,24,13,Dim,true,true);
        if(!PinsAligned){
            Style.Text(g,L("Harita konumu doğrulanıyor…","Checking map position…"),16,45,w-32,26,16,Gold,true);
            return;
        }
        int row=0;
        foreach(var (text,color) in lines){
            Style.Text(g,text,16,45+row*26,w-32,26,row==0?17:14,color,row==0||color==Mint);
            row++;
        }
        if(decisions.Length>0)DrawDecisions(g,decisions,w,55+lines.Count*26,rowsPerPage);
    }
    void PaintPins(Graphics g)
    {
        if(ReviewFrame is {} review)DrawMap(g,review,Stage switch{
            DigStage.Incomplete=>[],DigStage.Review=>dig.ReviewOrder(review),_=>dig.Stones},shownOffset,null);
        if(VisiblePlan is {} plan&&dig.Map!=null)DrawMap(g,dig.Map,dig.Stones,shownOffset,plan);
        else if(trail.Length>0&&ReviewFrame==null&&dig.Map?.Regular==true){
            DrawMap(g,dig.Map,dig.Stones,shownOffset,null);
        }else if(trail.Length>0&&ReviewFrame==null){
            g.TranslateTransform(shownOffset.X,shownOffset.Y);
            DrawTrail(g);
        }
    }
    const int DecisionHeight=25;
    static string ActionText(DigDecision d)=>d.Charge is not {} n?L("Geç","Skip"):
        d.Reason==DigReason.Check?$"? #{n}":d.Reason==DigReason.Placed?L($"Var #{n}",$"Set #{n}"):L($"Al  #{n}",$"Take #{n}");
    internal static string ReasonText(DigDecision d)
    {
        if(d.Reason==DigReason.Check)return L("Kapsamı kontrol et","Check coverage");
        bool take=d.Charge!=null;
        int n=d.Related;
        if(take&&d.Reason is not (DigReason.Placed or DigReason.Shared)){
            if(d.Supplies!=null)return L(d.Supplies+" aktarımı","Pass "+d.Supplies);
            if(d.BoostedWaves>0)return L($"Aktarım · {d.BoostedWaves} dalga",$"Boost · {d.BoostedWaves} waves");
        }
        return d.Reason switch{
            DigReason.Placed=>L("Önceden yerleştirildi","Already placed"),
            DigReason.Coverage=>L("Patlama alanında","In blast area"),
            DigReason.OtherRoute=>L("Başka hedef seçildi","Other target preferred"),
            DigReason.Shared=>L($"R{n} ile aynı patlamada",$"Same blast as R{n}"),
            DigReason.OnWay=>L("Yol üstünde, ek bomba yok","On the way, no extra charge"),
            DigReason.Unpriced=>d.Price==null?L("Fiyat bulunamadı","No price available"):L("Daha az fiyatsız ödül","Fewer unpriced rewards"),
            DigReason.OutOfReach=>L($"En az {n} patlayıcı gerek",$"Needs at least {n} charges"),
            DigReason.NoMatch=>take?L("Alternatif bulunamadı","No alternative found"):L("Uygun rota bulunamadı","No route found"),
            DigReason.LowReturn=>n>0?L($"{n} dalga için düşük değer",$"Low value for {n} "+(n==1?"wave":"waves")):L("Düşük durak getirisi","Low value for a stop"),
            DigReason.Value when !take&&n>0=>L($"Alternatifte R{n} eksik",$"Alternative misses R{n}"),
            DigReason.Value=>L("Rota farkı +","Route gain +")+Price(d.Difference),
            DigReason.Waves=>L($"Rotada {n} dalga daha az",$"{n} fewer waves on route"),
            DigReason.Charges=>L($"{n} patlayıcı tasarrufu",$"Saves {n} charges"),
            DigReason.Turns=>L("Daha az geri dönüş","Less backtracking"),
            DigReason.Extras=>L("Ek harita ödülleri","Extra map rewards"),
            DigReason.Runes=>L("Daha yararlı rünler","Better rune effects"),
            DigReason.Stops=>L($"{n} durak daha az",$"{n} fewer stops"),
            _=>L("Eşit rota puanı","Tied route scores")
        };
    }
    void DrawDecisions(Graphics g,DigDecision[] rows,float width,float top,int size)
    {
        using var edge=new Pen(Border);
        using var band=new SolidBrush(C("1d1a17"));
        g.DrawLine(edge,16,top,width-16,top);
        Style.Text(g,L("Taş","ID"),16,top,40,29,13,Gold,true);
        Style.Text(g,"Plan",57,top,69,29,13,Gold,true);
        Style.Text(g,L("Satır","Row"),122,top,45,29,13,Gold,true,true);
        Style.Text(g,L("Değer","Value"),169,top,77,29,13,Gold,true,true);
        Style.Text(g,L("Neden","Reason"),259,top,width-271,29,13,Gold,true);
        top+=29;
        int first=DecisionPage*size;
        for(int i=first;i<Math.Min(rows.Length,first+size);i++){
            var d=rows[i];
            var color=d.Reason==DigReason.Placed?TrailBlue:d.Charge!=null?Mint:C("ff9e87");
            if((i-first)%2==0)g.FillRectangle(band,11,top,width-22,DecisionHeight);
            Style.Text(g,"R"+d.Id,16,top,42,DecisionHeight,14,Ink,true);
            Style.Text(g,ActionText(d),57,top,70,DecisionHeight,13,color,true);
            bool suggestion=d.Charge!=null&&d.Suggested;
            Style.Text(g,d.Row>0?d.Row+(suggestion?"*":""):"—",122,top,45,DecisionHeight,13,suggestion?Gold:Dim,false,true);
            Style.Text(g,d.Price.HasValue?Price(d.Price):"—",169,top,77,DecisionHeight,13,Ink,false,true);
            Style.Text(g,ReasonText(d),259,top,width-271,DecisionHeight,13,Ink);
            top+=DecisionHeight;
        }
        g.DrawLine(edge,16,top,width-16,top);
        string hint=PageCount>1&&dig.PendingBook is not {Id:>0}?$"{DecisionPage+1}/{PageCount}    {Shortcuts.Current.ConfirmName}"+
            L("  Sonraki sayfa","  Next page"):L("Halkanın merkezini hedefle","Aim for the centre of the ring");
        Style.Text(g,hint,16,top+3,width-175,28,12,Dim);
        Style.Text(g,L("#  Patlayıcı sırası","#  Charge number"),width-158,top+3,142,28,12,Dim,false,true);
    }
    static IEnumerable<string> Ranges(IEnumerable<int> ids)
    {
        var list=ids.ToArray();
        for(int i=0;i<list.Length;i++){
            int start=list[i];
            while(i+1<list.Length&&list[i+1]==list[i]+1)i++;
            yield return start==list[i]?"R"+start:$"R{start}–R{list[i]}";
        }
    }
    internal List<(string Text,Color Color)> Describe()
    {
        List<(string,Color)> lines=[];
        void Line(string message,Color? color=null)=>lines.Add((message,color??Ink));
        var keys=Shortcuts.Current;
        string again=keys.MapName+L("  Yeniden tara","  Scan again");
        string site=dig.Map?.Site is {} active?active.Letter+"   ·   ":"";
        string status=site+$"{dig.Readings.Count}/{dig.Stones.Length} Remnant";
        void Progress(){
            if(dig.Map==null)return;
            if(dig.Complete){Line(L("Tüm taşlar kayıtlı","All stones saved"),Mint);return;}
            void Group(bool saved,string title,Color color){
                var ids=saved?dig.Readings.Keys.Order():dig.MissingIds;
                var row=title+"   ";
                foreach(string group in Ranges(ids)){
                    if(row.Length+group.Length>36){Line(row.TrimEnd(' ',','),color);row="   ";}
                    row+=group+", ";
                }
                Line(row.TrimEnd(' ',','),color);
            }
            Group(false,L("Eksik","Missing"),Gold);
            if(dig.Readings.Count>0)Group(true,L("Kayıtlı","Saved"),Mint);
        }
        void ReplaceHint(){
            if(dig.PendingBook is {Id:>0} candidate)
                Line(keys.ConfirmName+L($"  R{candidate.Id} kaydını değiştir",$"  Replace R{candidate.Id}"),Gold);
        }
        void PairHint(){
            if(dig.PendingBook is {Id:>0} candidate)
                Line(L($"R{candidate.Id} dolu · Kayıt korundu",$"R{candidate.Id} occupied · Book kept"),Gold);
            else Line(L("Kitap okundu · Taşı göster","Book read · Point at the stone"),Gold);
            Line(status);
            Progress();
            Line(L("Mavi simgeye veya R etiketine gel.","Point at the blue icon or its R label."));
            Line(keys.ScanName+L("  Gösterdiğin taşa kaydet","  Save to the indicated stone"),Mint);
            ReplaceHint();
            if(dig.Complete)Line(keys.ClearName+L("  Kaydı değiştirmeden rotaya dön","  Return to route without saving"),Mint);
            if(dig.PendingBook?.ClickedRow is int row)Line(L($"Seçilen ödül · {row}. satır",$"Selected reward · Row {row}"),Dim);
        }
        switch(Stage){
            case DigStage.Loading:
                Line(L("Harita okunuyor…","Reading map…"),Gold);Line(L("TAB açık kalsın.","Keep TAB open."));break;
            case DigStage.Error:
                Line(L("Harita doğrulanamadı","Map not recognized"),Gold);
                if(dig.PendingBook!=null)Line(L("Kitap korunuyor. TAB haritasını aç.","Book kept. Open the TAB map."),Mint);
                Line(L("TAB açıkken haritanın tamamını göster.","Show the full map with TAB open."));
                Line(L("Detonator ve sayaç görünür olmalı.","Show the Detonator and charge counter."));Line(again,Mint);break;
            case DigStage.Incomplete:
                var partial=dig.Partial!;
                if(partial.NeedsChoice){
                    Line(L("İki Expedition bulundu","Two Expeditions found"),Gold);
                    if(partial.AmbiguousSplit){
                        Line(L("Bir taş iki bölgeye de yakın.","A stone is close to both sites."),Gold);
                        Line(L("Bölge netleşene kadar kayıtlar korunur.","Books are kept until the site is clear."));
                        Line(L("İşaretleri görünür tutup tekrar tara.","Show all markers and rescan."));Line(again,Mint);
                        break;
                    }
                    Line(L("A veya B bölgesinden bir taş seç.","Choose a stone in A or B."));
                    Line(keys.MapName+L("  Taşın veya Detonator’ın üstünde bas","  Press over a stone or Detonator"),Mint);
                    Line(L("Her bölgenin kaydı ve rotası ayrı tutulur.","Each site has its own books and route."),Dim);
                    break;
                }
                var sides=partial.Edges;
                var names=new List<string>();
                if(sides.HasFlag(CutSide.Left))names.Add(L("sol","left"));
                if(sides.HasFlag(CutSide.Right))names.Add(L("sağ","right"));
                if(sides.HasFlag(CutSide.Top))names.Add(L("üst","top"));
                if(sides.HasFlag(CutSide.Bottom))names.Add(L("alt","bottom"));
                Line(partial.Site!=null&&partial.Remaining==null?L("Bölge ve sayaç doğrulanamadı","Site and counter not verified"):
                     partial.Remaining==null?L("Patlayıcı sayısı okunamadı","Charge count unreadable"):
                     partial.Remaining==0?L("Patlayıcı kalmadı","No charges left"):L("Harita eksik","Incomplete map"),Gold);
                Line(partial.Of(Landmark.Remnant).Length+L(" Remnant görüldü"," Remnants seen"));
                if(names.Count>0)Line(L("Kesilen kenar · ","Clipped edge · ")+string.Join(", ",names),Gold);
                if(partial.Of(Landmark.Detonator).Length!=1)Line(L("Detonator görünür olmalı.","Show the Detonator."));
                if(partial.Site!=null||partial.LeftCount!=null)Line(L("İki Detonator ve iki sayacı da göster.","Show both Detonators and counters."));
                else if(partial.Remaining==null)Line(L("Sağ alttaki sayacı görünür tut.","Keep the bottom-right counter visible."));
                else if(names.Count>0)Line(L("Kesilen kenarı ekrana getir ve tekrar tara.","Bring the clipped edge into view and rescan."));
                else if(partial.Of(Landmark.Remnant).Length==0)Line(L("TAB üzerinde Remnant simgelerini göster.","Show Remnant icons on TAB."));
                Line(again,Mint);break;
            case DigStage.AwaitingApproval:
                Line(L("Harita onay bekliyor","Confirm the map"),Gold);
                Line(L("TAB haritasını aç ve işaretleri kontrol et.","Open TAB and check the markers."));
                Line(keys.ConfirmName+L("  Haritayı onayla","  Confirm map"),Mint);
                Line(keys.ScanName+L("  Sonra kitabı tekrar tara","  Then scan the book again"));break;
            case DigStage.Review:
                var f=dig.Draft!;
                Line(f.Site is {} selected?"Expedition "+selected.Letter+L(" · Bölgeyi onayla"," · Confirm site"):
                    f.Regular?L("Normal Expedition · Haritayı onayla","Normal Expedition · Confirm map"):
                    L("Harita onay bekliyor","Confirm the map"),Gold);
                if(f.Area.Length>0)Line(f.Area);
                Line($"{f.Of(Landmark.Remnant).Length} Remnant   ·   {f.Remaining} "+L("patlayıcı kaldı","charges left"));
                if(dig.Map!=null){
                    if(dig.Map.OffsetTo(f)!=null)Line(L("Aynı harita · Kayıtlar korunacak.","Same map · Readings will be kept."),Mint);
                    else Line(L("Yeni harita · Onay eski kayıtları siler.","New map · Confirming clears old readings."),Gold);
                }
                int chests=f.Marks.Count(m=>m.Kind is Landmark.Currency or Landmark.Rare or Landmark.Mystery or Landmark.Unique or Landmark.Waystone);
                Line(chests+L(" sandık · "," chests · ")+f.Of(Landmark.Special).Length+L(" özel · "," special · ")+f.Of(Landmark.Light).Length+L(" giriş"," entrances"));
                if(f.Area.Equals("Stagnant Basin",StringComparison.OrdinalIgnoreCase))
                    Line(L("Petrol kuleleri patlama alanını büyütebilir.","Oil derricks can enlarge the blast area."),Gold);
                if(f.Edges!=CutSide.None)Line(L("Kenarlar için önceki tarama kullanıldı.","Edges include previous scans."),Gold);
                if(f.Boundaries.Length>0){
                    Line(L("Sarı halkalar · Açılmamış alan olabilir","Gold dashes · Possible unexplored area"),Gold);
                    Line(L("Alanı gezip yeniden tarayabilirsin.","Explore the area and rescan if needed."),Dim);
                }else Line(L("Eksikse TAB haritasını kaydırıp tekrar tara.","Pan and rescan if any marker is missing."),Dim);
                Line(f.Site==null?again:keys.MapName+L("  Diğer bölge için taşının üstünde bas","  Press over a stone to switch sites"),Gold);
                Line(keys.ConfirmName+L("  Haritayı onayla","  Confirm map"),Mint);
                Line(keys.ScanName+L("  Onaydan sonra kitapları tara","  Scan books after confirmation"),Dim);
                break;
            case DigStage.Ready:
                Line(dig.CanRoute?L("Rota hazırlanıyor…","Planning route…"):L("Harita onaylandı","Map confirmed"),Mint);
                Line(status+"   ·   "+dig.Remaining+L(" patlayıcı"," charges"));
                Progress();
                Line(keys.ScanName+L("  Kitabı tara veya yenile. TAB kapanabilir.","  Scan the book. TAB can be closed."));
                if(!dig.CanRoute)Line(L("Son kitaptan sonra rota ve nedenler görünür.","Route and reasons follow the last book."),Dim);
                Line(L("Ödülü patlatmadan önce oyunda seç.","Choose rewards before detonating."),Gold);break;
            case DigStage.MissingBook:
                Line(nearbyStone>0?L($"R{nearbyStone} yakında · Kitap okunamadı",$"Near R{nearbyStone} · Book not read"):
                    L("Remnant kitabı okunamadı","Could not read the Remnant book"),Gold);
                Line(L("Taşın sağındaki kitap simgesini aç.","Open the book to the right of the stone."));
                Line(keys.ScanName+L("  Ödül listesi açıkken tara","  Scan with the reward list open"),Mint);
                Line(L("Önceki kayıtlar korundu.","Previous readings kept."),Dim);break;
            case DigStage.Pair:
                PairHint();break;
            case DigStage.Unmatched:
                if(dig.PendingBook!=null){
                    if(dig.PendingBook is {Id:>0} candidate)
                        Line(L($"R{candidate.Id} dolu · Kayıt korundu",$"R{candidate.Id} occupied · Book kept"),Gold);
                    else Line(L("Kitap okundu · Taşı göster","Book read · Point at the stone"),Gold);
                    Progress();
                    Line(L("Mavi taş simgesine gel ve bas  ","Point at the blue icon and press  ")+keys.ScanName,Mint);
                    Line(L("Simge görünmüyorsa TAB haritasını aç.","Open TAB if you cannot see the icon."));
                    ReplaceHint();
                    Line(L("Kitap bekliyor. Tekrar harita taraman gerekmez.","Book kept. No map rescan needed."),Dim);break;
                }
                Line(L("Remnant kaydedilemedi","Remnant not saved"),Gold);
                Line(L("Önceki kayıtlar korundu.","Previous readings kept."));
                Line(L("TAB ve kitap açıkken R simgesini göster.","With TAB and book open, point at the stone."));
                Line(keys.ScanName+L("  Tekrar tara","  Scan again"),Mint);Line(status,Dim);break;
            case DigStage.Assigned:
                Line($"R{dig.LastRead} "+L("kaydedildi","saved"),Mint);
                Line(status);Progress();break;
            case DigStage.Reward:
                var read=dig.Readings[dig.LastRead!.Value];
                var planned=shownPlan?.Decisions.FirstOrDefault(d=>d.Id==read.Id);
                var pick=read.Options.FirstOrDefault(p=>p.Row==planned?.Row)??read.Pick;
                Line($"R{read.Id}"+(dig.Refreshed?L(" yenilendi"," refreshed"):"")+"    ·    "+status,Mint);
                Progress();
                if(dig.UsedMini)Line(L("Mini haritadan eşleşti.","Matched on the minimap."),Dim);
                if(dig.RewardChanged)Line(L("Tarif değişti. Seçimini yeniden kontrol et.","Recipe changed. Check your selection."),Gold);
                if(pick.Chaos!=null||planned!=null){
                    Line(L($"Satır {pick.Row}   ·   ",$"Row {pick.Row}   ·   ")+
                        (pick.Chaos==null?L("Fiyat yok","Unpriced"):Price(pick.Chaos)),Gold);
                    Line($"{pick.Hit.Quantity}× {pick.Name}");
                    Line((pick.Waves>0?pick.Waves+L(" dalga"," waves"):"—")+L("    ·    Aktarım  ","    ·    Transfer  ")+(pick.Rune??"?"),Dim);
                    Line(planned is {Charge:null}?L("Bu taş rotada yok.","This stone is not on the route."):
                        read.ClickedRow!=null?L("Seçtiğin satırı oyunda kontrol et.","Verify the selected row in game."):
                        planned==null&&dig.Map is {Regular:false}&&!dig.DisableTransfer?
                        L("Rota hazır olunca satırı kontrol et.","Check the row once the route is ready."):
                        L("Ödülü şimdi oyunda seç.","Select the reward in game now."),Mint);
                }else Line(L("Fiyat yok. Ödülü elle kontrol et.","No quote. Check rewards manually."),Gold);
                if(dig.CanRoute)Line(L("Kitabı kapat ve TAB haritasını aç.","Close the book and open TAB."));
                if(dig.Refreshed&&dig.CanRoute)Line(L("Kitap kapanınca rotaya dönülür.","Close the book to return to the route."),Mint);
                else Line(keys.ScanName+L("  Liquid Verisium sonrası yenile","  Refresh after Liquid Verisium"),Dim);
                break;
            case DigStage.Lost:
                Line(L("Yerleştirme doğrulanıyor","Verifying placement"),Gold);
                Line(L($"Son doğrulanan  {trail.Length} / {dig.Initial}",$"Last confirmed  {trail.Length} / {dig.Initial}"),TrailBlue);
                if(VisiblePlan?.Steps.Length>0)
                    Line(L("Kalan noktalar son onaylı plana ait.","Remaining points show the last plan."),Mint);
                Line(L("TAB’da sayaç ve son noktaları görünür tut.","Keep the counter and last points visible on TAB."));
                Line(L("İz korundu. Takip otomatik devam eder.","Trail saved. Tracking resumes automatically."),Mint);
                Line(keys.ClearName+L("  Takibi duraklat","  Pause tracking"),Dim);break;
            case DigStage.Finish:
                Line(L("Yerleştirme tamamlandı","Placement complete"),Mint);
                if(dig.CoverageWarning() is {Length:>0} endAlert)Line(endAlert,Gold);
                Line(L($"Yerleştirilen  {trail.Length} / {dig.Initial}",$"Placed  {trail.Length} / {dig.Initial}"),TrailBlue);
                Line(L("Detonator öncesi ödülleri kontrol et.","Check rewards before using the Detonator."),Gold);
                Line(keys.ClearName+L("  Paneli kapat","  Hide panel"));break;
            case DigStage.Route:
                if(shownPlan is not {} plan){Line(L("Rota hazırlanıyor…","Planning route…"),Mint);break;}
                var next=plan.Steps.FirstOrDefault();
                string label=next==null?L("Rota sonu","End of route"):next.Targets.Length>0?
                    string.Join(" + ",next.Targets.Select(id=>"R"+id)):next.Extras.Length>0?Label(next.Extras[0]):L("Bağlantı","Link");
                Line((next==null?"":$"{trail.Length+1} / {dig.Initial}    ·    ")+label,Gold);
                if(dig.CheckNext)Line(L("Rota sabit. Sıradaki menzili kontrol et.","Route fixed. Check reach to the next point."),Gold);
                if(dig.CoverageWarning() is {Length:>0} alert)Line(alert,Gold);
                if(trail.Length>0)Line(L($"Mavi  {trail.Length} yerleştirildi",$"Blue  {trail.Length} placed")+
                    (next!=null?L("    ·    Sarı  sıradaki","    ·    Gold  next"):""),TrailBlue);
                bool regular=dig.Map?.Regular==true;
                int missing=plan.Decisions.Count(d=>d.Charge!=null&&d.Price==null);
                bool unknownWaves=plan.Decisions.Any(d=>d.Charge!=null&&d.Waves<=0);
                string waves=unknownWaves?(plan.Waves>0?plan.Waves+"+":"?"):plan.Waves.ToString();
                if(regular){
                    Line("Normal Expedition   ·   "+site+L($"{plan.Included.Length}/{dig.Stones.Length} taş rotada",
                        $"{plan.Included.Length}/{dig.Stones.Length} stones on route"),Mint);
                    int spare=dig.Remaining-plan.Steps.Length;
                    Line(L($"{dig.Remaining} patlayıcı kaldı   ·   {plan.Steps.Length} planlı   ·   {spare} yedek",
                        $"{dig.Remaining} charges left   ·   {plan.Steps.Length} planned   ·   {spare} spare"));
                    if(plan.Included.Length==0)Line(L("Menzilde doğrulanmış taş yok.","No confirmed stone within reach."),Gold);
                    else Line(waves+L(" dalga"," waves"));
                    if(next==null&&spare>0)Line(L("Kalan hakkı yakındaki bayraklarda kontrol et.","Check nearby flags for remaining charges."),Gold);
                }else Line($"{plan.Included.Length}/{dig.Stones.Length} Remnant   ·   "+waves+L(" dalga   ·   "," waves   ·   ")+
                    dig.Remaining+L(" patlayıcı kaldı"," charges left"));
                if(unknownWaves)Line(L("Bazı tariflerin dalga sayısı okunamadı.","Some wave counts are unknown."),Gold);
                if(missing<plan.Included.Length)
                    Line((missing>0?L("Fiyatı bilinenler  ","Priced only  "):L("Tahmini ödül  ","Est. rewards  "))+Price(plan.Value)+
                        (book.Chaos>0?"   ≈ "+Book.Num(plan.Value/book.Chaos)+" Div":""),Gold);
                else if(plan.Included.Length>0||!regular)Line(L("Fiyatlı Remnant hedefi yok.","No priced Remnants on route."),Gold);
                if(missing>0)Line(L($"{missing} ödülün fiyatı toplama dahil değil.",$"{missing} unpriced rewards excluded."),Gold);
                var supplier=plan.Decisions.Where(d=>d.Supplies!=null&&d.Reason!=DigReason.Placed)
                    .OrderBy(d=>d.Charge).FirstOrDefault();
                if(supplier!=null){
                    var receiver=plan.Decisions.Where(d=>d.Charge>supplier.Charge&&d.BoostedWaves>0)
                        .Select(d=>(d.Id,d.Charge,Waves:dig.Readings.TryGetValue(d.Id,out var r)&&
                            r.Options.FirstOrDefault(p=>p.Row==d.Row) is {} p?DigPlanner.ExtraWaves(p,supplier.Supplies):0))
                        .OrderByDescending(d=>d.Waves).ThenByDescending(d=>d.Charge).FirstOrDefault();
                    if(receiver.Waves>0)Line(L("Olası aktarım  ","Possible transfer  ")+
                        $"R{supplier.Id} {supplier.Supplies} → R{receiver.Id}  ·  {receiver.Waves} "+L("dalga","waves"),Mint);
                }
                int pending=plan.Decisions.Count(d=>d.Charge!=null&&d.Suggested);
                if(pending>0)Line(L($"* Önerilen satır  ·  {pending} seçimi oyunda kontrol et",$"* Suggested row  ·  Check {pending} picks in game"),Gold);
                if(placement==Placement.Red)Line(L("Kırmızı alan · Buraya yerleştirme","Red preview · Do not place here"),C("ff967d"));
                else if(placement==Placement.Green)Line(L("Yeşil alan · Kapsamı kontrol et","Green preview · Check coverage"),Mint);
                else if(next!=null)Line(L("Halkalar tahmini. Yeşil alanı kontrol et.","Estimated rings. Check the green area."),Dim);
                if(dig.PendingBook!=null){
                    ReplaceHint();
                    Line(keys.ScanName+L("  Taşı göster    ·    ","  Point at stone    ·    ")+keys.ClearName+L("  Eski kaydı koru","  Keep old book"),Gold);
                }else Line(keys.ScanName+L("  Fiyata bak    ·    ","  Check price    ·    ")+keys.ClearName+L("  Duraklat / sürdür","  Pause / resume"),Dim);
                break;
        }
        if(book.Old&&dig.Readings.Count>0&&Stage is DigStage.Reward or DigStage.Route)Line(L("Fiyat verisi eski","Price data is stale"),Gold);
        return lines;
    }
    // Prefer short leaders, then search outward around dense groups such as
    // Detonator, first charge and reward. A label may never cover an icon.
    static IEnumerable<(int,int)> Positions(int w)
    {
        yield return (14,-12);yield return (-w-14,-12);
        yield return (-w/2,-42);yield return (-w/2,18);
        for(int d=0;d<=84;d+=14){
            foreach(int x in new[]{14+d,-w-14-d}){
                if(d>0)yield return (x,-12);
                yield return (x,-2);yield return (x,-22);
                yield return (x,-39);yield return (x,15);
            }
            foreach(int x in new[]{-w/2,14,-w-14}){
                yield return (x,-53-d);yield return (x,29+d);
            }
        }
    }
    static Rectangle WarningBox(Point p)=>new(p.X-15,p.Y-12,30,24);
    internal static IEnumerable<(Marker Symbol,Rectangle Box,string Name,Color Tint)> MapLabels(
        DigFrame map,Marker[] stones,Point shift,DigPlan? plan,Point[]? history=null)
    {
        var occupied=plan?.Steps.Select(s=>new Rectangle(s.Center.X-13,s.Center.Y-13,26,26)).ToList()??[];
        // During guidance solve the layout in map space. Clipping at the HUD
        // must not make nearby labels or the next number jump to another side.
        if(plan==null)foreach(var box in CounterBoxes(map,shift))occupied.Add(box);
        if(history!=null)occupied.AddRange(history.Select(p=>new Rectangle(p.X-14,p.Y-14,28,28)));
        occupied.AddRange(map.Marks.Select(m=>new Rectangle(m.X-9,m.Y-9,19,19)));
        if(plan==null&&stones.Length>0)occupied.AddRange(map.Boundaries.Select(WarningBox));
        var symbols=stones.Concat(map.Marks.Where(m=>m.Kind!=Landmark.Player&&(m.Kind!=Landmark.Remnant||stones.Length==0)));
        if(map.Site is {} pair){
            occupied.Add(new(pair.Other.X-10,pair.Other.Y-10,21,21));
            if(plan==null)symbols=symbols.Append(new Marker(Landmark.Detonator,pair.Other));
        }
        var triggers=map.Triggers();
        foreach(var m in symbols){
            if(plan==null&&(m.X+shift.X<0||m.X+shift.X>=map.Width||m.Y+shift.Y<0||m.Y+shift.Y>=1080))continue;
            int id=Array.IndexOf(stones,m)+1;
            if(m.Kind==Landmark.Bomb&&history!=null&&history.Any(p=>DigFrame.Distance(m.P,p)<=8))continue;
            if(plan!=null&&id==0&&m.Kind!=Landmark.Detonator)continue;
            var name=id>0?"R"+id:m.Kind==Landmark.Remnant?"R":Label(m.Kind);
            if(m.Kind==Landmark.Detonator){
                if(map.Site is {} site)
                    name=m.P==site.Start?site.Letter+" · Detonator":site.Selected==0?"B":"A";
                else if(triggers.Length==2)name=(m.P==triggers[0]?"A":"B")+" · Detonator";
            }
            if(name=="")continue;
            var tint=m.Kind!=Landmark.Remnant?MapSymbols.Tint(m.Kind):plan==null?Lilac:
                plan.Decisions.Any(d=>d.Id==id&&d.Reason==DigReason.Placed)?TrailBlue:
                plan.Included.Contains(id)?Mint:C("ff957f");
            int w=18+name.Length*8;
            var box=Positions(w)
                .Select(pair=>new Rectangle(m.X+pair.Item1,m.Y+pair.Item2,w,24))
                .FirstOrDefault(r=>(plan!=null||r.Left+shift.X>2&&r.Right+shift.X<map.Width-2&&r.Top+shift.Y>2&&r.Bottom+shift.Y<1078)
                    &&!occupied.Any(o=>o.IntersectsWith(r)));
            if(box.IsEmpty)continue;
            occupied.Add(Rectangle.Inflate(box,2,2));
            yield return (m,box,name,tint);
        }
    }
    static IEnumerable<Rectangle> CounterBoxes(DigFrame map,Point shift)
    {
        int x=map.Width/2-shift.X,y=1080-141-shift.Y;
        yield return new(x+327-27,y-20,55,41);
        if(map.LeftCount!=null||map.Site!=null||map.NeedsChoice)yield return new(x+220-27,y-20,55,41);
    }
    void DrawTrail(Graphics g,bool separateNumbers=false)
    {
        if(trail.Length==0)return;
        using var outline=new Pen(Bg,5);
        using var link=new Pen(TrailBlue,2.5f);
        using var ring=new Pen(TrailBlue,1.7f);
        using var edge=new Pen(Bg,3.5f);
        using var fill=new SolidBrush(TrailBlue);
        var last=detonator;
        var smooth=g.SmoothingMode;
        // Avoid magenta key-colour fringes on the thin outer rings.
        g.SmoothingMode=SmoothingMode.None;
        for(int i=0;i<trail.Length;i++){
            var p=trail[i];
            g.DrawLine(outline,last,p);g.DrawLine(link,last,p);last=p;
            float rx=(float)(DigPlanner.RadiusX*radii[i]),ry=(float)(DigPlanner.RadiusY*radii[i]);
            g.DrawEllipse(edge,p.X-rx,p.Y-ry,2*rx,2*ry);
            g.DrawEllipse(ring,p.X-rx,p.Y-ry,2*rx,2*ry);
        }
        g.SmoothingMode=smooth;
        if(separateNumbers)return;
        for(int i=0;i<trail.Length;i++){
            var p=trail[i];
            g.DrawEllipse(edge,p.X-11,p.Y-11,22,22);
            g.FillEllipse(fill,p.X-11,p.Y-11,22,22);
            Title(g,(i+1).ToString(),p.X-12,p.Y-12,24,24,14,Bg);
        }
    }
    void DrawMap(Graphics g,DigFrame map,Marker[] stones,Point shift,DigPlan? plan)
    {
        var state=g.Save();
        g.TranslateTransform(shift.X,shift.Y);
        foreach(var box in CounterBoxes(map,shift))g.ExcludeClip(box);
        // A screen capture can include the guide. Leave the centres of
        // charges and anchors clear on both Grand and normal Expedition.
        bool separateNumbers=map.Regular||map.NeedsChoice||plan!=null;
        Point[] charges=[..trail,..plan?.Steps.Select(s=>s.Center)??[]];
        var labels=RouteOnly?[]:MapLabels(map,stones,shift,plan,trail).ToArray();
        List<Rectangle> reserved=[];
        if(separateNumbers){
            foreach(var p in map.Marks.Select(m=>m.P).Concat(charges).Distinct()){
                g.ExcludeClip(new Rectangle(p.X-10,p.Y-10,21,21));
                reserved.Add(new(p.X-12,p.Y-12,25,25));
            }
            if(map.Site is {} pair)g.ExcludeClip(new Rectangle(pair.Other.X-10,pair.Other.Y-10,21,21));
            reserved.AddRange(labels.Select(l=>Rectangle.Inflate(l.Box,2,2)));
        }
        using var pen=new Pen(Mint,2);using var shade=new Pen(Bg,5);
        using var ring=new Pen(Mint,1.6f){DashStyle=DashStyle.Dash};
        if(plan!=null){
            Point last=trail.Length==0?detonator:trail[^1];
            var smooth=g.SmoothingMode;
            g.SmoothingMode=SmoothingMode.None;
            using var activeRing=new Pen(Gold,2);
            foreach(var s in plan.Steps){
                g.DrawLine(shade,last,s.Center);g.DrawLine(pen,last,s.Center);last=s.Center;
                float rx=(float)(DigPlanner.RadiusX*dig.RadiusFactor),ry=(float)(DigPlanner.RadiusY*dig.RadiusFactor);
                if(ReferenceEquals(s,plan.Steps[0])){
                    g.DrawEllipse(shade,last.X-rx,last.Y-ry,2*rx,2*ry);
                    g.DrawEllipse(activeRing,last.X-rx,last.Y-ry,2*rx,2*ry);
                    foreach(int sign in new[]{-1,1}){
                        g.DrawLine(activeRing,last.X,last.Y+sign*10,last.X,last.Y+sign*16);
                        g.DrawLine(activeRing,last.X+sign*10,last.Y,last.X+sign*16,last.Y);
                    }
                }else g.DrawEllipse(ring,last.X-rx,last.Y-ry,2*rx,2*ry);
            }
            g.SmoothingMode=smooth;
        }
        DrawTrail(g,separateNumbers);
        if(!separateNumbers&&plan==null){
            // Keep label leaders off the sampled pixels without clipping the placed trail.
            foreach(var m in map.Marks)g.ExcludeClip(new Rectangle(m.X-8,m.Y-8,17,17));
        }
        bool progress=Stage is DigStage.Ready or DigStage.Pair;
        if(plan==null&&stones.Length>0&&!progress){
            using var warning=new Pen(Gold,2.2f){DashStyle=DashStyle.Dash};
            foreach(var p in map.Boundaries)g.DrawEllipse(warning,WarningBox(p));
        }
        foreach(var (m,box,name,original) in labels){
            if(m.X+shift.X<0||m.X+shift.X>=map.Width||m.Y+shift.Y<0||m.Y+shift.Y>=1080)continue;
            if(Stage==DigStage.Finish||Stage==DigStage.Lost&&plan==null)continue;
            if(progress&&m.Kind!=Landmark.Remnant)continue;
            var tint=progress?(dig.Readings.ContainsKey(Array.IndexOf(stones,m)+1)?Mint:Gold):original;
            int w=box.Width;
            using var lead=new Pen(tint,1.3f);
            g.DrawLine(lead,m.X,m.Y,Math.Clamp(m.X,box.Left,box.Right),Math.Clamp(m.Y,box.Top,box.Bottom));
            PanelBox(g,box.X,box.Y,w,24,4,Bg,tint,true);
            Style.Text(g,name,box.X+6,box.Y,w-9,23,13,tint,true);
        }
        for(int i=separateNumbers?0:trail.Length;i<charges.Length;i++){
            var p=charges[i];var tint=i<trail.Length?TrailBlue:i==trail.Length?Gold:Mint;
            if(separateNumbers){
                var disk=Positions(24).Select(d=>new Rectangle(p.X+d.Item1,p.Y+d.Item2,24,24))
                    .Where(r=>plan!=null||r.Left+shift.X>2&&r.Right+shift.X<map.Width-2&&r.Top+shift.Y>2&&r.Bottom+shift.Y<1078)
                    .Where(r=>!reserved.Any(t=>t.IntersectsWith(r))).DefaultIfEmpty()
                    .MinBy(r=>DigFrame.Distance(p,new(r.X+12,r.Y+12)));
                if(disk.IsEmpty)continue;
                reserved.Add(Rectangle.Inflate(disk,2,2));
                if(p.X+shift.X<0||p.X+shift.X>=map.Width||p.Y+shift.Y<0||p.Y+shift.Y>=1080)continue;
                var center=new Point(disk.X+12,disk.Y+12);
                using var lead=new Pen(tint,2);
                g.DrawLine(shade,p,center);g.DrawLine(lead,p,center);
                p=center;g.DrawEllipse(shade,p.X-11,p.Y-11,22,22);
            }
            using var brush=new SolidBrush(tint);
            g.FillEllipse(brush,p.X-11,p.Y-11,22,22);
            Title(g,(i+1).ToString(),p.X-12,p.Y-12,24,24,14,Bg);
        }
        g.Restore(state);
    }
}
