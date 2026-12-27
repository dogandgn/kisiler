using static Kisiler.Style;
namespace Kisiler;

internal static class Program
{
    [STAThread] static int Main(string[] args)
    {
        if(args.FirstOrDefault()=="--apply"){
            try{return UpdateInstall.Apply(args);}catch{return 5;}
        }
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Ui.English=new Prices().LoadEnglish();
        using var singleton=new Mutex(true,"Local\\HoverPrice.PoE2.v1",out bool fresh);
        const string signal=@"Local\HoverPrice.PoE2.Show";
        if(!fresh){
            if(EventWaitHandle.TryOpenExisting(signal,out var running)){
                using(running)running.Set();
                return 0;
            }
            MessageBox.Show(Ui.AlreadyOpen,Ui.Name);return 1;
        }
        using var restore=new EventWaitHandle(false,EventResetMode.AutoReset,signal);
        using var window=new Dashboard(restore:restore);
        window.Shown+=(_,_)=>UpdateInstall.Ready(args);
        Application.Run(window);
        return 0;
    }
}
internal sealed class ActionButton:Button
{
    public bool Primary;bool over;
    public ActionButton(string text,bool primary=false)
    {
        Text=text;Primary=primary;AccessibleName=text;FlatStyle=FlatStyle.Flat;Cursor=Cursors.Hand;
        FlatAppearance.BorderSize=0;UseVisualStyleBackColor=false;DoubleBuffered=true;
        SetStyle(ControlStyles.Opaque,true);
        BackColor=Bg;ForeColor=Ink;
    }
    protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){over=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        PaintBase(this,g);
        var bg=Enabled?(Primary?(over?C("903f25"):C("672518")):(over?C("4b3926"):Style.Panel)):Style.Panel;
        PanelBox(g,1,1,Width-3,Height-3,5,bg,Focused?Gold:Primary?C("c48d4e"):Border);
        using var font=Style.Font(13*Dpi(this),true);
        TextRenderer.DrawText(g,Text,font,ClientRectangle,!Enabled?Dim:Primary?Gold:Ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        if(Focused)ControlPaint.DrawFocusRectangle(g,new Rectangle(6,6,Width-12,Height-12),Ink,bg);
    }
}
sealed class UnitButton:RadioButton
{
    public UnitMode Mode {get;}
    internal void Localize()
    {
        Text=Mode==UnitMode.Auto?Ui.Auto:Mode.ToString();
        AccessibleName=Ui.UnitName+Text;
    }
    public UnitButton(UnitMode mode)
    {
        Mode=mode;Localize();TabIndex=2+(int)mode;
        Appearance=Appearance.Button;AutoSize=false;FlatStyle=FlatStyle.Flat;
        SetStyle(ControlStyles.Opaque,true);
        Cursor=Cursors.Hand;UseVisualStyleBackColor=false;BackColor=Bg;DoubleBuffered=true;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        PaintBase(this,g);
        var tint=Mode==UnitMode.Auto?Gold:Currency(Mode);
        var bg=Checked?C("43321f"):ClientRectangle.Contains(PointToClient(Cursor.Position))?C("30271d"):Bg;
        PanelBox(g,1,1,Width-3,Height-3,5,bg,Checked?tint:Border);
        using var font=Style.Font(13*Dpi(this),Checked);
        TextRenderer.DrawText(g,Text,font,ClientRectangle,tint,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        if(Focused)ControlPaint.DrawFocusRectangle(g,new Rectangle(4,4,Width-8,Height-8),Ink,bg);
    }
}
sealed partial class Dashboard:PanelWindow
{
    readonly Prices prices;
    internal Book data;
    readonly Tip tip=new();
    readonly Badges badges=new();
    readonly OverlaySession session=new();
    readonly AngeInput ange=new();
    bool receivingMouse;
    readonly System.Windows.Forms.Timer timer=new(){Interval=120};
    internal readonly LeaguePicker League=new(){TabIndex=0};
    internal readonly UnitButton[] Units=Enum.GetValues<UnitMode>().Select(m=>new UnitButton(m)).ToArray();
    internal readonly ActionButton Turkish=new("TR"){TabIndex=9,AccessibleName="Türkçe"},English=new("EN"){TabIndex=10,AccessibleName="English"};
    internal readonly ActionButton Reload=new(Ui.Reload){TabIndex=1},Screenshot=new(Ui.Screenshot){TabIndex=7},PlayButton=new(Ui.Play,true){TabIndex=8};
    internal readonly TextBox Search=new(){PlaceholderText=Ui.SearchHint,AccessibleName=Ui.SearchName,BackColor=Style.Panel,ForeColor=Ink,BorderStyle=BorderStyle.None,TabIndex=6,MaxLength=96,AutoCompleteMode=AutoCompleteMode.SuggestAppend,AutoCompleteSource=AutoCompleteSource.CustomSource};
    internal string SearchResult="";
    internal void UpdateSearch(bool refresh=false)
    {
        if(refresh){
            AutoCompleteStringCollection names=new();
            names.AddRange(Book.Seed.Items.Values.Concat(data.Items.Values).Select(i=>i.Name).Distinct().Order().ToArray());
            Search.AutoCompleteCustomSource=names;
        }
        var term=Search.Text.Trim();
        var quote=data.Items.Values.FirstOrDefault(q=>q.Name.Equals(term,StringComparison.OrdinalIgnoreCase));
        SearchResult=term.Length==0?"":quote is {Value:>0}?data.Price(quote)+"    ·    "+data.Alternate(quote):
            Search.AutoCompleteCustomSource.Contains(term)?Ui.NoQuote:Ui.ChooseItem;
        Search.AccessibleDescription=SearchResult;
        Invalidate();
    }
    internal bool Busy,Offline;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal MessageText Status { get; set; }=Ui.Switch;
    internal string Feedback=>Offline?(data.Items.Count>0?Ui.Cached:Ui.Retry):"";
    bool scanning,scanRegistered,clearRegistered,active;
    long messageUntil,registerNext,refreshDue,allowReload;
    MessageText lastNote,lastResult;
    IntPtr lastGame;
    int captureVersion;
    readonly Dictionary<string,long> attempts=[];
    CancellationTokenSource? request;
    readonly bool test;
    public Dashboard(bool testMode=false,Prices? storage=null,EventWaitHandle? restore=null)
    {
        test=testMode;prices=storage??new();
        Ui.English=prices.LoadEnglish();
        AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.FixedSingle;
        StartPosition=FormStartPosition.CenterScreen;MaximizeBox=false;Text=Ui.Name+" "+Updates.Current[1..]+"   ·   PoE 2";KeyPreview=true;
        if(!testMode){using var icon=Vision.Resource("price.ico");Icon=new Icon(icon);}
        BackColor=Bg;ForeColor=Ink;DoubleBuffered=true;
        data=prices.Load(prices.Current());
        League.SelectedIndex=Array.IndexOf(Prices.Leagues,data.League);
        Controls.AddRange([League,Reload,Screenshot,PlayButton,Search,Turkish,English]);
        Shortcuts.Current=Shortcuts.Load(prices.Folder);
        SetupUpdates();
        Turkish.Click+=(_,_)=>SetLanguage(false);
        English.Click+=(_,_)=>SetLanguage(true);
        Book.Mode=testMode?UnitMode.Auto:prices.LoadMode();
        foreach(var unit in Units){
            Controls.Add(unit);unit.Checked=unit.Mode==Book.Mode;
            unit.CheckedChanged+=(_,_)=>{
                if(!unit.Checked)return;
                Book.Mode=unit.Mode;
                prices.SaveMode(unit.Mode);UpdateSearch();
            };
        }
        Search.TextChanged+=(_,_)=>UpdateSearch();
        Search.GotFocus+=(_,_)=>Invalidate();
        Search.LostFocus+=(_,_)=>Invalidate();
        SetupTray(restore);
        SetLanguage(Ui.English,false);
        UpdateSearch(true);
        League.SelectedIndexChanged+=(_,_)=>{
            if(League.SelectedItem is not string l||l==data.League)return;
            request?.Cancel();lastResult=default;Clear();Busy=false;Offline=false;
            data=prices.Load(l);prices.Select(l);UpdateSearch(true);
            if(!test)StartRefresh(false);
        };
        Reload.Click+=(_,_)=>StartRefresh(true);
        Screenshot.Click+=async (_,_)=>await TakeScreenshot();
        KeyDown+=(_,e)=>{
            if(e.Control&&e.KeyCode==Keys.F){Search.Focus();Search.SelectAll();e.SuppressKeyPress=true;}
            if(e.KeyCode==Keys.Escape && !League.DroppedDown){if(Search.Focused)Search.Clear();else Clear();e.Handled=true;}
        };
        timer.Tick+=(_,_)=>Tick();
        Shown+=(_,_)=>{if(!test){timer.Start();StartRefresh(false);}};
        LayoutUI();
    }
    void SetLanguage(bool english,bool save=true)
    {
        Ui.English=english;
        LocalizeSettings();
        LocalizeTray();
        if(save)prices.SaveEnglish(english);
        Turkish.Primary=!english;English.Primary=english;
        Turkish.AccessibleDescription=English.AccessibleDescription=english?"Current language, English":"Seçili dil, Türkçe";
        Reload.Text=Reload.AccessibleName=Ui.Reload;
        Screenshot.Text=Screenshot.AccessibleName=Ui.Screenshot;
        Screenshot.AccessibleDescription=Ui.ScreenshotHelp;
        PlayButton.Text=PlayButton.AccessibleName=Ui.Play;
        League.Localize();
        foreach(var unit in Units)unit.Localize();
        Search.PlaceholderText=Ui.SearchHint;Search.AccessibleName=Ui.SearchName;
        if(save)UpdateSearch();
        tip.Invalidate();badges.Invalidate();Invalidate(true);
    }
    internal void LayoutUI(int width=466)
    {
        float d=Dpi(this);
        int S(int x)=>(int)Math.Round(x*d);
        int h=592;
        ClientSize=new(S(width),S(h));
        SettingsButton.SetBounds(S(25),S(width<410?10:15),S(90),S(28));
        Turkish.SetBounds(S(width-100),S(15),S(36),S(28));
        English.SetBounds(S(width-62),S(15),S(38),S(28));
        League.Font=Style.Font((width<400?12:14)*d);
        int refreshWidth=width<400?119:137;
        League.SetBounds(S(25),S(109),S(width-56-refreshWidth),S(37));
        Reload.SetBounds(S(width-24-refreshWidth),S(109),S(refreshWidth),S(37));
        Search.Font=Style.Font(14*d);
        for(int i=0;i<Units.Length;i++){
            int x=25+(width-46)*i/4;
            Units[i].SetBounds(S(x),S(224),S(25+(width-46)*(i+1)/4-x-4),S(34));
        }
        Search.SetBounds(S(37),S(434),S(width-114),S(23));
        Screenshot.SetBounds(S(25),S(498),S(width/2-29),S(43));
        PlayButton.SetBounds(S(width/2+4),S(498),S(width/2-28),S(43));
    }
    protected override void Relayout()=>LayoutUI();
    protected override void OnHandleDestroyed(EventArgs e){Unregister();base.OnHandleDestroyed(e);}
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        updateCheck?.Cancel();
        timer.Stop();request?.Cancel();Clear();Unregister();tip.Dispose();badges.Dispose();timer.Dispose();base.OnFormClosing(e);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;float factor=Dpi(this);Prepare(g,factor);
        int w=(int)Math.Round(ClientSize.Width/factor);
        Surface(g,w,(int)Math.Round(ClientSize.Height/factor));
        Mark(g,w/2,19);
        Title(g,Ui.Name,0,29,w,32,w<410?21:24,Gold);
        Rule(g,27,70,w-54);
        Style.Text(g,Ui.LeagueHeading,26,80,115,25,11,Gold,true);
        string market=Busy?Ui.Updating:Offline?Ui.Offline:data.Old?Ui.Stale:Ui.Ready;
        Style.Text(g,market,138,80,w-164,25,12,Busy?Dim:Offline||data.Old?Gold:Mint,true,true);
        var first=Feedback.Length>0?Feedback:data.Items.Count==0?Ui.NoPrices:$"1 Div  =  {Book.Num(data.Chaos)} Chaos   ·   {Book.Num(data.Ex)} Ex";
        Style.Text(g,first,26,148,w-52,22,13,Feedback!=""?Gold:Ink,true);
        Style.Text(g,"poe.ninja   ·   "+data.At+"   ·   "+Ui.Hourly,26,169,w-52,20,12,Dim);
        Style.Text(g,Ui.UnitHeading,26,197,106,23,11,Gold,true);
        Style.Text(g,Book.Mode==UnitMode.Auto?Ui.Highest:Ui.Fixed+Book.Mode,127,197,w-153,23,12,Dim,false,true);
        PanelBox(g,26,274,w-52,112,6,Style.Panel,Border);
        Key(g,Shortcuts.Current.ScanName,286,Ui.Scan,w);
        Key(g,Shortcuts.Current.ClearName,319,Ui.Clear,w);
        Style.Text(g,Ui.ShiftHint,39,353,w-78,23,12,Dim);
        using var dot=new SolidBrush(scanning||active&&!scanRegistered?Gold:Mint);
        g.FillEllipse(dot,29,402,7,7);
        Style.Text(g,Status.Value,43,389,w-65,33,13,active&&!scanRegistered?Gold:Ink,true);
        PanelBox(g,26,424,w-52,38,6,Style.Panel,Search.Focused?Gold:Border,true);
        Style.Text(g,"Ctrl+F",w-73,428,44,28,12,Dim);
        if(SearchResult.Length>0)Style.Text(g,SearchResult,26,464,w-52,26,12,Gold);
        else Style.Text(g,Ui.SearchHelp,26,464,w-52,26,12,Dim);
        Title(g,Ui.Disclaimer,14,551,w-28,22,11,Dim);
        AccessibleDescription=first+". "+market+". "+Status.Value+". "+Ui.Hotkeys;
    }
    static void Key(Graphics g,string key,int y,string text,int width)
    {
        int len=Math.Max(Shortcuts.Current.ScanName.Length,Shortcuts.Current.ClearName.Length);
        int size=Math.Clamp(14+len*7,41,155);
        PanelBox(g,40,y,size,26,5,Bg,Border);
        Style.Title(g,key,40,y,size,25,len>16?11:12,Gold);
        if(width-size<350)text=text==Ui.Scan?(Ui.English?"Scan items":"Eşyaları tara"):(Ui.English?"Clear prices":"Fiyatları temizle");
        Style.Text(g,text,51+size,y,width-91-size,26,14,Ink,true);
    }
    long Now=>Environment.TickCount64;
    async void StartRefresh(bool manual)
    {
        var name=data.League;
        if(Busy)return;
        if(attempts.TryGetValue(name,out long until)&&Now<until)
        {
            allowReload=until;Reload.Enabled=false;
            refreshDue=Offline?until:Now+Math.Max(1000,(long)(data.AsOf.AddHours(1)-DateTimeOffset.UtcNow).TotalMilliseconds);
            Invalidate();return;
        }
        if(!manual && DateTimeOffset.UtcNow-data.AsOf<TimeSpan.FromHours(1))
        {
            refreshDue=Now+(long)(data.AsOf.AddHours(1)-DateTimeOffset.UtcNow).TotalMilliseconds;
            Reload.Enabled=true;return;
        }
        Busy=true;Reload.Enabled=false;
        var req=request=new CancellationTokenSource();
        attempts[name]=allowReload=Now+300000;Invalidate();
        try
        {
            var b=await prices.Refresh(name,req.Token);
            if(req.IsCancellationRequested||name!=data.League)return;
            data=b;Offline=false;refreshDue=Now+3600000;UpdateSearch(true);
            if(session.Window!=0&&Game.Focused()==session.Window)badges.UpdateRows(session.Slots,session.Bounds,data);
        }
        catch(Exception)
        {
            if(req.IsCancellationRequested)return;
            Offline=true;
            refreshDue=Now+300000;
        }
        finally
        {
            if(request==req&&!IsDisposed){Busy=false;request=null;Invalidate();}
            req.Dispose();
        }
    }
    void Unregister()
    {
        Listen(false);
        if(scanRegistered)Game.UnregisterHotKey(Handle,Game.ScanId);
        if(clearRegistered)Game.UnregisterHotKey(Handle,Game.ClearId);
        scanRegistered=clearRegistered=false;
    }
    void Listen(bool enable)
    {
        if(test||enable==receivingMouse)return;
        if(MouseNotice.Set(enable?Handle:IntPtr.Zero))receivingMouse=enable;
    }
    void Clear(bool keepAnge=false)
    {
        if(!keepAnge){ange.Reset();Listen(false);}
        scanning=false;
        captureVersion++;session.Clear();tip.Hide();badges.Hide();messageUntil=0;
        Status=lastResult==default?Ui.Switch:lastResult;Invalidate();
    }
    void Note(MessageText s,int ms=1600)
    {
        Status=lastNote=s;messageUntil=Now+ms;Invalidate();
    }
    void Tick()
    {
        if(!Busy && Now>=allowReload&&!Reload.Enabled)Reload.Enabled=true;
        if(!Busy && Now>=refreshDue)StartRefresh(false);
        if(takingScreenshot)return;
        var game=Game.Focused();
        if(game!=lastGame)
        {
            Unregister();Clear();lastGame=game;active=game!=0;
            registerNext=0;timer.Interval=active?16:180;
        }
        if(!active)return;
        if((!scanRegistered||!clearRegistered)&&Now>=registerNext)
        {
            scanRegistered|=!scanRegistered&&Game.Register(Handle,Game.ScanId,Shortcuts.Current.Scan);
            clearRegistered|=!clearRegistered&&Game.Register(Handle,Game.ClearId,Shortcuts.Current.Clear);
            registerNext=Now+5500;
            if(!scanRegistered||!clearRegistered){lastResult=Ui.KeyBusy.With(!scanRegistered?Shortcuts.Current.ScanName:Shortcuts.Current.ClearName);Note(lastResult,3200);}
            else {Status=Ui.ScanReady;Invalidate();}
        }
        var box=Game.Bounds(game);
        if(box.Width<500||box.Height<300){if(scanning||ange.Armed||session.Window!=0)Clear();return;}
        if(session.Window!=0&&box!=session.Bounds){Clear();return;}
        if((ange.Armed||scanning||session.Window!=0)&&MouseNotice.DismissKey()){Clear();return;}
        if(ange.Outside(Cursor.Position,Now)){Clear();return;}
        if(ange.Armed)HandleAnge(ange.Shift(MouseNotice.Shift(),Cursor.Position));
        if(scanning)return;
        var p=Cursor.Position;
        var hit=session.Find(p);
        if(hit!=null && session.Window==game){tip.Present(p,box,hit,data,Offline);return;}
        if(Now<messageUntil)tip.Present(p,box,null,data,Offline,lastNote.Value);
        else if(tip.Visible)tip.Hide();
    }
    void HandleAnge(ActionKind action)
    {
        switch(action)
        {
            case ActionKind.Clear: Clear();break;
            case ActionKind.Hide: Clear(true);break;
            case ActionKind.Refresh: Snap(lastGame,true);break;
        }
    }
    protected override void WndProc(ref Message m)
    {
        if(m.Msg==0xFF&&receivingMouse&&active&&!test)
        {
            ushort flags=MouseNotice.Flags(m.LParam);
            if(flags!=0)
            {
                if(Game.GetForegroundWindow()!=lastGame)Clear();
                else if(ange.Armed)
                {
                    HandleAnge(ange.Mouse(flags,Cursor.Position,MouseNotice.Shift()));
                }
                else if(scanning&&(flags&0xC15)!=0)Clear();
            }
        }
        if(m.Msg==0x312&&!test)
        {
            var id=(int)m.WParam;
            if(id==Game.ClearId&&clearRegistered){Clear();if(active)Note(Ui.Cleared,850);}
            else if(id==Game.ScanId&&scanRegistered&&!scanning&&Game.Focused()==lastGame&&lastGame!=0)Snap(lastGame);
            return;
        }
        base.WndProc(ref m);
    }
    async void Snap(IntPtr h,bool angeOnly=false)
    {
        Clear(angeOnly);int version=captureVersion;
        Listen(true);
        scanning=true;Status=Ui.Scanning;Invalidate();
        try
        {
            // Let the manually selected category render before its single read.
            if(angeOnly)await Task.Delay(105);
            if(IsDisposed||version!=captureVersion||Game.Focused()!=h||MouseNotice.DismissKey())return;
            Game.DwmFlush();
            var box=Game.Bounds(h);
            using var frame=Game.CaptureOnce(h,box);
            var book=data;
            var hits=await Task.Run(()=>new Vision(frame,book).Scan(angeOnly));
            if(IsDisposed||version!=captureVersion||Game.Focused()!=h||Game.Bounds(h)!=box||MouseNotice.DismissKey())return;
            if(angeOnly&&hits.Length==0){Clear();return;}
            ange.Arm(box,hits);
            session.Commit(h,box,hits);
            badges.UpdateRows(hits,box,data);
            lastResult=hits.Length==0?Ui.Miss:Ui.LastScan.With(Totals(hits));
            if(ange.Armed&&!receivingMouse)Note(Ui.MouseError,2800);
            else if(!angeOnly)Note(Summary(hits));
        }
        catch(Exception){if(!IsDisposed&&version==captureVersion){Clear();Note(Ui.CaptureError,3500);}}
        finally{if(!IsDisposed&&version==captureVersion){scanning=false;if(!ange.Armed)Listen(false);}}
    }
    internal static string Totals(Hit[] hits)=>string.Join("   ·   ",hits.GroupBy(h=>h.Source).Select(g=>g.Key+" "+g.Count()));
    internal static MessageText Summary(Hit[] hits)=>hits.Length==0?Ui.RetryScan:Ui.Summary.With(Totals(hits));
    bool takingScreenshot;
    internal ScreenshotSource Source=new();
    internal async Task TakeScreenshot()
    {
        if(takingScreenshot)return;
        var h=Source.Find();
        if(h==0){Note(Ui.NoGame);return;}
        takingScreenshot=true;
        Unregister();Clear();lastGame=0;active=false;
        int version=captureVersion;
        Screenshot.Enabled=false;Status=Ui.WaitGame;Refresh();
        bool Cancelled()=>IsDisposed||version!=captureVersion||MouseNotice.Escape();
        try
        {
            Source.Activate(h);
            // Wait for focus and rendering, never poll the screen for images.
            long deadline=Now+1600;
            while(Source.Focused()!=h&&Now<deadline&&!Cancelled())await Task.Delay(40);
            if(Cancelled()){if(!IsDisposed)Note(Ui.Cancelled);return;}
            if(Source.Focused()!=h){Note(Ui.FocusFailed);return;}
            var box=Game.Bounds(h);
            for(int i=0;i<12;i++){
                await Task.Delay(50);
                if(Cancelled()||Source.Focused()!=h||Game.Bounds(h)!=box){
                    if(!IsDisposed)Note(Ui.Cancelled);
                    return;
                }
            }
            Game.DwmFlush();
            using var frame=Source.Read(h,box);
            var book=data;
            Status=Ui.Reading;Invalidate();
            var hits=await Task.Run(()=>new Vision(frame,book).Scan());
            if(Cancelled()||Source.Focused()!=h||!Enabled){
                if(!IsDisposed)Note(Ui.Cancelled);
                return;
            }
            Status=hits.Length==0?Ui.EmptyImage:Ui.Preview.With(Totals(hits));
            using var preview=new Preview(frame,hits,book,Offline);
            preview.ShowDialog(this);
        }
        catch(Exception){if(!IsDisposed)Note(Ui.CaptureError);}
        finally{
            takingScreenshot=false;
            if(!IsDisposed){
                Screenshot.Enabled=true;Invalidate();
                if(pending!=null)BeginInvoke(Deliver);
            }
        }
    }
}
