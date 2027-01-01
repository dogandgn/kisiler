using static Kisiler.Style;
namespace Kisiler;

// Keep native checked state, keyboard activation and accessibility while
// painting one button across the full width of the helpers panel.
sealed class HelperButton:CheckBox
{
    bool hover;
    internal string StateLabel=>Ui.English?(Checked?"Active":"Off"):(Checked?"Aktif":"Kapalı");
    internal HelperButton()
    {
        Appearance=Appearance.Button;
        FlatStyle=FlatStyle.Flat;
        AutoSize=false;
        BackColor=Style.Panel;
        Cursor=Cursors.Hand;
        DoubleBuffered=true;
        SetStyle(ControlStyles.Opaque,true);
    }
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
    protected override bool ProcessDialogKey(Keys key)
    {
        if(key!=Keys.Enter||!Enabled)return base.ProcessDialogKey(key);
        OnClick(EventArgs.Empty);return true;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        PaintBase(this,g,true);
        float scale=Dpi(this),w=Width/scale,h=Height/scale;
        Prepare(g,scale);
        bool active=Enabled&&Checked,hot=Enabled&&hover;
        var tint=active?C("a2f5d4"):Dim;
        var edge=active?(hot?Mint:C("54b69b")):(hot?Gold:Border);
        var fill=active?(hot?C("1c5143"):C("123c32")):(hot?C("392e20"):C("171512"));
        if(Capture&&hot)fill=ControlPaint.Dark(fill,.12f);
        if(Focused)PanelBox(g,.5f,.5f,w-1,h-1,5,Style.Panel,Gold,true);
        else if(active)PanelBox(g,1,1,w-2,h-2,5,C("295348"),null,true);
        PanelBox(g,2,2,w-4,h-4,4,fill,edge);
        Style.Text(g,Text,13,0,w-97,h,13,active?C("ddfff2"):Enabled?Ink:Dim,true);
        using var stateFont=Style.Font(12,true);
        float labelWidth=g.MeasureString(StateLabel,stateFont).Width;
        float dot=w-13-labelWidth-8;
        if(active){
            using var glow=new SolidBrush(Color.FromArgb(55,tint));
            g.FillEllipse(glow,dot-6,h/2-6,12,12);
        }
        using var lamp=new SolidBrush(active?tint:C("96866d"));
        g.FillEllipse(lamp,dot-3,h/2-3,6,6);
        Style.Text(g,StateLabel,w-78,0,65,h,12,tint,true,true);
    }
}

