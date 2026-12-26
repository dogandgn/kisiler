using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;

namespace Kisiler;

// The running program is never modified by a downloader. A copy of this build performs
// a second signature check and a same-volume swap after the original process exits.
internal static class UpdateInstall
{
    const string App="KİŞİLER.exe",Legacy="HoverPrice.exe",Helper="Update.exe",Old="previous.bak",Next="next.bin",Zip="download.zip",Manifest="manifest.json";
    // Versions 1.4 and 1.5 replace their EXE in place. Preserve the name of that
    // installation, including its existing Windows shortcuts, on later upgrades.
    internal static bool SupportedName(string? name)=>name is App or Legacy;
    static string Stage(string folder,Guid nonce)=>Path.Combine(folder,".hoverprice-"+nonce.ToString("N"));
    static string Signal(Guid id)=>@"Local\HoverPrice-ready-"+id.ToString("N");
    static string Hash(Stream s)=>Convert.ToHexString(SHA256.HashData(s));
    static string HashFile(string file){using var s=File.OpenRead(file);return Hash(s);}
    static bool Link(string path)=>File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);
    static Process Start(string path,params string[] args)
    {
        var info=new ProcessStartInfo(path){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(path)!};
        foreach(string arg in args)info.ArgumentList.Add(arg);
        if(args[0]=="--apply"){info.CreateNoWindow=true;info.WindowStyle=ProcessWindowStyle.Hidden;}
        return Process.Start(info)??throw new IOException();
    }
    internal static void Extract(string folder,Package p)
    {
        using var input=File.OpenRead(Path.Combine(folder,Zip));
        if(input.Length!=p.Size||Hash(input)!=p.ZipHash)throw new CryptographicException();
        input.Position=0;
        using var archive=new ZipArchive(input,ZipArchiveMode.Read);
        // Never use paths supplied by the ZIP. Only the one self-contained executable is installed.
        var entry=archive.Entries.Single(e=>e.FullName==App);
        if(entry.Length is <=0 or >Updates.Limit)throw new InvalidDataException();
        using var from=entry.Open();
        using var output=new FileStream(Path.Combine(folder,Next),FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None);
        byte[] block=new byte[81920];int n;
        while((n=from.Read(block))>0){
            if(output.Length+n>entry.Length)throw new InvalidDataException();
            output.Write(block,0,n);
        }
        output.Flush(true);output.Position=0;
        if(output.Length!=entry.Length||Hash(output)!=p.ExeHash)throw new CryptographicException();
    }
    internal static async Task Begin(Offer offer,CancellationToken token,IProgress<int> progress,Func<bool> canRestart)
    {
        var current=Environment.ProcessPath!;
        if(!SupportedName(Path.GetFileName(current))||Link(current)||
           !Updates.Newer(offer.Package.Tag,Updates.Current))throw new InvalidOperationException();
        var p=Updates.Verify(offer.Manifest,offer.Package.Tag);
        Guid id=Guid.NewGuid();
        string dir=Stage(Path.GetDirectoryName(current)!,id);
        Directory.CreateDirectory(dir);
        try{
            await File.WriteAllBytesAsync(Path.Combine(dir,Manifest),offer.Manifest,token);
            await Updates.Download(p,Path.Combine(dir,Zip),token,progress);
            await Task.Run(()=>{
                Extract(dir,p);
                File.Delete(Path.Combine(dir,Zip));
                File.Copy(current,Path.Combine(dir,Helper));
            },token);
            token.ThrowIfCancellationRequested();
            if(!canRestart()||Game.Focused()!=0)throw new InvalidOperationException();
            using var helper=Start(Path.Combine(dir,Helper),"--apply",Environment.ProcessId.ToString(),id.ToString("N"),p.Tag,Path.GetFileName(current));
        }catch{Cleanup(dir);throw;}
    }
    static void Cleanup(string dir)
    {
        try{
            if(!Directory.Exists(dir)||Link(dir)||File.Exists(Path.Combine(dir,Old)))return;
            foreach(var name in new[]{Helper,Zip,Next,Manifest})File.Delete(Path.Combine(dir,name));
            Directory.Delete(dir,false);
        }catch{}
    }
    internal static void Ready(string[] args)
    {
        if(args.Length!=2||args[0] is not ("--updated" or "--restored")||!Guid.TryParseExact(args[1],"N",out var id))return;
        try{
            using var ready=EventWaitHandle.OpenExisting(Signal(id));
            ready.Set();
            var dir=Stage(AppContext.BaseDirectory,id);
            _=Task.Run(async ()=>{await Task.Delay(3500);Cleanup(dir);});
        }catch{}
    }
    static bool StartAndConfirm(string target,Guid id,EventWaitHandle ready)
    {
        using var child=Start(target,"--updated",id.ToString("N"));
        for(int i=0;i<150&&!child.HasExited;i++)
            if(ready.WaitOne(200))return !child.HasExited;
        // Only the newly started, unresponsive child can be stopped here.
        if(!child.HasExited){child.Kill();child.WaitForExit(5000);}
        return false;
    }
    static void Retry(Action action){
        for(int retry=0;;retry++){
            try{action();return;}
            catch(Exception e)when(retry<30&&e is IOException or UnauthorizedAccessException){Thread.Sleep(150);}
        }
    }
    internal static int Apply(string[] args)
    {
        if(args.Length!=5||!SupportedName(args[4])||!int.TryParse(args[1],out int parent)||!Guid.TryParseExact(args[2],"N",out var id)||
           !Updates.Newer(args[3],Updates.Current))return 2;
        var self=Environment.ProcessPath!;
        var dir=Path.GetDirectoryName(self)!;
        var root=Path.GetDirectoryName(dir);
        if(root==null||dir!=Stage(root,id)||Path.GetFileName(self)!=Helper||Link(dir))return 2;
        string target=Path.Combine(root,args[4]),next=Path.Combine(dir,Next),backup=Path.Combine(dir,Old);
        bool replaced=false,canRestart=false;
        using var ready=new EventWaitHandle(false,EventResetMode.ManualReset,Signal(id),out bool fresh);
        if(!fresh)return 2;
        try{
            try{using var old=Process.GetProcessById(parent);if(!old.WaitForExit(25000))return 3;}catch(ArgumentException){}
            if(Link(target)||HashFile(target)!=HashFile(self)||File.Exists(backup))return 2;
            canRestart=true;
            var manifest=Path.Combine(dir,Manifest);
            if(new FileInfo(manifest).Length>24000||Link(manifest)||Link(next))throw new InvalidDataException();
            var p=Updates.Verify(File.ReadAllBytes(manifest),args[3]);
            // The game can regain focus when the old window closes. Check focus before
            // handoff, never confuse that normal transition with a verification error.
            if(HashFile(next)!=p.ExeHash)throw new InvalidDataException();
            Retry(()=>File.Replace(next,target,backup));
            replaced=true;
            if(HashFile(target)!=p.ExeHash||!StartAndConfirm(target,id,ready))throw new IOException();
            try{File.Delete(backup);}catch{}
            return 0;
        }catch{
            try{
                if(!canRestart)return 4;
                if(replaced){
                    if(HashFile(backup)!=HashFile(self))return 4;
                    Retry(()=>File.Replace(backup,target,null));
                }
                if(HashFile(target)==HashFile(self)){
                    using var app=Start(target,"--restored",id.ToString("N"));
                    ready.WaitOne(12000);
                }
            }catch{} // Retain previous.bak if restoring is blocked by the filesystem.
            return 1;
        }
    }
}
