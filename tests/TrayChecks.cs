namespace Kisiler;

sealed partial class Dashboard
{
    internal static void CheckTray(string folder)
    {
        static void Require(bool ok,string message){
            if(!ok)throw new InvalidOperationException(message);
        }
        var name=@"Local\KisilerTest."+Guid.NewGuid().ToString("N");
        var show=name+".Show";
        using(var old=new Mutex(false,name))
        using(var legacy=new EventWaitHandle(false,EventResetMode.AutoReset,show)){
            int prompts=0;
            using var cancelled=Program.Acquire(name,show,()=>{prompts++;return false;});
            Require(cancelled==null&&prompts==1&&!legacy.WaitOne(0),"Silently restored the wrong version");
            using var current=Program.Acquire(name,show,()=>{prompts++;old.Dispose();return true;});
            Require(current!=null&&prompts==2,"Could not switch versions after exit");
            using var build=new EventWaitHandle(false,EventResetMode.ManualReset,show+"."+Updates.Current);
            using var second=Program.Acquire(name,show,()=>throw new InvalidOperationException("Unexpected version prompt"));
            Require(second==null&&legacy.WaitOne(0),"Did not restore matching version");
        }
        Console.WriteLine("PASS desktop shortcut version mismatch, cancel, retry after exit, same build restore");
        using(var background=new Dashboard(true,new Prices(folder)){StartInTray=true,Opacity=.01}){
            background.Show();Application.DoEvents();
            Require(!background.Visible&&background.tray.Visible&&!background.StartInTray,"Did not start in tray");
            background.trayOpen.PerformClick();
            Require(background.Visible&&background.tray.Visible,"Tray startup did not restore");
            Require(!background.ExpeditionHelp.Checked&&!background.UseDesk,"Helper enabled on tray startup");
            background.Close();
        }
        using var signal=new EventWaitHandle(false,EventResetMode.AutoReset);
        using var app=new Dashboard(true,new Prices(folder),signal){
            Opacity=.01,StartPosition=FormStartPosition.Manual,Location=new(8,8)
        };
        app.Show();
        Application.DoEvents();
        Require(app.Visible&&app.ShowInTaskbar&&app.tray.Visible,"Tray missing on launch");
        app.LayoutUI(372);
        var hwnd=app.Handle;
        app.Search.Text="Vaal Orb";
        // Use the normal message loop without contacting a league or the running game.
        app.refreshDue=long.MaxValue;
        app.takingScreenshot=true;
        app.timer.Start();
        bool disposed=false;
        app.tray.Disposed+=(_,_)=>disposed=true;
        foreach(bool en in new[]{true,false}){
            app.SetLanguage(en,false);
            Require(app.trayOpen.Text==Ui.TrayOpen&&app.trayExit.Text==Ui.TrayExit,"Open window tray language");
            app.PlayButton.PerformClick();
            Application.DoEvents();
            Require(!app.Visible&&app.IsHandleCreated&&app.Handle==hwnd,"Dashboard handle lost");
            Require(app.tray.Visible&&app.tray.Icon!=null&&app.tray.Text==Ui.TrayHint,"Tray icon missing");
            Require(app.tray.Text.Contains(Updates.Current[1..]),"Tray version missing");
            Require(app.trayMenu.Items[0].Text==Ui.TrayOpen&&app.trayMenu.Items[1].Text==Ui.TrayExit,"Tray language");
            app.trayMenu.Items[0].PerformClick();
            Require(app.Visible&&app.ShowInTaskbar&&app.tray.Visible&&app.Search.Text=="Vaal Orb","Restore or state lost");
            app.WindowState=FormWindowState.Minimized;
            app.RestoreDashboard();
            Require(app.WindowState==FormWindowState.Normal&&app.tray.Visible,"Tray lost on restore from taskbar");
            app.PlayButton.PerformClick();
            signal.Set();
            var limit=Environment.TickCount64+2500;
            while(!app.Visible&&Environment.TickCount64<limit){Application.DoEvents();Thread.Sleep(10);}
            Require(app.Visible&&app.tray.Visible&&app.Handle==hwnd,"Second launch did not reopen dashboard");
        }
        app.PlayButton.PerformClick();
        app.trayMenu.Items[1].PerformClick();
        Require(app.IsDisposed&&disposed,"Exit left tray icon or window active");
        Console.WriteLine("PASS tray hide, preserved handle and state, menu, timer, shortcut restore, TR/EN, exit");
    }
}
