using System.Runtime.InteropServices;
using System.Text;

namespace Kisiler;

internal static class Game
{
    internal const string Title="Path of Exile 2";
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string? className,string title);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int command);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder title,int length);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Rectangle rect);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Point point);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("dwmapi.dll")] internal static extern int DwmFlush();
    internal const int ScanId=0x1201,ClearId=0x1202;
    internal static bool Register(IntPtr h,Keys key)=>Register(h,(int)key,key);
    internal static bool Register(IntPtr h,int id,Keys keys){
        uint mask=0x4000;
        if(keys.HasFlag(Keys.Alt))mask|=1;
        if(keys.HasFlag(Keys.Control))mask|=2;
        if(keys.HasFlag(Keys.Shift))mask|=4;
        return RegisterHotKey(h,id,mask,(uint)(keys&Keys.KeyCode));
    }
    internal static IntPtr Focused()
    {
        var h=GetForegroundWindow(); if(h==IntPtr.Zero)return IntPtr.Zero;
        var title=new StringBuilder(128);
        GetWindowText(h,title,title.Capacity);
        return title.ToString().Trim().Equals(Title,StringComparison.OrdinalIgnoreCase)?h:IntPtr.Zero;
    }
    internal static IntPtr FindVisible()
    {
        var h=FindWindow(null,Title);
        return h!=0&&IsWindowVisible(h)?h:0;
    }
    internal static void BringForward(IntPtr h)
    {
        if(IsIconic(h))ShowWindowAsync(h,9); // SW_RESTORE
        SetForegroundWindow(h);
    }
    internal static Rectangle Bounds(IntPtr h)
    {
        Point origin=Point.Empty;
        if(!GetClientRect(h,out Rectangle box)||!ClientToScreen(h,ref origin))return Rectangle.Empty;
        return new(origin,box.Size);
    }
    // One frame for an explicit capture button, shortcut or bound gesture.
    internal static Bitmap CaptureOnce(IntPtr h,Rectangle box)
    {
        if(box.Width<500||box.Height<300||box.Width>10000||box.Height>5000||box.Width*(long)box.Height>40000000)throw new InvalidOperationException();
        var bitmap=new Bitmap(box.Width,box.Height);
        try
        {
            using var g=Graphics.FromImage(bitmap);
            if(h==0 || Focused()!=h || Bounds(h)!=box)throw new InvalidOperationException();
            g.CopyFromScreen(box.Location,Point.Empty,box.Size,CopyPixelOperation.SourceCopy);
            if(Focused()!=h || Bounds(h)!=box)throw new InvalidOperationException();
            return bitmap;
        }
        catch{bitmap.Dispose();throw;}
    }
}

// The preview tests supply an isolated window, without touching the user's desktop.
internal class ScreenshotSource
{
    internal virtual bool DismissRequested()=>MouseNotice.DismissKey();
    internal virtual bool TabDown()=>MouseNotice.Tab();
    internal virtual Point Pointer()=>Cursor.Position;
    internal virtual IntPtr Find()=>Game.FindVisible();
    internal virtual void Activate(IntPtr h)=>Game.BringForward(h);
    internal virtual IntPtr Focused()=>Game.Focused();
    internal virtual Bitmap Read(IntPtr h,Rectangle bounds)=>Game.CaptureOnce(h,bounds);
    // The route needs frequent translation updates, not frequent full-screen scans.
    internal virtual Bitmap ReadRegion(IntPtr h,Rectangle bounds,Rectangle region)
    {
        if(h==0||Focused()!=h||Game.Bounds(h)!=bounds||!new Rectangle(Point.Empty,bounds.Size).Contains(region))
            throw new InvalidOperationException();
        var bitmap=new Bitmap(region.Width,region.Height);
        try{
            using var g=Graphics.FromImage(bitmap);
            g.CopyFromScreen(Point.Add(bounds.Location,(Size)region.Location),Point.Empty,region.Size,CopyPixelOperation.SourceCopy);
            if(Focused()!=h||Game.Bounds(h)!=bounds)throw new InvalidOperationException();
            return bitmap;
        }catch{bitmap.Dispose();throw;}
    }
}

sealed class OverlaySession
{
    internal Hit[] Slots {get;private set;}=[];
    internal Rectangle Bounds {get;private set;}
    internal IntPtr Window {get;private set;}
    public void Clear(){Window=IntPtr.Zero;Bounds=Rectangle.Empty;Slots=[];}
    public void Commit(IntPtr h,Rectangle bounds,Hit[] hits){Window=h;Bounds=bounds;Slots=hits;}
    public Hit? Find(Point screen)
    {
        var p=new Point(screen.X-Bounds.X,screen.Y-Bounds.Y);
        foreach(var hit in Slots)if(hit.Box.Contains(p))return hit;
        return null;
    }
    public static Point Place(Rectangle clip,Point cursor,Size size,int gap)
    {
        int x=cursor.X+gap,y=cursor.Y+gap;
        if(x+size.Width>clip.Right)x=cursor.X-size.Width-gap;
        if(y+size.Height>clip.Bottom)y=cursor.Y-size.Height-gap;
        return new(Math.Clamp(x,clip.Left,Math.Max(clip.Left,clip.Right-size.Width)),Math.Clamp(y,clip.Top,Math.Max(clip.Top,clip.Bottom-size.Height)));
    }
}
