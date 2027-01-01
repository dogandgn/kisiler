using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Kisiler;

static class RepaintChecks
{
    // Capture this process's own test window, after WM_PAINT. DrawToBitmap
    // alone does a fresh print pass and missed the 1.4 stale back-buffer bug.
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] internal static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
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
        s.MapKey.PerformClick();s.CaptureKey(Keys.F7);
        Check(Shortcuts.Current.Map==Keys.F9,"Conflict with scan key");
        s.ConfirmKey.PerformClick();s.CaptureKey(Keys.Escape);
        Check(Shortcuts.Current.Confirm==(Keys.Shift|Keys.F9),"Cancel map binding");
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
    static void HelperViews()
    {
        using var app=new Dashboard(true,new Prices(Folder));
        Show(app);app.Fit(96,new(1920,1032));app.Turkish.PerformClick();
        var toggle=app.ExpeditionHelp;
        Check(!toggle.Checked,"Helper must start off");
        foreach(bool on in new[]{false,true}){
            toggle.Checked=on;
            app.League.Focus();
            foreach(int width in new[]{466,372}){
                app.LayoutUI(width);Repaint(app);
                Inspect(app,$"helper-{(on?"on":"off")}-{width}",true);
            }
        }
        app.English.PerformClick();Repaint(app);Inspect(app,"helper-en-372",true);
        Check(toggle.StateLabel=="Active","English on text");
        app.LayoutUI();app.Turkish.PerformClick();
        // Keep the test control clear of widgets near the screen edges.
        var work=Screen.FromControl(app).WorkingArea;
        app.Location=new(work.Left+(work.Width-app.Width)/2,work.Top+(work.Height-app.Height)/2);
        app.TopMost=true;app.BringToFront();Repaint(app);Game.DwmFlush();
        Check(app.SelectNextControl(app.Units.Last(),true,true,true,false)&&toggle.Focused,"Tab order to helper");
        // Dispatch to this isolated control only. Never send input to the desktop.
        void Key(Keys code){
            var key=Message.Create(toggle.Handle,0x100,(IntPtr)code,IntPtr.Zero);
            if(!toggle.PreProcessMessage(ref key)){
                SendMessage(toggle.Handle,0x100,(IntPtr)code,IntPtr.Zero);
                SendMessage(toggle.Handle,0x101,(IntPtr)code,IntPtr.Zero);
            }
            Application.DoEvents();
        }
        Repaint(app);Inspect(app,"helper-focus",true);
        Key(Keys.Space);
        Check(!toggle.Checked&&toggle.StateLabel=="Kapalı","Space did not turn helper off");
        Key(Keys.Enter);
        Check(toggle.Checked&&toggle.StateLabel=="Aktif","Enter did not turn helper on");
        Key(Keys.Escape);
        Check(toggle.Checked,"Esc changed helper preference");
        toggle.AccessibilityObject.DoDefaultAction();
        Check(!toggle.Checked&&toggle.AccessibleDescription!.StartsWith("Kapalı"),"Accessible toggle off");
        app.English.PerformClick();
        Check(toggle.StateLabel=="Off"&&toggle.AccessibleDescription!.StartsWith("Off"),"English off text");
        toggle.AccessibilityObject.DoDefaultAction();
        Check(toggle.Checked,"Accessible toggle on");
        app.Turkish.PerformClick();
        Check(app.SelectNextControl(toggle,true,true,true,false)&&app.Search.Focused,"Tab order to search");
        void ClickAt(int x){
            // WinForms rejects mouse-up when another window covers the control.
            // Keep only this isolated test form above other windows for the two clicks.
            var point=toggle.PointToScreen(new(x,toggle.Height/2));
            if(WindowFromPoint(point)!=toggle.Handle){
                app.TopMost=true;Application.DoEvents();Game.DwmFlush();
                Check(WindowFromPoint(point)==toggle.Handle,"Helper test target is occluded");
            }
            var location=(IntPtr)((toggle.Height/2<<16)|x);
            SendMessage(toggle.Handle,0x201,1,location);
            SendMessage(toggle.Handle,0x202,0,location);
            Application.DoEvents();
        }
        ClickAt(toggle.Width-25);
        Check(!toggle.Checked,"Click on helper status did not turn it off");
        ClickAt(28);
        app.TopMost=false;
        Check(toggle.Checked,"Click on helper label did not turn it on");
        Console.WriteLine("PASS helper Tab, Space, Enter, Escape, accessibility and both click targets");
        toggle.Focus();
        var saved=app.data;
        app.Busy=true;Repaint(app);Inspect(app,"helper-loading",true);
        app.Busy=false;app.data=Book.Empty(saved.League);Repaint(app);Inspect(app,"helper-empty",true);
        app.Offline=true;Repaint(app);Inspect(app,"helper-error",true);
        app.Offline=false;app.data=saved;Repaint(app);Inspect(app,"helper-recovered",true);
        Check(toggle.Checked,"Lost helper while refreshing prices");
        app.Close();
        Console.WriteLine($"PASS helper states, {frames} frames and {buttons} controls");
    }
    [STAThread] static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        if(args is ["--planner-window",_]){
            output=Directory.CreateDirectory(args[1]).FullName;
            FarmChecks.PlannerWindow(Folder,(f,name)=>{Repaint(f);Game.DwmFlush();using var img=Actual(f);Save(img,name);});
            return;
        }
        if(args is ["--farm",_]){
            output=Directory.CreateDirectory(args[1]).FullName;
            void RunFarm(object? sender,EventArgs ev){
                Application.Idle-=RunFarm;
                try{FarmChecks.Run(Folder,(f,name)=>{Repaint(f);Game.DwmFlush();using var img=Actual(f);Save(img,name);});}
                finally{Application.ExitThread();}
            }
            Application.Idle+=RunFarm;Application.Run();return;
        }
        if(args is ["--route"]){
            ExpeditionChecks.State();
            FieldChecks.Run();
            ExpeditionChecks.RouteRefinement();
            return;
        }
        if(args is ["--terrain", ..]){
            TerrainChecks.Run(args[1..]);return;
        }
        if(args is ["--field",_,_]){
            using var icon=new Bitmap(args[1]);
            var text=FieldReader.Read(icon);
            Console.WriteLine("Tooltip "+text);
            if(FieldNote.Parse(default,text) is not {Kind:FieldKind.Artifacts,Percent:25,MonsterWeight:0,ChestWeight:0}||!FieldNote.Danger(text).Contains("100"))
                throw new Exception("Artifact or risk misread");
            using(var dim=new Bitmap(icon)){
                for(int y=0;y<dim.Height;y++)
                for(int x=0;x<dim.Width;x++){
                    var c=dim.GetPixel(x,y);
                    if(c.B>c.G+45&&c.B>c.R+35)
                        dim.SetPixel(x,y,Color.FromArgb(c.R/3,c.G/3,c.B/2));
                }
                var note=FieldNote.Parse(default,FieldReader.Read(dim));
                Console.WriteLine("Faint penalty "+note.Text);
                if(note is not {Kind:FieldKind.Artifacts,Percent:25,Risks:BuildRisk.Extra})
                    throw new Exception("Faint penalty lost next to bright reward");
            }
            using var map=new Bitmap(args[2]);
            var panel=new Vision(map).ReadFieldPanel(map);
            Console.WriteLine("Map "+panel);
            if(FieldNote.Parse(default,panel).Kind!=FieldKind.Radius)throw new Exception("Derrick");
            using(var replay=new Bitmap(map.Width,map.Height)){
                using(var g=Graphics.FromImage(replay)){
                    g.Clear(Color.FromArgb(115,90,63));
                    g.DrawImageUnscaled(icon,600,360);
                }
                var field=new Vision(replay).ReadFieldPanel(replay);
                Console.WriteLine("Solo panel "+field);
                if(FieldNote.Parse(default,field) is not {Kind:FieldKind.Artifacts,Percent:25}||!FieldNote.Danger(field).Contains("100"))
                    throw new Exception("Damage confused with Artifact quantity on full screen");
            }
            FieldChecks.Run();
            Console.WriteLine("PASS 25% Artifact vs 100% risk, Oil Derrick, loot, XP, same blast, cave, danger, manual edit and persistence");
            return;
        }
        if(args is ["--scorched",_,_,_,_]){
            output=Directory.CreateDirectory(args[4]).FullName;
            void RunCay(object? sender,EventArgs ev){
                Application.Idle-=RunCay;
                try{Dashboard.TestCay(Folder,args[1],args[2],args[3],(form,name)=>{
                    Repaint(form);Game.DwmFlush();using var img=Actual(form);Save(img,name);
                });}finally{Application.ExitThread();}
            }
            Application.Idle+=RunCay;Application.Run();return;
        }
        if(args is ["--unique-book",_,_,_]){
            output=Directory.CreateDirectory(args[3]).FullName;
            void RunUnique(object? sender,EventArgs ev){
                Application.Idle-=RunUnique;
                try{Dashboard.TestUniqueBook(Folder,args[1],args[2],(form,name)=>{
                    Repaint(form);Game.DwmFlush();using var img=Actual(form);Save(img,name);
                });}finally{Application.ExitThread();}
            }
            Application.Idle+=RunUnique;Application.Run();return;
        }
        if(args is ["--cluster",_,_,_] or ["--cluster",_,_,_,_,_]){
            output=Directory.CreateDirectory(args[3]).FullName;
            void RunCluster(object? sender,EventArgs ev){
                Application.Idle-=RunCluster;
                try{Dashboard.TestCluster(Folder,args[1],File.ReadAllLines(args[2]),(form,name)=>{
                    Repaint(form);Game.DwmFlush();using var img=Actual(form);Save(img,name);
                },args.Length==6?args[4]:null,args.Length==6?args[5]:null);}finally{Application.ExitThread();}
            }
            Application.Idle+=RunCluster;Application.Run();return;
        }
        if(args is ["--desk",_,_,_,_,_,_]){
            output=Directory.CreateDirectory(args[4]).FullName;
            void CaptureDesk(Form form,string name){
                Repaint(form);Game.DwmFlush();
                using var image=Actual(form);Save(image,name);
                if(form is DigOverlay {RouteOnly:true,VisiblePlan:{} plan} overlay){
                    var pixels=Pixels(image);
                    var points=overlay.Trail.Concat(plan.Steps.Select(s=>s.Center)).ToArray();
                    for(int i=0;i<points.Length;i++){
                        var p=Point.Add(points[i],(Size)overlay.ShownOffset);
                        int color=i<overlay.Trail.Count?0x7ebdff:(i==overlay.Trail.Count?Style.Gold:Style.Mint).ToArgb()&0xffffff;
                        int found=0;
                        for(int y=Math.Max(0,p.Y-24);y<=Math.Min(image.Height-1,p.Y+24);y++)
                        for(int x=Math.Max(0,p.X-32);x<=Math.Min(image.Width-1,p.X+32);x++)
                            if((pixels[y*image.Width+x]&0xffffff)==color)found++;
                        Check(found>=12,name+" missing ring "+(i+1));
                    }
                    var map=overlay.AnchorMap!;
                    var read=new Vision(image).ReadCurrent(map,true,map.Remaining);
                    Check(map.OffsetTo(read)==overlay.ShownOffset&&read.Remaining==map.Remaining,name+" hid anchors or counter");
                }
                var all=form.Controls.Cast<Control>().Where(c=>c.Visible).ToArray();
                foreach(var child in all){
                    Check(form.ClientRectangle.Contains(child.Bounds),name+" outside "+child.Name);
                    Check(!all.Any(other=>other!=child&&other is not ExpeditionCanvas&&child is not ExpeditionCanvas&&
                        other.Bounds.IntersectsWith(child.Bounds)),name+" overlap "+child.Name+" "+child.Bounds+" "+string.Join(',',all.Where(c=>c!=child&&child.Bounds.IntersectsWith(c.Bounds)).Select(c=>c.Name)));
                }
            }
            void RunDesk(object? sender,EventArgs args0){
                Application.Idle-=RunDesk;
                try{Dashboard.TestDesk(Folder,File.ReadAllLines(args[1]),args[2],args[3],File.ReadAllLines(args[5]),args[6],CaptureDesk);}
                finally{Application.ExitThread();}
            }
            Application.Idle+=RunDesk;
            Application.Run();
            return;
        }
        if(args is ["--motion",_,_,_,_]){
            output=Directory.CreateDirectory(args[4]).FullName;
            ExpeditionChecks.Motion(Folder,args[1],args[2],args[3],(overlay,name)=>{
                using var frame=Actual(overlay);Save(frame,name);
                if(overlay.VisiblePlan is {} guide){
                    var pixels=Pixels(frame);
                    int[] tints=[Style.Gold.ToArgb()&0xffffff,Style.Mint.ToArgb()&0xffffff];
                    for(int i=0;i<guide.Steps.Length;i++){
                        var p=guide.Steps[i].Center;
                        int count=0;
                        for(int y=p.Y-22;y<=p.Y+22;y++)for(int x=p.X-32;x<=p.X+32;x++)
                            if((pixels[y*frame.Width+x]&0xffffff)==tints[i==0?0:1])count++;
                        Check(count>=15,"Missing painted circle "+(13+i));
                    }
                }
            });
            return;
        }
        if(args is ["--visibility",_,_,_,_,_,_]){
            ExpeditionChecks.Visibility(args[1..]);return;
        }
        if(args is ["--trigger",_,_,_]){
            output=Directory.CreateDirectory(args[3]).FullName;
            ExpeditionChecks.Trigger(args[1],args[2],(overlay,name)=>{
                using var frame=Actual(overlay);Save(frame,name);
                ExpeditionChecks.CheckLush(new Vision(frame).ReadDig(survey:true),name+" overlay",new(671,-12));
            });
            return;
        }
        if(args is ["--overlap",_,_,_,_]){
            output=Directory.CreateDirectory(args[4]).FullName;
            ExpeditionChecks.RedOverlap(args[1],args[2],args[3],(overlay,name)=>{
                using var frame=Actual(overlay);Save(frame,name);
                var painted=new Vision(frame).ReadDig(survey:true);
                if(name=="fresh")ExpeditionChecks.CheckLush(painted,"Red overlap review");
                else Check(painted.Remaining==15&&painted.Of(Landmark.Remnant).Any(m=>DigFrame.Distance(m.P,new(678,621))<3),
                    "Painted overlay hid the counter or R14");
            });
            return;
        }
        if(args is ["--lush",_,_,_]){
            output=Directory.CreateDirectory(args[3]).FullName;
            var clipped=Path.Combine(output,"left-edge.png");
            ExpeditionChecks.Lush(args[1],args[2],clipped,(overlay,name)=>{
                using var frame=Actual(overlay);Save(frame,name);
                ExpeditionChecks.CheckLush(new Vision(frame).ReadDig(survey:true),name+" overlay");
            });
            Dashboard.TestExpedition(Folder,[args[1],args[2],clipped]);
            return;
        }
        if(args is ["--scaled",..]){
            ExpeditionChecks.Scaled(args[1..]);return;
        }
        if(args is ["--helper",_]){
            output=Directory.CreateDirectory(args[1]).FullName;
            HelperViews();return;
        }
        if(args.Length is >=1 and <=3&&args[0]=="--live-dig"){
            if(args.Length==3)output=Directory.CreateDirectory(args[2]).FullName;
            ExpeditionChecks.CheckForeground(args.ElementAtOrDefault(1),
                output==null?null:(overlay,name)=>{using var frame=Actual(overlay);Save(frame,name);});
            return;
        }
        void CheckSiteOverlay(DigOverlay overlay,string label){
            using var drawn=Actual(overlay);Save(drawn,label);
            if(drawn.Height!=1079||overlay.Stage!=DigStage.Route)return;
            using var raw=new Bitmap(args[1]);
            var before=new Vision(raw).ReadDig();
            if(before.NeedsChoice)before=before.SelectSite(before.Triggers()[label.StartsWith('A')?0:1]);
            var after=new Vision(drawn).ReadCurrent(before with{Regular=true},true,before.Remaining);
            Check(before.OffsetTo(after)==Point.Empty&&after.Of(Landmark.Detonator).Length==1&&
                after.Of(Landmark.Remnant).Length==4&&after.Remaining==5,"Overlay obscured the map "+label);
            Console.WriteLine("PASS "+label+" painted frame retained all anchors and counter");
        }
        if(args is ["--sites",_,_,_] or ["--sites",_,_,_,_]){
            output=Directory.CreateDirectory(args[3]).FullName;
            ExpeditionChecks.Sites(args[1],args[2],CheckSiteOverlay);
            Dashboard.TestExpedition(Folder,[args[1],args[2]],siteBook:args.ElementAtOrDefault(4));
            return;
        }
        if(args is ["--regular",_,_]){
            output=Directory.CreateDirectory(args[2]).FullName;
            ExpeditionChecks.Regular(args[1],CheckSiteOverlay);
            Dashboard.TestExpedition(Folder,[args[1]]);
            return;
        }
        if(args is ["--trail",_,_,_,_]){
            output=Directory.CreateDirectory(args[4]).FullName;
            ExpeditionChecks.Trail(File.ReadAllLines(args[1]),File.ReadAllLines(args[2]),args[3],
                (overlay,name)=>{using var frame=Actual(overlay);Save(frame,name);});
            return;
        }
        if(args is ["--timing",_,_]){
            ExpeditionChecks.Timing(File.ReadAllLines(args[1]),args[2]);return;
        }
        if(args is ["--rematch",_,_,_]){
            output=Directory.CreateDirectory(args[3]).FullName;
            ExpeditionChecks.Rematch(File.ReadAllLines(args[1]),args[2],(overlay,name)=>{using var frame=Actual(overlay);Save(frame,name);});
            return;
        }
        ExpeditionChecks.State();
        if(args is ["--auto-books",_,_,_]){
            output=Directory.CreateDirectory(args[3]).FullName;
            Dashboard.TestExpedition(Folder,[..File.ReadAllLines(args[1]),args[2]],(overlay,name)=>{using var frame=Actual(overlay);Save(frame,name);});
            return;
        }
        if(args is ["--pair",_,_]){
            output=Directory.CreateDirectory(args[2]).FullName;
            Dashboard.TestExpedition(Folder,File.ReadAllLines(args[1]),(overlay,name)=>{using var frame=Actual(overlay);Save(frame,name);});
            return;
        }
        if(args is ["--books",_,_]){
            output=Directory.CreateDirectory(args[2]).FullName;
            ExpeditionChecks.Books(args[1],(overlay,name)=>{using var frame=Actual(overlay);Save(frame,name);});
            return;
        }
        if(args is ["--charges",_,_,_,_] or ["--charges",_,_,_,_,_,_]){
            output=Directory.CreateDirectory(args[4]).FullName;
            Dashboard.TestExpedition(Folder,[args[1],args[2],File.ReadLines(args[3]).First(),..args.Skip(5)],(overlay,name)=>{using var frame=Actual(overlay);Save(frame,name);});
            return;
        }
        if(args is ["--atlas",_,_,_]){
            output=Directory.CreateDirectory(args[3]).FullName;
            ExpeditionAtlasChecks.Run(args[1],args[2],(overlay,name)=>{using var frame=Actual(overlay);Save(frame,name);});
            return;
        }
        if(args is ["--dig",_,_] or ["--dig",_,_,"--market"]){
            output=Directory.CreateDirectory(args[2]).FullName;
            ExpeditionChecks.Read(args[1],(overlay,name)=>{using var frame=Actual(overlay);Save(frame,name);},args.Length==4);
            Dashboard.TestExpedition(Folder,File.ReadAllLines(args[1]));
            return;
        }
        RewardChecks.Run();
        ExpeditionChecks.RouteRefinement();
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
        Check(!app.ExpeditionHelp.Checked,"Expedition enabled by default");
        app.ExpeditionHelp.Focus();
        app.ExpeditionHelp.Checked=true;
        app.Fit(96,new(1920,1032));Repaint(app);Inspect(app,"helper",true);
        app.LayoutUI(372);Repaint(app);Inspect(app,"helper-narrow",true);
        var legacyHelper=Path.Combine(Folder,"expedition.txt");
        Check(!File.Exists(legacyHelper),"Enabling a helper persisted the session flag");
        Directory.CreateDirectory(Folder);
        File.WriteAllText(legacyHelper,"1");
        using(var again=new Dashboard(true,new Prices(Folder))){
            Check(!again.ExpeditionHelp.Checked&&!again.UseDesk&&again.ExpeditionHelp.StateLabel=="Kapalı",
                "Legacy helper preference enabled a new session");
            Check(app.ExpeditionHelp.Checked,"Starting a new session changed an existing one");
        }
        Console.WriteLine("PASS helper off after restart despite old saved preference");
        app.ExpeditionHelp.Checked=false;app.LayoutUI();app.League.Focus();
        var custom=new Shortcuts(Keys.F6,Keys.F8,Keys.F10,Keys.Shift|Keys.F10);
        Check(custom.Save(Folder)&&Shortcuts.Load(Folder)==custom,"Key round trip");
        File.WriteAllText(Path.Combine(Folder,"shortcuts.json"),"{\"Scan\":120,\"Clear\":119}");
        var legacy=Shortcuts.Load(Folder);
        Check(legacy.Scan==Keys.F9&&legacy.Clear==Keys.F8&&legacy.Distinct,"Legacy conflict");
        Check(new Shortcuts().Save(Folder),"Restore test defaults");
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
                var sample=new Package("v1.9",58000000,"","",
                    Environment.GetEnvironmentVariable("KISILER_NOTES_EN")??"Improved item recognition\nNew controls",
                    Environment.GetEnvironmentVariable("KISILER_NOTES_TR")??"Eşya tanıma iyileştirildi.\nYeni kontroller eklendi.");
                using(var surface=new Bitmap(400,100))
                using(var graphics=Graphics.FromImage(surface))
                using(var font=Style.Font(14))
                using(var format=new StringFormat{FormatFlags=StringFormatFlags.LineLimit}){
                    graphics.MeasureString(sample.Notes,font,new SizeF(362,92),format,out int fit,out _);
                    Check(fit==sample.Notes.Length,"Release notes clipped");
                }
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
