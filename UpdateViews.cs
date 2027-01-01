using System.Diagnostics;
using static Kisiler.Style;

namespace Kisiler;

sealed partial class Dashboard
{
    internal readonly ActionButton SettingsButton=new(""){TabIndex=12};
    CancellationTokenSource? updateCheck;
    Offer? pending;
    UpdatePrefs prefs=new();
    bool delivering;
    void LocalizeSettings(){
        SettingsButton.Text=SettingsButton.AccessibleName="⚙ "+(Ui.English?"Settings":"Ayarlar");
    }
    void SetupUpdates()
    {
        prefs=UpdatePrefs.Load(prices.Folder);
        Controls.Add(SettingsButton);
        SettingsButton.Click+=(_,_)=>{
            updateCheck?.Cancel();pending=null;
            using var settings=new UpdateSettings(prefs,prices.Folder,en=>SetLanguage(en));
            settings.ShowDialog(this);
            prefs=settings.Preferences;Invalidate();
            if(settings.Restart)Close();
        };
        if(test)return;
        Shown+=async (_,_)=>{
            var mode=Environment.GetCommandLineArgs().ElementAtOrDefault(1);
            if(mode=="--restored"){
                Status=new("Güncelleme başarısız. Önceki sürüm geri yüklendi.","Update failed. Previous version restored.");Invalidate();return;
            }
            if(mode=="--updated"){
                Status=new("Güncelleme tamamlandı. "+Updates.Current+" hazır.","Update complete. "+Updates.Current+" is ready.");Invalidate();return;
            }
            if(!prefs.Startup)return;
            using var cancel=updateCheck=new();
            try{
                var offer=await Updates.Check(prefs.Beta,cancel.Token);
                if(cancel.IsCancellationRequested||IsDisposed||offer==null||!prefs.Prompt(offer.Package.Tag))return;
                pending=offer;Deliver();
            }catch{ /* Offline startup must not interrupt price checks. Manual checks report errors. */ }
            finally{updateCheck=null;}
        };
        Activated+=(_,_)=>{if(pending!=null&&!delivering)BeginInvoke(Deliver);};
    }
    void Deliver(){
        if(takingScreenshot||IsDisposed||pending==null||delivering||!Enabled||!ContainsFocus||WindowState==FormWindowState.Minimized||Game.Focused()!=0)return;
        delivering=true;
        try{
            using var dialog=new UpdatePrompt(pending,prefs.Auto);
            pending=null;dialog.ShowDialog(this);
            if(dialog.Skip){prefs=prefs with {Skip=dialog.ReleaseTag};prefs.Save(prices.Folder);}
            if(dialog.Restart)Close();
        }finally{delivering=false;}
    }
}

abstract class UpdateForm:PanelWindow
{
    readonly Dictionary<Control,Rectangle> layout=new();
    readonly int logicalHeight;
    protected override int LogicalHeight=>logicalHeight;
    protected static string T(string tr,string en)=>Ui.English?en:tr;
    protected int S(int n)=>(int)Math.Round(n*Dpi(this));
    protected int W=436;
    protected UpdateForm(int height)
    {
        logicalHeight=height;
        AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;
        ShowInTaskbar=false;MaximizeBox=false;MinimizeBox=false;ShowIcon=false;
        DoubleBuffered=true;BackColor=Bg;ForeColor=Ink;
        ClientSize=new(S(W),S(height));Text="KİŞİLER  "+Updates.Current;
    }
    protected TControl Put<TControl>(TControl c,int x,int y,int w,int h) where TControl:Control{
        c.TabIndex=Controls.Count;
        layout[c]=new(x,y,w,h);
        c.SetBounds(S(x),S(y),S(w),S(h));Controls.Add(c);return c;
    }
    protected override void Relayout()
    {
        ClientSize=new(S(W),S(logicalHeight));
        foreach(var (control,r) in layout)
            control.Bounds=Rectangle.FromLTRB(S(r.Left),S(r.Top),S(r.Right),S(r.Bottom));
    }
    protected static void Caption(Control c,string text)=>c.AccessibleName=c.Text=text;
    protected void Frame(Graphics g,string title)
    {
        Prepare(g,Dpi(this));
        Surface(g,W,(int)Math.Round(ClientSize.Height/Dpi(this)));
        Mark(g,W/2,20);Title(g,title,14,32,W-28,32,21,Gold);Rule(g,24,74,W-48);
    }
    protected void Report(string message){
        AccessibleDescription=message;Invalidate();
        if(IsHandleCreated)AccessibilityNotifyClients(AccessibleEvents.DescriptionChange,-1);
    }
}

