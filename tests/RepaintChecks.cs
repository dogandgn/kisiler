using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Kisiler;

static class RepaintChecks
{
    // Capture this process's own test window, after WM_PAINT. DrawToBitmap
    // alone does a fresh print pass and missed the 1.4 stale back-buffer bug.
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h,IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dest,int x,int y,int w,int h,IntPtr source,int a,int b,int op);
    static readonly string Folder=Path.Combine(Path.GetTempPath(),"Kisiler-ui-"+Guid.NewGuid().ToString("N"));
    static string? output;
    static int frames,buttons;
    static void Check(bool pass,string msg){if(!pass)throw new InvalidOperationException(msg);}
    static void Show(Form f){
        f.ShowInTaskbar=false;
        f.StartPosition=FormStartPosition.Manual;f.Location=new(10,10);f.Opacity=.01;
        f.Show();Application.DoEvents();f.Refresh();Application.DoEvents();Game.DwmFlush();
    }
    static Bitmap Actual(Form f)
    {
        var result=new Bitmap(f.ClientSize.Width,f.ClientSize.Height);
        using var g=Graphics.FromImage(result);
        var src=GetDC(f.Handle);var dest=g.GetHdc();
        try{Check(src!=0&&BitBlt(dest,0,0,result.Width,result.Height,src,0,0,0x00CC0020),"Window DC unavailable");}
        finally{g.ReleaseHdc(dest);ReleaseDC(f.Handle,src);}
        return result;
    }
    static int[] Pixels(Bitmap b)
    {
        var p=b.LockBits(new Rectangle(Point.Empty,b.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try{
            var pixels=new int[b.Width*b.Height];
            Marshal.Copy(p.Scan0,pixels,0,pixels.Length);return pixels;
        }finally{b.UnlockBits(p);}
    }
    static void Save(Bitmap b,string label){
        if(output!=null)b.Save(Path.Combine(output,label+".png"),ImageFormat.Png);
    }
    static void Inspect(Form f,string label,bool save=false)
    {
        Application.DoEvents();Game.DwmFlush();
        using var actual=Actual(f);
        if(save)Save(actual,label);
        using var print=new Bitmap(f.Width,f.Height);
        f.DrawToBitmap(print,new Rectangle(Point.Empty,f.Size));
        var offset=f.PointToScreen(Point.Empty)-new Size(f.Location);
        Check(offset.Y+actual.Height<=print.Height&&offset.X+actual.Width<=print.Width,
            $"Invalid print extent {print.Size} client {actual.Size} offset {offset}");
        var a=Pixels(actual);var b=Pixels(print);
        var children=f.Controls.Cast<Control>().Where(c=>c.Visible).ToArray();
        Check(children.Length>0,label+" missing controls");
        foreach(var child in children){
            var r=child.Bounds;
            Check(f.ClientRectangle.Contains(r),label+" clipped "+child.Text);
            Check(!children.Any(c=>c!=child&&r.IntersectsWith(c.Bounds)),label+" overlap "+child.Text);
            if(child is not ButtonBase)continue;
            int different=0,light=0;
            for(int y=r.Top;y<r.Bottom;y++)
            for(int x=r.Left;x<r.Right;x++){
                int v=a[y*actual.Width+x],q=b[(y+offset.Y)*print.Width+x+offset.X];
                if(((v>>16)&255)>130)light++;
                // Off-screen GDI+ antialiasing can differ by a few channel values.
                if(Math.Abs((v&255)-(q&255))>8||Math.Abs(((v>>8)&255)-((q>>8)&255))>8||
                    Math.Abs(((v>>16)&255)-((q>>16)&255))>8)different++;
            }
            int tolerance=r.Width*r.Height/2000; // allow 0.05% for glyph rasterization
            if(different>tolerance||light<5)Save(actual,label+"-failed");
            Check(light>=5,label+" blank "+child.Text);
            Check(different<=tolerance,$"{label} {child.Text} has {different} stale pixels");
            buttons++;
        }
        frames++;
    }
    static void Repaint(Form f){f.Invalidate(true);f.Update();Application.DoEvents();}
    static void Settings(Dashboard app,int dpi,Size area,string prefix){
        using var s=new UpdateSettings(new(),Folder,en=>{if(en)app.English.PerformClick();else app.Turkish.PerformClick();});
        Show(s);s.Fit(dpi,area);s.TR.Focus();Repaint(s);Inspect(s,prefix+"-settings",true);
        using var baseline=Actual(s);
        for(int i=0;i<4;i++){
            s.EN.PerformClick();s.Auto.Focus();s.Auto.Checked=true;
            s.Beta.Checked=true;s.Startup.Checked=false;Repaint(s);
            Check(!s.Notify.Enabled&&!s.Auto.Enabled&&!s.Auto.Checked,"disabled settings");
            Inspect(s,prefix+"-disabled",i==0);
            s.Startup.Checked=true;s.Beta.Checked=false;s.Notify.Checked=false;
            s.Notify.Focus();s.Notify.Checked=true;s.TR.PerformClick();s.TR.Focus();
            s.Beta.Invalidate(new Rectangle(1,0,s.Beta.Width/2,s.Beta.Height));s.Beta.Update();
            Inspect(s,prefix+"-repeat");
        }
        using var final=Actual(s);
        Save(final,prefix+"-cycled");
        // Compare the two real paints as well, ignoring sparse glyph edge variation.
        var before=Pixels(baseline);var after=Pixels(final);
        foreach(Control c in s.Controls){
            int delta=0;
            for(int y=c.Top;y<c.Bottom;y++)
            for(int x=c.Left;x<c.Right;x++){
                int i=y*final.Width+x;
                if(before[i]!=after[i])delta++;
            }
            Check(delta<=c.Width*c.Height/2000,$"{prefix} {delta} pixels changed after repeated repaint "+c.Text);
        }
        s.ScanKey.Focus();s.ScanKey.PerformClick();s.CaptureKey(Shortcuts.Current.Clear);
        Inspect(s,prefix+"-collision");s.CaptureKey(Keys.Escape);
        s.EN.PerformClick();s.Lookup=(_,_)=>Task.FromException<Offer?>(new HttpRequestException());
        s.Check.PerformClick();Inspect(s,prefix+"-error");
        var wait=new TaskCompletionSource<Offer?>();
        s.Lookup=(_,_)=>wait.Task;s.Check.PerformClick();Inspect(s,prefix+"-checking");
        wait.SetResult(null);Application.DoEvents();Inspect(s,prefix+"-current");
        Check(s.Check.Enabled&&s.AccessibleDescription!.Contains("up to date"),"check retry");
        s.Done.PerformClick();
    }
    static void ExpeditionOverlay()
    {
        using var overlay=new Badges{Opacity=.01};
        var area=new Rectangle(0,0,1920,1080);
        var skill=new Hit(new(50,153,494,40),"",null,false,1,Recipe:true,Reward:new("Repulsion","Skill",20));
        var orb=new Hit(new(50,200,494,40),"Currency/greater-exalted-orb",3,false,1,Recipe:true,Reward:new("Greater Exalted Orb"));
        var unread=skill with {Box=new(50,247,494,40),Reward=new("")};
        foreach(bool english in new[]{true,false}){
            Ui.English=english;
            foreach(bool mixed in new[]{false,true}){
                Hit[] rows=mixed?[skill,orb,unread]:[skill,unread];
                overlay.UpdateRows(rows,area,Book.Seed);
                Application.DoEvents();overlay.Refresh();Game.DwmFlush();
                Check(overlay.Visible,"Missing Expedition overlay");
                using var frame=Actual(overlay);
                Save(frame,$"expedition-{english}-{mixed}");
                foreach(var row in rows){
                    var b=Badges.PriceBox(row.Box);b.Offset(-overlay.Left,-overlay.Top);
                    Check(new Rectangle(Point.Empty,frame.Size).Contains(b),"Clipped price");
                    int ink=0;
                    for(int y=b.Top+4;y<b.Bottom-4;y++)
                    for(int x=b.Left+4;x<b.Right-4;x++)
                        if(frame.GetPixel(x,y).G>128)ink++;
                    Check(ink>20,"Invisible Expedition price");
                }
            }
        }
        overlay.UpdateRows([],area,Book.Seed);
        Check(!overlay.Visible,"Stale Expedition overlay");
        Console.WriteLine("PASS real Windows overlay, unpriced and mixed rows, TR/EN, clear");
    }
    [STAThread] static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        RewardChecks.Run();
        if(args.Length>0)output=Directory.CreateDirectory(args[0]).FullName;
        TrialChecks.Run();
        Dashboard.CheckTray(Folder);
        if(args.Length==3)TrialChecks.Screens(args[1],args[2]);
        ExpeditionOverlay();
        using var host=new Form{ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new(-3500,-2500)};
        host.Show();Application.DoEvents();
        using var app=new Dashboard(true,new Prices(Folder));Show(app);
        Check(app.Text.StartsWith("KİŞİLER "),"product title");
        Check(UpdateInstall.SupportedName("HoverPrice.exe")&&UpdateInstall.SupportedName("KİŞİLER.exe")
            &&!UpdateInstall.SupportedName("../KİŞİLER.exe"),"updater target names");
        ScreenshotChecks.Run(app);
        foreach(var (dpi,area) in new[]{(96,new Size(1920,1032)),(120,new Size(1920,1032)),
            (144,new Size(1920,1032)),(168,new Size(2560,1392)),(192,new Size(3840,2100)),
            (96,new Size(1366,720)),(144,new Size(1280,680))}){
            // Windows caps top-level windows to the physical desktop even for a
            // simulated large monitor. Exercise the same fit logic as the app.
            var available=Size.Subtract(Screen.PrimaryScreen!.Bounds.Size,new Size(0,12));
            var work=new Size(Math.Min(available.Width,area.Width),Math.Min(available.Height,area.Height));
            string name=$"dpi-{dpi}-{work.Height}";
            app.Fit(dpi,work);app.LayoutUI();app.Turkish.PerformClick();
            Check(app.Screenshot.Text=="Ekran görüntüsü al","Turkish capture action");
            Repaint(app);Inspect(app,name+"-dashboard",true);
            Check(app.Height<=work.Height,"work area overflow");
            app.LayoutUI(372);app.English.PerformClick();app.Units[1].Checked=true;app.Search.Text="Vaal Orb";
            Check(app.Screenshot.Text=="Take screenshot","English capture action");
            Repaint(app);Inspect(app,name+"-narrow",true);
            app.LayoutUI();app.Search.Clear();app.Units[0].Checked=true;app.Turkish.PerformClick();
            Settings(app,dpi,work,name);
            foreach(bool en in new[]{true,false}){
                Ui.English=en;
                var sample=new Package("v1.6",52000000,"","","Improved item recognition\nNew controls","Eşya tanıma iyileştirildi.\nYeni kontroller eklendi.");
                using var p=new UpdatePrompt(new Offer(sample,[]),false);Show(p);p.Fit(dpi,work);
                foreach(Control c in p.Controls){c.Focus();c.Refresh();Inspect(p,name+"-prompt"+en,c.TabIndex==1);}
                p.Close();
            }
            Console.WriteLine($"PASS {name} scale {app.PanelScale:0.##}");
        }
        app.Close();
        Console.WriteLine($"PASS {frames} frames, {buttons} individual control checks");
    }
}
