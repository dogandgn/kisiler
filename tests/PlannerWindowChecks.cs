using System.Runtime.InteropServices;
namespace Kisiler;

sealed partial class Dashboard
{
    internal void TestRestoreDashboard()=>trayOpen.PerformClick();
}

static partial class FarmChecks
{
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(nint hwnd);
    internal static void PlannerWindow(string folder,Action<Form,string> capture)
    {
        using var app=new Dashboard(true,new Prices(folder)){ShowInTaskbar=false,Opacity=.01};
        Show(app);app.data=Book.Seed;
        app.ExpeditionHelp.Checked=true;
        var session=Fixture(placed:true);
        session.Plan=Replay(session);
        app.dig=session;
        var draftPlan=session.Plan;
        using var w=new ExpeditionWindow(app){ShowInTaskbar=false,Opacity=.01};
        app.desk=w;app.ShowDesk();Application.DoEvents();
        bool Usable()=>app.Visible&&IsWindowEnabled(app.Handle)&&app.PlayButton.Enabled&&IsWindowEnabled(app.PlayButton.Handle);
        void Play(Form editor){
            Check(Usable(),"Dashboard blocked behind "+editor.Text);
            app.Activate();Application.DoEvents();
            Check(app.PlayButton.Focus()&&app.PlayButton.Focused,"Play could not receive keyboard focus");
            app.PlayButton.PerformClick();Application.DoEvents();
            Check(!app.Visible&&w.Visible&&editor.Visible&&!editor.IsDisposed,"Play hid an Expedition window");
            Check(app.dig==session&&app.dig.Plan==draftPlan&&session.Readings.Count==4&&session.Placed.Count==1,"Lost route or trail");
            app.TestRestoreDashboard();Application.DoEvents();
            Check(Usable()&&w.Visible&&editor.Visible,"Tray restore lost a window");
        }
        Check(Usable(),"Planner alone blocked dashboard");
        app.PlayButton.PerformClick();Application.DoEvents();
        Check(!app.Visible&&w.Visible,"Planner hidden on plain Play");
        app.TestRestoreDashboard();Application.DoEvents();
        bool accessible=false,ran=false;
        w.BeginInvoke(()=>{
            var atlas=Application.OpenForms.OfType<AtlasDialog>().Single();
            atlas.Opacity=.01;
            foreach(int n in new[]{0,2,8,10,16,18})atlas.ActivateNode(n,false);
            atlas.ActivateNode(17,false);
            var pending=atlas.Read();
            Check(pending.Points==6&&atlas.tree.Selected==17&&!Find<Button>(atlas,"save").Enabled,"Expected Strategy draft");
            capture(atlas,"strategy");capture(app,"dashboard");
            accessible=Usable();ran=true;
            Console.WriteLine("Strategic Advantage 6/24, main enabled="+IsWindowEnabled(app.Handle)+", play usable="+accessible);
            if(!accessible){atlas.Close();return;}
            Play(atlas);
            Check(atlas.Read()==pending&&atlas.tree.Selected==17&&!Find<Button>(atlas,"save").Enabled,"Lost pending choice");
            app.DeskOpen.PerformClick();Application.DoEvents();
            Check(Application.OpenForms.OfType<AtlasDialog>().Single()==atlas,"Duplicate editor");
            Find<Button>(atlas,"choice2").PerformClick();
            Check(atlas.Read().Strategy==Strategy.Impact,"Selection after restore");
            Play(atlas);
            Check(atlas.Read().Points==7&&atlas.Read().Strategy==Strategy.Impact&&app.Profile.Points==0,"Draft was changed or committed");
            Find<Button>(atlas,"undo").PerformClick();
            Check(atlas.Read()==pending,"Lost undo history");
            Find<Button>(atlas,"cancel").PerformClick();
        });
        w.controlsByName["atlas"].PerformClick();
        Application.DoEvents();
        Check(ran&&accessible,"Disabled native dashboard in Expedition passives");
        Check(w.Enabled&&w.Visible&&app.Profile.Points==0&&app.dig.Plan==draftPlan,"Cancel changed state");
        Console.WriteLine("PASS dashboard, Play, tray restore, six points, pending Strategy, Undo, Cancel, map and placement");
        void Ready(){
            Check(Usable()&&w.Visible&&w.Enabled&&w.ActiveTool==null&&app.ExpeditionHelp.Enabled&&
                app.DeskSwitch.Enabled&&app.League.Enabled,"Session controls were not restored");
            Check(app.dig==session&&session.Plan==draftPlan,"Dismiss changed active session");
        }
        Ready();
        w.controlsByName["farm"].PerformClick();Application.DoEvents();
        var farm=w.ActiveTool as FarmSettings??throw new InvalidOperationException("Farm settings missing");
        farm.Opacity=.01;
        Play(farm);
        Key(farm,Keys.Escape);Application.DoEvents();Ready();
        var fields=session.Fields;
        w.EditField(fields[0].At);Application.DoEvents();
        var editor=w.ActiveTool as FieldEditor??throw new InvalidOperationException("Field editor missing");
        editor.Opacity=.01;
        Play(editor);
        editor.CancelButton!.PerformClick();Application.DoEvents();Ready();
        Check(session.Fields==fields,"Cancel changed fields");
        w.controlsByName["compare"].PerformClick();Application.DoEvents();
        var comparison=w.ActiveTool as RouteComparison??throw new InvalidOperationException("Route details missing");
        comparison.Opacity=.01;
        Play(comparison);
        Key(comparison,Keys.Escape);Application.DoEvents();Ready();
        Console.WriteLine("PASS Play and tray restore with farm, field and route details, Escape or Cancel");
        app.PlayButton.PerformClick();Application.DoEvents();
        w.controlsByName["atlas"].PerformClick();Application.DoEvents();
        var reopened=w.ActiveTool as AtlasDialog??throw new InvalidOperationException("Could not edit with dashboard hidden");
        reopened.Opacity=.01;
        reopened.ActivateNode(0,false);
        app.TestRestoreDashboard();Application.DoEvents();
        Check(Usable()&&reopened.Visible&&reopened.Read().Points==1,"Tray lost new draft");
        Check(!w.Enabled&&!app.League.Enabled&&!app.DeskSwitch.Enabled&&!app.ExpeditionHelp.Enabled,"Session not protected");
        reopened.Close();Application.DoEvents();Ready();
        Check(app.Profile.Points==0,"Window close committed draft");
        Console.WriteLine("PASS start editor while dashboard hidden, restore, close draft and release controls");
    }
}