sealed class SettingToggle:CheckBox
{
    internal SettingToggle(){DoubleBuffered=true;FlatStyle=FlatStyle.Flat;SetStyle(ControlStyles.Opaque,true);}
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;PaintBase(this,g,true);var d=Dpi(this);Prepare(g,d);
        int w=(int)(Width/d),h=(int)(Height/d);
        var color=!Enabled?Dim:Checked?Gold:Ink;
        PanelBox(g,1,9,18,18,3,Checked?C("662714"):Bg,Focused?Gold:Border);
        if(Checked){
            using var check=new Pen(color,2);
            g.DrawLines(check,new Point[]{new(5,18),new(9,22),new(15,14)});
        }
        Style.Text(g,Text,27,0,w-30,h,14,Enabled?Ink:Dim);
        if(Focused)ControlPaint.DrawFocusRectangle(g,new Rectangle(24,3,w-26,h-6),Gold,Bg);
    }
}

sealed partial class UpdateSettings:UpdateForm
{
    readonly string folder;
    readonly Action<bool> language;
    internal UpdatePrefs Preferences {get;private set;}
    internal readonly CheckBox Startup,Notify,Auto,Beta;
    internal readonly ActionButton Check,Done,TR,EN;
    internal bool Restart;
    readonly CancellationTokenSource cancel=new();
    internal Func<bool,CancellationToken,Task<Offer?>> Lookup=(beta,ct)=>Updates.Check(beta,ct);
    MessageText message;
    bool working,changing;
    CheckBox Toggle(int y,bool selected)=>Put(new SettingToggle{AutoSize=false,BackColor=Style.Panel,
        Font=Style.Font(14*Dpi(this)),ForeColor=Ink,Cursor=Cursors.Hand,Checked=selected,UseVisualStyleBackColor=false},38,y,W-76,36);
    internal UpdateSettings(UpdatePrefs current,string root,Action<bool> change):base(638)
    {
        folder=root;Preferences=current;language=change;
        TR=Put(new ActionButton("Türkçe"),W-218,89,92,34);
        EN=Put(new ActionButton("English"),W-122,89,98,34);
        TR.Click+=(_,_)=>Choose(false);EN.Click+=(_,_)=>Choose(true);
        SetupShortcuts();
        Startup=Toggle(324,current.Startup);Notify=Toggle(361,current.Notify);
        Auto=Toggle(398,current.Auto);Beta=Toggle(435,current.Beta);
        foreach(var c in new[]{Startup,Notify,Auto,Beta})c.CheckedChanged+=(_,_)=>Save();
        Check=Put(new ActionButton("",true),24,555,W-157,42);
        Done=Put(new ActionButton(""),W-129,555,105,42);
        Done.Click+=(_,_)=>Close();CancelButton=Done;
        Check.Click+=async (_,_)=>await CheckNow();
        Localize();
    }
    void Choose(bool en){language(en);Localize();}
    void Localize(){
        RefreshKeys();
        TR.Primary=!Ui.English;EN.Primary=Ui.English;
        Caption(Startup,T("Açılışta güncellemeleri kontrol et","Check for updates on startup"));
        Caption(Notify,T("Yeni sürüm bildirimi göster","Show update notifications"));
        Caption(Auto,T("Otomatik indir, kur ve yeniden başlat","Download, install and restart automatically"));
        Caption(Beta,T("Beta sürümlerini dahil et","Include beta releases"));
        Caption(Check,working?T("Kontrol ediliyor…","Checking…"):T("Şimdi kontrol et","Check for updates"));
        Caption(Done,T("Kapat","Close"));
        Auto.Enabled=Startup.Checked&&!working;
        Notify.Enabled=Startup.Checked&&!working&&!Auto.Checked;
        Invalidate(true);
    }
    void Save(){
        if(changing)return;
        changing=true;
        if(!Startup.Checked)Auto.Checked=false;
        Preferences=Preferences with {Startup=Startup.Checked,Notify=Notify.Checked,Auto=Auto.Checked,Beta=Beta.Checked};
        message=Preferences.Save(folder)?new("Tercihler kaydedildi.","Preferences saved."):new("Ayarlar kaydedilemedi.","Could not save preferences.");
        changing=false;Localize();Report(message.Value);
    }
    internal async Task CheckNow()
    {
        if(working)return;
        working=true;Startup.Enabled=Beta.Enabled=Check.Enabled=false;
        message=new("GitHub sürümleri kontrol ediliyor…","Checking GitHub releases…");Localize();Report(message.Value);
        try{
            var offer=await Lookup(Preferences.Beta,cancel.Token);
            if(IsDisposed||cancel.IsCancellationRequested)return;
            if(offer==null){message=new("En güncel sürümü kullanıyorsun.","You are up to date.");return;}
            message=new("Yeni sürüm mevcut  ·  "+offer.Package.Tag,"Update available  ·  "+offer.Package.Tag);
            using var prompt=new UpdatePrompt(offer,false);
            prompt.ShowDialog(this);
            if(prompt.Skip){
                Preferences=Preferences with{Skip=prompt.ReleaseTag};
                message=Preferences.Save(folder)?new(prompt.ReleaseTag+" atlandı.",prompt.ReleaseTag+" skipped."):new("Tercih kaydedilemedi.","Could not save preference.");
            }
            if(prompt.Restart){Restart=true;Close();}
        }catch(Exception e){
            message=e is HttpRequestException or OperationCanceledException?
                new("GitHub’a ulaşılamadı. Tekrar dene.","Cannot reach GitHub. Try again."):
                new("Sürüm doğrulanamadı. Kurulum engellendi.","Release verification failed. Installation blocked.");
        }finally{
            working=false;
            if(!IsDisposed&&!cancel.IsCancellationRequested){Startup.Enabled=Beta.Enabled=Check.Enabled=true;Localize();Report(message.Value);}
        }
    }
    protected override void OnFormClosing(FormClosingEventArgs e){cancel.Cancel();base.OnFormClosing(e);}
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;Frame(g,T("Ayarlar","Settings"));
        Style.Text(g,T("UYGULAMA DİLİ","LANGUAGE"),26,89,155,34,12,Gold,true);
        Style.Text(g,T("KISAYOLLAR","SHORTCUTS"),26,130,165,24,12,Gold,true);
        Style.Text(g,T("Tara","Scan"),26,156,170,23,12,Ink);
        Style.Text(g,T("Temizle","Clear"),W/2+6,156,170,23,12,Ink);
        Style.Text(g,T("Harita tara","Scan map"),26,220,170,23,12,Ink);
        Style.Text(g,T("Haritayı onayla","Confirm map"),W/2+6,220,180,23,12,Ink);
        Style.Text(g,T("GÜNCELLEMELER","UPDATES"),26,292,166,25,12,Gold,true);
        Style.Text(g,"KİŞİLER   "+Updates.Current,W-186,292,160,25,12,Dim,true,true);
        PanelBox(g,25,320,W-50,157,6,Style.Panel,Border,true);
        Style.Text(g,Preferences.Auto?T("Oyun ön plandayken kurulum bekler.","Installation waits while the game is in focus."):
            T("Kurulum için önce onay istenir.","You choose when to install."),26,485,W-52,24,13,Dim);
        var s=message.Value;
        if(s==""&&!string.IsNullOrEmpty(Preferences.Skip))s=T("Atlanan sürüm  ·  ","Skipped version  ·  ")+Preferences.Skip;
        Style.Text(g,s,26,513,W-52,32,13,Gold,true);
        Title(g,"GitHub   ·   dogandgn / kisiler",12,601,W-24,21,11,Dim);
    }
}

