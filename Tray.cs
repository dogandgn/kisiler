namespace Kisiler;

sealed partial class Dashboard
{
    readonly NotifyIcon tray=new();
    readonly ContextMenuStrip trayMenu=new();
    readonly ToolStripMenuItem trayOpen=new(),trayExit=new();
    internal bool StartInTray;
    protected override bool ShowWithoutActivation=>StartInTray;

    void LocalizeTray()
    {
        trayOpen.Text=Ui.TrayOpen;
        trayExit.Text=Ui.TrayExit;
        tray.Text=Visible?Text:Ui.TrayHint;
    }

    void SetupTray(EventWaitHandle? restore)
    {
        trayMenu.Items.Add(trayOpen);
        trayMenu.Items.Add(trayExit);
        trayOpen.Click+=(_,_)=>RestoreDashboard();
        trayMenu.Opening+=(_,_)=>trayExit.Enabled=Enabled;
        trayExit.Click+=(_,_)=>{if(Enabled)Close();};
        tray.ContextMenuStrip=trayMenu;
        tray.Icon=Icon??SystemIcons.Application;
        tray.MouseClick+=(_,e)=>{
            if(e.Button==MouseButtons.Left)RestoreDashboard();
        };
        // Keep a single notification icon registered until the process exits.
        VisibleChanged+=(_,_)=>LocalizeTray();
        Shown+=(_,_)=>{
            tray.Visible=true;
            if(StartInTray){StartInTray=false;Hide();}
        };
        PlayButton.Click+=(_,_)=>Hide();
        if(restore!=null)timer.Tick+=(_,_)=>{
            if(restore.WaitOne(0))RestoreDashboard();
        };
        Disposed+=(_,_)=>{
            tray.Dispose();
            trayMenu.Dispose();
        };
    }

    void RestoreDashboard()
    {
        if(IsDisposed||Disposing)return;
        if(!Enabled){
            OwnedForms.LastOrDefault(f=>f.Visible)?.Activate();
            return;
        }
        if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
        if(!Visible)Show();
        Activate();
    }
}
