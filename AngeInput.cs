using System.Runtime.InteropServices;
namespace Kisiler;

// Per-window input, armed while the Ange view (or its first scan) is active.
// Raw mouse notifications do not suppress input or send anything to the game.
internal static class MouseNotice
{
    [StructLayout(LayoutKind.Sequential)]
    struct Device { public ushort Page,Usage;public uint Flags;public IntPtr Target; }
    [StructLayout(LayoutKind.Sequential)]
    struct Header {public uint Type,Size;public IntPtr Device,Param;}
    [StructLayout(LayoutKind.Sequential)]
    struct Packet {public Header Header; public uint Align;public ushort Buttons,Delta;public uint Other;public int X,Y;public uint Extra;}
    [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(ref Device devices,uint count,uint size);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr handle,uint command,out Packet packet,ref uint size,uint headerSize);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    public static bool Set(IntPtr target)
    {
        Device d=new(){Page=1,Usage=2,Target=target,Flags=target==IntPtr.Zero?1U:0x100U};
        return RegisterRawInputDevices(ref d,1,(uint)Marshal.SizeOf<Device>());
    }
    public static bool Escape()=>GetAsyncKeyState((int)Keys.Escape)<0;
    public static bool Tab()=>GetAsyncKeyState((int)Keys.Tab)<0;
    public static bool DismissKey()=>Escape() ||
        GetAsyncKeyState((int)Keys.Space)<0 || GetAsyncKeyState((int)Keys.I)<0;
    public static bool Shift()=>GetAsyncKeyState((int)Keys.ShiftKey)<0;
    static readonly uint bytes=(uint)Marshal.SizeOf<Packet>(),header=(uint)Marshal.SizeOf<Header>();
    public static ushort Flags(IntPtr handle)
    {
        uint n=bytes;
        return GetRawInputData(handle,0x10000003,out var packet,ref n,header)==bytes
            && packet.Header.Type==0 && packet.Header.Device!=IntPtr.Zero?packet.Buttons:(ushort)0;
    }
}

enum ActionKind { Ignore, Clear, Hide, Refresh }

// Holds only the geometry from the last explicit scan. No screen reads here.
sealed class AngeInput
{
    internal Rectangle Area {get;private set;}
    internal Rectangle Menu {get;private set;}
    public bool Armed=>!Area.IsEmpty;
    bool categoryDown,dragging,middleDown,shiftHeld,shiftScrolled,entered,staticRewards;
    long outsideSince;
    public void Reset(){Area=Menu=Rectangle.Empty;staticRewards=categoryDown=dragging=middleDown=shiftHeld=shiftScrolled=entered=false;outsideSince=0;}
    public void Arm(Rectangle client,IEnumerable<Hit> hits)
    {
        Reset();
        if(hits.Any(h=>h.Recipe||h.Trial)){
            staticRewards=true;
            Area=client;
            return;
        }
        var list=hits.Where(h=>h.Ange).Select(h=>h.Box).ToArray();
        if(list.Length==0)return;
        int left=list.Min(r=>r.Left)+client.Left;
        double scale=list.Select(b=>b.Width).Order().ElementAt(list.Length/2)/216d;
        int S(int v)=>(int)Math.Round(v*scale);
        int center=client.Top+client.Height/2;
        Area=Rectangle.Intersect(client,Rectangle.FromLTRB(left-S(225),Math.Min(center-S(450),list.Min(r=>r.Top)+client.Top-S(40)),
            left+S(705),Math.Max(center+S(450),list.Max(r=>r.Bottom)+client.Top+S(40))));
        Menu=Rectangle.Intersect(Area,Rectangle.FromLTRB(left-S(216),center-S(391),left-S(25),center+S(353)));
    }
    internal bool Outside(Point pt,long now)
    {
        if(!Armed||staticRewards)return false;
        if(Area.Contains(pt)){entered=true;outsideSince=0;return false;}
        if(outsideSince==0)outsideSince=now;
        return now-outsideSince>=(entered?350:3000);
    }
    // One Shift press can authorize at most one read, on release, even for a long scroll.
    public ActionKind Shift(bool down,Point pt)
    {
        if(!Armed||staticRewards||shiftHeld==down)return ActionKind.Ignore;
        shiftHeld=down;
        if(down||!shiftScrolled)return ActionKind.Ignore;
        shiftScrolled=false;
        return Area.Contains(pt)?ActionKind.Refresh:ActionKind.Clear;
    }
    public ActionKind Mouse(ushort flags,Point pt,bool shift=false)
    {
        if(!Armed)return ActionKind.Ignore;
        if(staticRewards)return (flags&0xc15)!=0?ActionKind.Clear:ActionKind.Ignore;
        if((flags&0xc00)!=0)
        {
            categoryDown=dragging=false;
            if(shift&&!middleDown)shiftHeld=shiftScrolled=true;
            return Area.Contains(pt)?ActionKind.Hide:ActionKind.Clear;
        }
        if((flags&0x04)!=0)return ActionKind.Clear;
        if((flags&0x10)!=0){
            middleDown=Area.Contains(pt);shiftScrolled=categoryDown=dragging=false;
            return middleDown?ActionKind.Hide:ActionKind.Clear;
        }
        if((flags&0x20)!=0&&middleDown){
            middleDown=false;
            return Area.Contains(pt)?ActionKind.Refresh:ActionKind.Clear;
        }
        if((flags&1)!=0)
        {
            middleDown=shiftScrolled=false;
            categoryDown=Menu.Contains(pt);
            dragging=Area.Contains(pt)&&pt.Y>Area.Top+Area.Height*.09&&pt.Y<Area.Bottom-Area.Height*.06
                &&pt.X>=Area.Right-Math.Max(20,Area.Width*.05);
            return categoryDown||dragging?ActionKind.Hide:ActionKind.Clear;
        }
        if((flags&2)!=0)
        {
            bool clicked=categoryDown&&Menu.Contains(pt),wasDragging=dragging;
            categoryDown=dragging=false;
            if(clicked||wasDragging&&Area.Contains(pt))return ActionKind.Refresh;
        }
        return ActionKind.Ignore;
    }
}