sealed class UpdatePrompt:UpdateForm
{
    readonly Offer offer;
    readonly ActionButton Install,Manual,Later,Ignore;
    readonly CancellationTokenSource cancel=new();
    internal bool Restart,Skip;
    internal string ReleaseTag=>offer.Package.Tag;
    string status="";
    int percent;
    bool working;
    internal UpdatePrompt(Offer update,bool auto):base(483)
    {
        offer=update;
        Install=Put(new ActionButton(T("Otomatik güncelle","Update automatically"),true),24,300,W-48,43);
        Manual=Put(new ActionButton(T("Manuel indir","Download manually")),24,348,W/2-27,40);
        Later=Put(new ActionButton(T("Daha sonra","Later")),W/2+3,348,W/2-27,40);
        Ignore=Put(new ActionButton(T("Bu sürümü atla","Skip this version")),W/2-90,404,180,34);
        AccessibleDescription=ReleaseTag+"  "+offer.Package.Notes;
        CancelButton=Later;
        Later.Click+=(_,_)=>Close();
        Ignore.Click+=(_,_)=>{Skip=true;Close();};
        Manual.Click+=(_,_)=>{
            try{Process.Start(new ProcessStartInfo(offer.Package.Page){UseShellExecute=true});Close();}
            catch{status=T("Tarayıcı açılamadı. GitHub Releases’ı kontrol et.","Cannot open browser. Check GitHub Releases.");Report(status);}
        };
        Install.Click+=async (_,_)=>await Run();
        if(auto)Shown+=async (_,_)=>await Run();
    }
    async Task Run(){
        if(working)return;
        working=true;Install.Enabled=Manual.Enabled=Ignore.Enabled=false;
        Caption(Later,T("İptal","Cancel"));Caption(Install,T("İndiriliyor…","Downloading…"));
        status=T("İndirme başlıyor…","Starting download…");Report(status);
        try{
            var progress=new Progress<int>(p=>{
                if(IsDisposed||!working)return;
                percent=p;status=p==100?T("Paket doğrulanıyor…","Verifying package…"):T("İndiriliyor  ·  %","Downloading  ·  ")+p+(Ui.English?"%":"");
                Report(status);
            });
            await UpdateInstall.Begin(offer,cancel.Token,progress,()=>!IsDisposed&&ContainsFocus&&WindowState!=FormWindowState.Minimized);
            Restart=true;Close();
        }catch(Exception ex){
            if(IsDisposed||cancel.IsCancellationRequested)return;
            working=false;percent=0;
            status=ex switch{
                System.Security.Cryptography.CryptographicException or InvalidDataException=>T("Paket doğrulanamadı. Kurulum durduruldu.","Package verification failed. Installation blocked."),
                HttpRequestException or OperationCanceledException=>T("İndirme kesildi. Yeniden dene.","Download interrupted. Try again."),
                InvalidOperationException=>T("Uygulamayı önde tut veya manuel indir.","Keep KİŞİLER in focus or download manually."),
                _=>T("Kurulum yapılamadı. Manuel indirmeyi dene.","Cannot install. Try a manual download.")
            };
            Caption(Install,T("Tekrar dene","Try again"));Caption(Later,T("Daha sonra","Later"));
            Install.Enabled=Manual.Enabled=Ignore.Enabled=true;Report(status);
        }
    }
    protected override void OnFormClosing(FormClosingEventArgs e){cancel.Cancel();base.OnFormClosing(e);}
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;Frame(g,T("Yeni sürüm mevcut","Update available"));
        Title(g,Updates.Current+"    →    "+ReleaseTag,18,82,W-36,33,18,Mint);
        Style.Text(g,T("YENİLİKLER","WHAT’S NEW"),26,118,170,24,12,Gold,true);
        Style.Text(g,(offer.Package.Size/1048576d).ToString("0.#",Ui.Culture)+" MB",W-142,118,116,24,12,Dim,false,true);
        PanelBox(g,25,146,W-50,108,6,Style.Panel,Border);
        using var font=Style.Font(14);
        using var ink=new SolidBrush(Ink);
        using var format=new StringFormat{Trimming=StringTrimming.EllipsisWord,FormatFlags=StringFormatFlags.LineLimit};
        g.DrawString(offer.Package.Notes,font,ink,new RectangleF(37,155,W-74,92),format);
        Style.Text(g,status.Length>0?status:T("Kurulumdan sonra KİŞİLER yeniden açılır.","KİŞİLER will restart after installation."),26,260,W-52,30,13,status.Length==0?Dim:Gold);
        if(working){using var pen=new Pen(Mint,3);g.DrawLine(pen,26,293,26+(W-52)*percent/100,293);}
        Title(g,T("GitHub Releases   ·   İmza doğrulandı","GitHub Releases   ·   Signature verified"),12,446,W-24,23,12,Dim);
    }
}