sealed partial class Dashboard
{
    internal readonly HelperButton ExpeditionHelp=new(){TabIndex=6};
    internal Expedition dig=new();
    // Retain the other confirmed area only for the current pair of Detonators.
    Expedition? otherSite,beforeReview;
    internal readonly DigOverlay digOverlay=new();
    const int MapKeyId=0x1203,AcceptKeyId=0x1204;
    bool mapBound,confirmBound,tracking,trackingBusy,waitForEscapeRelease;
    long bindDue,trackDue;
    bool tabDown,tabHidden,guidePaused;
    int tabRevision,lostFrames,missedMap,missedCount;
    const int MaxHiddenChecks=12;
    int? pendingCount;
    Rectangle digBounds;
    static string Tr(string tr,string en)=>Ui.English?en:tr;
    void SetupExpedition()
    {
        SetupDesk();
        Controls.Add(ExpeditionHelp);
        // Enable helpers only for the current session. Keep the saved map independent.
        ExpeditionHelp.Checked=false;
        ExpeditionHelp.CheckedChanged+=(_,_)=>{
            UnbindMap();Clear();ResetDesk();dig=new(){Farm=Profile};otherSite=beforeReview=null;LocalizeExpedition();
            if(UseDesk)StartDesk();
            Invalidate(true);
        };
    }
    void LocalizeExpedition()
    {
        LocalizeDesk();
        ExpeditionHelp.Text=ExpeditionHelp.AccessibleName="Expedition Help";
        ExpeditionHelp.AccessibleDescription=ExpeditionHelp.StateLabel+". "+Tr("Harita onayı, ödül taraması ve rota takibi. Takipte yalnız oyun görüntüsü okunur.",
            "Map review, reward scanning and route tracking. Tracking reads game frames only.");
        ExpeditionHelp.Invalidate();
    }
    void DrawExpeditionControls(Graphics g,int w)
    {
        bool enabled=ExpeditionHelp.Checked;
        var keys=Shortcuts.Current;
        PanelBox(g,26,269,w-52,192,6,Style.Panel,Border);
        Style.Text(g,Tr("YARDIMCILAR","HELPERS"),39,273,110,20,11,Gold,true);
        using var line=new Pen(Border);
        g.DrawLine(line,Ui.English?97:126,284,w-40,284);
        Key(g,keys.ScanName,334,enabled?Tr("Fiyat ve Remnant tara / yenile","Scan / refresh prices and Remnants"):Ui.Scan,w);
        Key(g,keys.ClearName,366,UseDesk?Tr("Fiyatı kapat / planlayıcıyı göster","Clear price / show planner"):Ui.Clear,w);
        if(UseDesk){
            Style.Text(g,keys.MapName+Tr("  Haritayı kaydet","  Capture map")+"    ·    "+keys.ConfirmName+Tr("  Onayla","  Confirm"),39,396,w-78,20,13,Gold,true);
            Style.Text(g,Tr("Rota hazırsa planlayıcıdan TAB’da göster.","Show a ready route on TAB from the planner."),39,416,w-78,18,12,Dim);
            return;
        }
        if(enabled){
            Style.Text(g,keys.MapName+Tr("  Harita","  Map")+"    ·    "+keys.ConfirmName+Tr("  Onayla","  Confirm"),39,396,w-78,20,13,Gold,true);
            Style.Text(g,Tr("Harita ve rota için TAB aç. Kitapta TAB kapanabilir.","Open TAB for routes. Books can use the minimap."),39,416,w-78,18,12,Dim);
            Style.Text(g,keys.ClearName+Tr("  Duraklat / sürdür","  Pause / resume"),39,435,w-220,18,12,Mint);
        }else{
            Style.Text(g,Ui.ShiftHint,39,398,w-78,24,12,Dim);
            Style.Text(g,Tr("Standart fiyat taraması etkin.","Standard price scanning is active."),39,424,w-78,24,12,Mint);
        }
    }
    void UnbindMap()
    {
        if(mapBound)Game.UnregisterHotKey(Handle,MapKeyId);
        if(confirmBound)Game.UnregisterHotKey(Handle,AcceptKeyId);
        mapBound=confirmBound=false;bindDue=0;
    }
    void BindMap()
    {
        if(!ExpeditionHelp.Checked||mapBound&&confirmBound||Now<bindDue)return;
        bindDue=Now+5500;
        mapBound=mapBound||Game.Register(Handle,MapKeyId,Shortcuts.Current.Map);
        confirmBound=confirmBound||Game.Register(Handle,AcceptKeyId,Shortcuts.Current.Confirm);
        if(!mapBound||!confirmBound)Note(Ui.KeyBusy.With(!mapBound?Shortcuts.Current.MapName:Shortcuts.Current.ConfirmName),3200);
    }
    internal void PauseDig(bool keepGuide=false)
    {
        ResetMotion();
        tracking=tabHidden=false;lostFrames=0;pendingCount=null;digOverlay.Hide();waitForEscapeRelease=false;
        trackDue=hiddenRetry=0;missedMap=missedCount=0;
        if(!UseDesk&&keepGuide&&!guidePaused&&ExpeditionHelp.Checked&&active&&dig.Map!=null&&
            dig.Draft==null&&dig.Partial==null&&Source.Focused()==lastGame){
            tracking=dig.CanRoute;
            tabHidden=true;trackDue=Now+120;waitForEscapeRelease=true;
        }
    }
    bool ExpeditionKey(int id)
    {
        if(!ExpeditionHelp.Checked||lastGame==0||Source.Focused()!=lastGame)return false;
        if(UseDesk)return DeskKey(id);
        if(id==Game.ClearId&&clearRegistered){
            if(guidePaused&&dig.CanRoute){
                guidePaused=false;digBounds=Game.Bounds(lastGame);
                Clear(keepGuide:true);
                Note(new("Takip açık. TAB ile göster.","Tracking on. Open TAB to view."),900);
                return true;
            }
            bool reviewing=dig.Draft!=null||dig.Partial!=null||beforeReview!=null;
            if(reviewing&&session.Slots.Length>0){
                Clear();tabHidden=true;trackDue=Now;return true;
            }
            bool prices=dig.PendingBook!=null||session.Slots.Length>0||scanning;
            if((reviewing||prices)&&(beforeReview??dig).Complete){
                // Close the topmost action first. Never approve a draft or
                // commit a pending book just to return to the old route.
                CancelReview();dig.ForgetBook();Clear(keepGuide:true);
                Note(new("Rota korundu. TAB ile göster.","Route kept. Open TAB to view."),900);
                return true;
            }
            if(dig.CanRoute){
                guidePaused=true;Clear();
                string key=Shortcuts.Current.ClearName;
                Note(new("Rota duraklatıldı · "+key+" ile sürdür","Route paused · "+key+" to resume"),1500);
                return true;
            }
        }
        if(id==MapKeyId&&mapBound){guidePaused=false;ScanMap(lastGame);return true;}
        if(id==Game.ScanId&&scanRegistered)guidePaused=false;
        if(id!=AcceptKeyId||!confirmBound)return false;
        if(scanning||tabHidden||!digOverlay.PinsAligned||dig.Partial!=null)return true;
        if(digOverlay.Visible&&digOverlay.Stage==DigStage.Route&&dig.PendingBook is not {Id:>0}){
            digOverlay.AdvancePage();
            return true;
        }
        if(digBounds==Game.Bounds(lastGame)&&digOverlay.Visible&&digOverlay.Stage is DigStage.Pair or DigStage.Unmatched or DigStage.Route&&
            dig.ConfirmReplacement()){
            digOverlay.Present(digBounds,dig,session.Slots.Any(s=>s.Recipe)?DigStage.Reward:DigStage.Assigned,data);
            tracking=dig.CanRoute;trackDue=Now+800;
            return true;
        }
        if(dig.Draft==null||!digOverlay.Visible||digOverlay.Stage!=DigStage.Review)return true;
        var approvedOffset=digOverlay.ShownOffset;
        if(digBounds!=Game.Bounds(lastGame)){
            digOverlay.Hide();Note(new("Önce TAB haritasını tara.","Scan the TAB map first."));return true;
        }
        if(!dig.Accept()){
            if(dig.Draft==null&&dig.CanRoute){
                tracking=true;trackDue=Now;lostFrames=0;
                digOverlay.Present(digBounds,dig,DigStage.Lost,data);return true;
            }
            digOverlay.Hide();
            Note(new("Önce TAB haritasını tara.","Scan the TAB map first."));return true;
        }
        if(beforeReview!=null)otherSite=beforeReview;
        beforeReview=null;
        if(dig.Map?.Site==null)otherSite=null;
        tracking=dig.CanRoute;trackDue=Now;
        dig.Offset=approvedOffset;
        digOverlay.Present(digBounds,dig,dig.PendingBook!=null?DigStage.Pair:
            tracking&&dig.Remaining==0?DigStage.Finish:DigStage.Ready,data,approvedOffset);
        return true;
    }
    void CancelReview()
    {
        dig.Dismiss();
        if(beforeReview!=null)dig=beforeReview;
        beforeReview=null;
    }
    Expedition SessionFor(DigFrame frame)
    {
        if(frame.NeedsChoice||frame.Site==null&&otherSite==null)return dig;
        bool Same(Expedition session)=>session.Map?.Regular==true&&
            session.TrackingOffset(frame) is Point d&&
            (frame.Site==null||session.Map.Site==null||session.Map.Site.Matches(frame.Site,d));
        if(Same(dig))return dig;
        if(otherSite!=null&&Same(otherSite))return otherSite;
        if(frame.Site==null)return dig;
        return new Expedition{Farm=Profile};
    }
    async void ScanMap(IntPtr h)
    {
        if(scanning)return;
        var pointer=Source.Pointer();
        var prior=dig.Draft??dig.Partial;
        CancelReview();
        using var cover=CoverDesk();
        if(UseDesk)DeskStatus(Tr("Harita okunuyor…","Reading map…"));
        Clear();int version=captureVersion,revision=tabRevision;
        scanning=true;
        try{
            var box=digBounds=Game.Bounds(h);
            var client=Point.Subtract(pointer,(Size)box.Location);
            double scale=Math.Min(box.Height/1080d,box.Width/1350d);
            Point target=new((int)(client.X/scale),(int)(client.Y/scale));
            DigFrame Survey(Bitmap image,Point mouse,bool firstFrame=false){
                var v=new Vision(image);
                var raw=v.ReadDig(survey:firstFrame,review:!firstFrame);
                if(!raw.Surveyable||raw.NeedsChoice||raw.Remaining is not >0)return raw;
                var pos=Point.Subtract(mouse,(Size)box.Location);
                return v.SurveyPreview(raw,pos);
            }
            DigFrame Select(DigFrame raw){
                if(UseDesk&&raw.NeedsChoice)return raw;
                var local=raw.SelectSite(target);
                return SessionFor(local).RestoreSite(local);
            }
            bool Cancelled()=>IsDisposed||version!=captureVersion||revision!=tabRevision||Source.Focused()!=h||Game.Bounds(h)!=box;
            Game.DwmFlush();
            var mouseA=Source.Pointer();
            using var a=Source.Read(h,box);
            await Task.Delay(90);
            if(Cancelled())return;
            var mouseB=Source.Pointer();
            using var b=Source.Read(h,box);
            // Keep the capture area clear until all required frames exist.
            // Each worker owns a distinct bitmap. Join both before disposal.
            var scans=await Task.WhenAll(Task.Run(()=>Survey(a,mouseA,true)),
                Task.Run(()=>Survey(b,mouseB)));
            if(Cancelled())return;
            var first=Select(scans[0]);
            var last=Select(scans[1]);
            var partner=first;
            var frame=last.Verify(first);
            DeskPicture? picture=null;
            // Let a third capture resolve a transient edge or trigger occlusion
            // while TAB is fading in. Stable crops still require a rescan.
            bool stonesDiffer=frame!=null&&!last.SameStones(first);
            bool disagree=first.Edges!=last.Edges||first.Triggers().Length!=last.Triggers().Length||stonesDiffer;
            if((frame?.Remaining==null||disagree)&&(first.Surveyable||last.Surveyable)&&!Cancelled()){
                var mouseC=Source.Pointer();
                using var c=Source.Read(h,box);
                if(!UseDesk)digOverlay.Present(box,dig,DigStage.Loading,data);
                var retry=await Task.Run(()=>Survey(c,mouseC));
                if(Cancelled())return;
                retry=Select(retry);
                bool firstAgrees=disagree&&first.Edges==retry.Edges&&first.Triggers().Length==retry.Triggers().Length;
                partner=firstAgrees?first:last;
                frame=firstAgrees?retry.Verify(first)??retry.Verify(last):retry.Verify(last)??retry.Verify(first);
                if(stonesDiffer&&frame!=null)frame=frame.StableStones(first,last,retry);
                if(frame==null&&retry.OffsetTo(last)!=null)
                    frame=retry with{Remaining=null};
                if(UseDesk&&frame!=null)picture=DeskPicture.Map(c,frame);
            }
            if(IsDisposed||version!=captureVersion)return;
            if(Cancelled()){digOverlay.Hide();return;}
            if(UseDesk){
                PreviewDesk(frame,picture??(frame==null?null:DeskPicture.Map(b,frame)),target,prior,partner);
                if(!test){
                    var keys=Shortcuts.Current;
                    var info=dig.Draft!=null?BoardStones.Length+" Remnant   ·   "+keys.ConfirmName+Tr(" onayla"," confirm"):DeskMessage;
                    Note(new(info+"   ·   "+keys.ClearName+" incele",info+"   ·   "+keys.ClearName+" review"),2600);
                }
                return;
            }
            if(frame!=null){
                var next=SessionFor(frame);
                if(next!=dig){beforeReview=dig;dig=next;}
                dig.Review(frame,prior);
            }
            digOverlay.Present(box,dig,frame==null?DigStage.Error:dig.Draft!=null?DigStage.Review:dig.Partial!=null?DigStage.Incomplete:DigStage.Error,data);
        }catch(Exception){
            if(!IsDisposed&&version==captureVersion&&revision==tabRevision){
                digOverlay.Hide();if(UseDesk)DeskStatus(Ui.CaptureError.Value);else Note(Ui.CaptureError,3000);
            }
        }finally{
            if(!IsDisposed&&version==captureVersion){
                scanning=false;
                // A failed or interrupted F9 never owns the saved route.
                // Resume only after new pixels align to the accepted map.
                if(!UseDesk&&!guidePaused&&dig.CanRoute){
                    tracking=true;tabHidden=true;lostFrames=0;
                    trackDue=Now+(digOverlay.Visible?900:120);
                }
            }
        }
    }
    internal void ReadRemnant(Rectangle box,DigFrame frame,RecipePick[] picks,Point pointer,bool bindPending=false,bool show=true,
        (Point Stone,Point Shift)? label=null)
    {
        digBounds=box;
        var client=Point.Subtract(pointer,(Size)box.Location);
        double scale=Math.Min(box.Height/1080d,box.Width/1350d);
        Point target=new((int)(client.X/scale),(int)(client.Y/scale));
        if(label is {} hit&&dig.PendingBook?.Matches(picks)==true){
            // A stale label must not select another stone after a pan.
            target=(dig.Draft??dig.Map)?.OffsetTo(frame) is Point offset&&DigFrame.Distance(hit.Shift,offset)<=3
                ?Point.Add(hit.Stone,(Size)offset):Point.Empty;
            bindPending=true;
        }
        int id=dig.Record(frame,picks,target,bindPending);
        if(show){
            var stage=id!=0?(bindPending?DigStage.Assigned:DigStage.Reward):DigStage.Unmatched;
            if(id==0&&dig.PendingBook!=null&&(dig.Draft??dig.Map)?.OffsetTo(frame) is Point shift)
                digOverlay.Present(box,dig,DigStage.Pair,data,shift);
            else digOverlay.Present(box,dig,stage,data);
        }
        if(dig.CanRoute){
            // The last book remains readable until the player selects a row or closes it.
            tracking=true;tabHidden=!show;trackDue=Now+300;
        }
        else if(show)tabHidden=false;
    }
    void RefreshExpeditionPrices()
    {
        if(!ExpeditionHelp.Checked)return;
        if(UseDesk){RefreshDeskPrices();return;}
        if(otherSite!=dig)otherSite?.Reprice(data);
        if(beforeReview!=otherSite)beforeReview?.Reprice(data);
        if(dig.Readings.Count==0)return;
        dig.Reprice(data);
        if(!digOverlay.Visible)return;
        if(digOverlay.Stage==DigStage.Reward)
            digOverlay.Present(digBounds,dig,DigStage.Reward,data);
        else if(tracking&&digOverlay.Stage==DigStage.Route){
            // Keep the last drawing intact until a complete plan is ready.
            trackDue=Now;
        }
    }
    // TAB is a hint, not a hotkey. Hide immediately and only restore after
    // seeing matching landmarks outside the corner minimap.
    void HideForTab()
    {
        ResetMotion();
        pendingCount=null;missedMap=missedCount=0;
        tabHidden=tracking||dig.PendingBook!=null||digOverlay.Stage is DigStage.Review or DigStage.Incomplete or DigStage.Ready or DigStage.Reward or DigStage.Assigned;
        digOverlay.Hide();
    }
    void TickDig(Rectangle box)
    {
        if(!ExpeditionHelp.Checked)return;
        if(UseDesk){TickDesk(box);return;}
        bool down=Source.TabDown(),pressed=down&&!tabDown;
        tabDown=down;
        if(pressed)tabRevision++;
        bool resume=pressed&&!guidePaused&&(dig.Draft!=null||dig.PendingBook!=null||dig.Map!=null&&dig.Partial==null);
        if(!digOverlay.Visible&&!tracking&&!tabHidden&&!resume)return;
        if(waitForEscapeRelease&&Source.DismissRequested())return;
        waitForEscapeRelease=false;
        if(box!=digBounds){
            bool follow=!guidePaused&&dig.CanRoute&&(tracking||resume);
            digBounds=box;Clear(keepGuide:follow);return;
        }
        if(MouseNotice.Escape()&&!ange.Armed){Clear(keepGuide:dig.CanRoute);return;}
        if(pressed){
            if(resume&&dig.CanRoute)tracking=true;
            HideForTab();tabHidden|=resume;lostFrames=0;hiddenRetry=0;trackDue=Now+110;
            return;
        }
        if(scanning)return;
        if(watching||trackingBusy||Now<trackDue){
            if(!tabHidden&&digOverlay.Visible&&Now>=motionDue&&!motionBusy&&
                digOverlay.AnchorMap is {} anchors)FollowMap(lastGame,box,anchors);
            return;
        }
        if(!tracking&&!tabHidden&&digOverlay.Stage is DigStage.Error or DigStage.Unmatched or DigStage.MissingBook or DigStage.Finish or DigStage.Lost or DigStage.AwaitingApproval){
            if(Now-digOverlay.ShownAt>=3500)digOverlay.Hide();
            return;
        }
        if(tabHidden&&lostFrames>=MaxHiddenChecks&&Now<hiddenRetry)return;
        TrackMap(lastGame,box);
    }
    // An isolated bad counter read must not erase the last placement or finish a run.
    // Normal placements already require a new spatially matched marker.
    internal bool ConfirmDigCount(DigFrame frame)
    {
        var prior=pendingCount;
        pendingCount=null;
        if(frame.Remaining is not int n||n==dig.Remaining||n!=0&&n<dig.Remaining)return true;
        if(dig.TrackingOffset(frame)==null||n>dig.Initial)return true;
        if(prior==n)return true;
        pendingCount=n;
        return false;
    }
    long hiddenRetry;
    void ClearClosedBook()
    {
        if(!session.Slots.Any(s=>s.Recipe))return;
        ange.Reset();Listen(false);session.Clear();scannedBookMap=null;badges.Hide();tip.Hide();
        RestoreDeskAfterPrices();
    }
    readonly Vision.FrameBuffer trackingPixels=new();
    async void TrackMap(IntPtr h,Rectangle box)
    {
        if(trackingBusy)return;
        long sample=++sampleOrder;
        int version=captureVersion,revision=tabRevision;
        var stage=digOverlay.Stage;
        bool route=tracking&&dig.CanRoute;
        trackingBusy=true;
        try{
            var pointer=Point.Subtract(Source.Pointer(),(Size)box.Location);
            bool miniBook=stage==DigStage.Reward&&dig.UsedMini&&!tabHidden;
            var reference=dig.Draft??dig.Partial??dig.Map;
            if(reference==null)return;
            int? expected=route?dig.Remaining:null;
            var (frame,bookOpen)=await Task.Run(()=>{
                using var bitmap=Source.Read(h,box);
                try{
                    var vision=new Vision(bitmap,reuse:trackingPixels);
                    bool book=(route||stage is DigStage.Reward or DigStage.Pair)&&vision.RewardRows().Count>0;
                    if(book&&miniBook)return ((DigFrame?)null,true);
                    var frame=vision.ReadCurrent(reference,true,expected);
                    if(route&&frame.Surveyable)frame=frame with{Preview=vision.PlacementRing(pointer)};
                    return (frame,book);
                }finally{trackingPixels.Clear();}
            });
            bool Cancelled()=>IsDisposed||captureVersion!=version||revision!=tabRevision||stage!=digOverlay.Stage||
                Source.Focused()!=h||Game.Bounds(h)!=box;
            if(Cancelled())return;
            // An F7 result belongs to the open book, even if TAB was already
            // closed. Never use the corner map to render a route or count charges.
            if(frame==null)return;
            if(!route&&reference.Regular)frame=dig.RestoreSite(frame);
            if(!bookOpen)ClearClosedBook();
            if((route?dig.TrackingOffset(frame):reference.OffsetTo(frame)) is not Point shift){
                if(sample<positionOrder&&digOverlay.Visible&&digOverlay.PinsAligned&&!bookOpen)return;
                if(bookOpen&&!tabHidden&&digOverlay.Visible&&stage is DigStage.Reward or DigStage.Unmatched or DigStage.Pair){
                    // The book can cover the very anchors used to identify
                    // the map. Keep the price and confirmation text, no pins.
                    if(stage==DigStage.Pair)digOverlay.Present(box,dig,DigStage.Unmatched,data);
                    return;
                }
                // A single obstructed frame is not a TAB close. The key event
                // and a positively detected corner map still hide immediately.
                if((reference.Regular||route)&&!tabHidden&&!bookOpen&&digOverlay.Visible&&
                    frame.Marks.Length==0&&++missedMap<3)return;
                HideForTab();
                if(++lostFrames>=MaxHiddenChecks)hiddenRetry=Now+2200;
                return;
            }
            missedMap=0;
            // Counts and placements belong to the full capture. A later
            // position sample may already have followed the player further.
            if(sample<positionOrder&&digOverlay.Visible)shift=digOverlay.ShownOffset;
            else positionOrder=sample;
            bool restoring=tabHidden;
            tabHidden=false;
            if(!route||bookOpen&&stage is DigStage.Reward or DigStage.Pair or DigStage.Unmatched){
                lostFrames=0;pendingCount=null;
                if(dig.Draft!=null){
                    digOverlay.Present(box,dig,DigStage.Review,data,shift);
                    return;
                }
                if(dig.PendingBook!=null&&dig.Partial==null&&(restoring||stage==DigStage.Pair)){
                    digOverlay.Present(box,dig,DigStage.Pair,data,shift);
                    return;
                }
                if(dig.Map!=null&&dig.Partial==null&&!dig.CanRoute&&dig.PendingBook==null&&
                    (stage==DigStage.Ready||!bookOpen&&(restoring||stage==DigStage.Reward||
                        stage==DigStage.Assigned&&Now-digOverlay.ShownAt>=2500))){
                    digOverlay.Present(box,dig,DigStage.Ready,data,shift);
                    return;
                }
                if(stage==DigStage.Reward&&!bookOpen){digOverlay.Hide();return;}
                if(restoring||stage is DigStage.Review or DigStage.Incomplete)
                    digOverlay.Present(box,dig,stage,data,shift);
                return;
            }
            if(bookOpen){
                pendingCount=null;digOverlay.Hide();return;
            }
            dig.Offset=shift;
            var prior=dig.Plan;
            bool verified=ConfirmDigCount(frame)&&dig.Track(frame);
            dig.Offset=shift;
            // An aligned map with an unreadable counter still has a valid
            // position. Never treat it like a lost map or discard its suffix.
            lostFrames=0;
            if(verified)missedCount=0;
            else if(++missedCount<3&&stage==DigStage.Route&&digOverlay.Visible&&digOverlay.PinsAligned&&prior!=null&&
                DigFrame.Distance(digOverlay.ShownOffset,shift)<=2)return;
            if(verified&&dig.Remaining==0){
                // The last marker is part of the trail. Continue watching for undo.
                digOverlay.Present(box,dig,DigStage.Finish,data);return;
            }
            if(dig.Plan==null){
                var currentBook=data;
                var snapshot=dig.Snapshot();
                var plan=await Task.Run(()=>DigPlanner.Build(snapshot));
                if(Cancelled()||!ReferenceEquals(currentBook,data))return;
                dig.Plan=plan;
            }
            if(sample<positionOrder&&digOverlay.Visible)dig.Offset=digOverlay.ShownOffset;
            digOverlay.Present(box,dig,verified?DigStage.Route:DigStage.Lost,data);
        }catch(Exception){
            if(!IsDisposed&&version==captureVersion&&revision==tabRevision){
                HideForTab();lostFrames++;pendingCount=null;
                if(lostFrames>=MaxHiddenChecks)hiddenRetry=Now+2200;
                if(lostFrames==1)Note(Ui.CaptureError,2500);
            }
        }finally{
            trackingBusy=false;
            if(version==captureVersion&&revision==tabRevision)
                trackDue=Now+(lostFrames>=MaxHiddenChecks?1500:motionFallback>Now?100:missedCount is >0 and <=3?150:route&&dig.Remaining>0?340:550);
        }
    }
}
