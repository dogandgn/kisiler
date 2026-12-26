namespace Kisiler;

// A private WinForms window provides real pixels without foreground access to a game.
static class ScreenshotChecks
{
    static void Require(bool ok,string reason)
    {
        if(!ok)throw new InvalidOperationException(reason);
    }
    static void WaitUntil(Func<bool> done)
    {
        long deadline=Environment.TickCount64+6000;
        while(!done()){
            Application.DoEvents();
            Require(Environment.TickCount64<deadline,"Capture timed out");
            Thread.Sleep(10);
        }
    }
    sealed class WindowSource(Form window) : ScreenshotSource
    {
        internal IntPtr Active;
        internal int Reads;
        internal override IntPtr Find()=>window.Visible?window.Handle:0;
        internal override void Activate(IntPtr h)=>Active=h;
        internal override IntPtr Focused()=>Active;
        internal override Bitmap Read(IntPtr h,Rectangle bounds){
            Require(h==Active&&h==window.Handle,"Wrong window");
            if(bounds.Width<500||bounds.Height<300)throw new InvalidOperationException();
            Reads++;
            var b=new Bitmap(bounds.Width,bounds.Height);
            window.DrawToBitmap(b,window.ClientRectangle);
            return b;
        }
    }
    internal static void Run(Dashboard app)
    {
        using var mock=new Form{Text="Test",ClientSize=new(800,480),BackColor=Color.DarkSlateBlue,
            FormBorderStyle=FormBorderStyle.None,Opacity=.01,ShowInTaskbar=false};
        var source=new WindowSource(mock);
        app.Source=source;
        app.Screenshot.PerformClick();
        Require(app.Status==Ui.NoGame && app.Screenshot.Enabled,"Missing game");
        mock.Show();Application.DoEvents();
        void Start(){
            app.Screenshot.PerformClick();
            Require(!app.Screenshot.Enabled,"Duplicate capture not blocked");
            app.Screenshot.PerformClick();
        }
        Start();
        source.Active=0;
        WaitUntil(()=>app.Screenshot.Enabled);
        Require(app.Status==Ui.Cancelled&&source.Reads==0,"Unexpected capture after lost focus");
        mock.ClientSize=new(320,200);
        Start();WaitUntil(()=>app.Screenshot.Enabled);
        Require(app.Status==Ui.CaptureError,"Undersized window accepted");
        mock.ClientSize=new(800,480);
        int previews=0;
        using var watch=new System.Windows.Forms.Timer{Interval=40};
        watch.Tick+=(_,_)=>{
            var preview=Application.OpenForms.OfType<Preview>().FirstOrDefault();
            if(preview==null||!preview.Visible||!preview.IsHandleCreated)return;
            watch.Stop();
            previews++;
            Require(preview.Text.StartsWith("KİŞİLER"),"Preview title");
            preview.Navigate(Keys.Escape);
        };
        watch.Start();
        Start();WaitUntil(()=>app.Screenshot.Enabled);
        Require(source.Reads==1&&previews==1&&app.Status==Ui.EmptyImage,$"Expected one blank preview, got {source.Reads} reads, {previews} previews, "+app.Status.Value);
        mock.Close();app.Status=Ui.Switch;app.Source=new();
        Console.WriteLine("PASS missing game, lost focus, too small, single preview, Escape, retry");
    }
}
