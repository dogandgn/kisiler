using System.Text.Json;
namespace HoverPrice;

internal sealed record Shortcuts(Keys Scan=Keys.F7,Keys Clear=Keys.F8)
{
    internal static Shortcuts Current { get; set; }=new();
    internal static string Expand(string s)=>s.Replace("{scan}",Current.ScanName).Replace("{clear}",Current.ClearName);
    internal string ScanName=>Name(Scan);
    internal string ClearName=>Name(Clear);
    internal static bool Valid(Keys keys)
    {
        var code=keys&Keys.KeyCode;
        if((keys&~(Keys.KeyCode|Keys.Control|Keys.Alt|Keys.Shift))!=0)return false;
        if(code is Keys.Escape or Keys.Tab or Keys.F12 or Keys.Space or Keys.I||
           keys==(Keys.Alt|Keys.F4)||keys==(Keys.Control|Keys.Alt|Keys.Delete))return false;
        return code is >=Keys.F1 and <=Keys.F24 or >=Keys.A and <=Keys.Z or >=Keys.D0 and <=Keys.D9 or
            >=Keys.NumPad0 and <=Keys.Divide or Keys.Home or Keys.End or Keys.Insert or Keys.Delete or
            Keys.PageUp or Keys.PageDown or Keys.Pause or Keys.Scroll or Keys.Back or
            >=Keys.Left and <=Keys.Down or >=Keys.OemSemicolon and <=Keys.Oemtilde or
            >=Keys.OemOpenBrackets and <=Keys.OemQuotes;
    }
    internal static string Name(Keys keys)
    {
        var k=keys&Keys.KeyCode;
        string key=k switch{
            >=Keys.D0 and <=Keys.D9=>((int)k-(int)Keys.D0).ToString(),
            >=Keys.NumPad0 and <=Keys.NumPad9=>"Num"+((int)k-(int)Keys.NumPad0),
            Keys.PageUp=>"PgUp",Keys.PageDown=>"PgDn",Keys.Insert=>"Ins",Keys.Delete=>"Del",
            Keys.Back=>"Bksp",Keys.OemSemicolon=>";",Keys.Oemcomma=>",",Keys.OemPeriod=>".",
            Keys.OemMinus=>"-",Keys.Oemplus=>"+",Keys.Oemtilde=>"~",Keys.OemQuestion=>"/",
            Keys.OemOpenBrackets=>"[",Keys.OemCloseBrackets=>"]",Keys.OemQuotes=>"'",Keys.OemPipe=>"\\",
            _=>k.ToString()
        };
        return (keys.HasFlag(Keys.Control)?"Ctrl+":"")+(keys.HasFlag(Keys.Alt)?"Alt+":"")+(keys.HasFlag(Keys.Shift)?"Shift+":"")+key;
    }
    internal static Shortcuts Load(string folder)
    {
        try{
            var s=JsonSerializer.Deserialize<Shortcuts>(File.ReadAllBytes(Path.Combine(folder,"shortcuts.json")));
            if(s!=null&&s.Scan!=s.Clear&&Valid(s.Scan)&&Valid(s.Clear))return s;
        }catch{}
        return new();
    }
    internal bool Save(string folder)
    {
        try{
            Directory.CreateDirectory(folder);
            var file=Path.Combine(folder,"shortcuts.json");
            File.WriteAllBytes(file+".tmp",JsonSerializer.SerializeToUtf8Bytes(this));File.Move(file+".tmp",file,true);
            return true;
        }catch{return false;}
    }
}

sealed partial class UpdateSettings
{
    internal ActionButton ScanKey=null!,ClearKey=null!,ResetKeys=null!;
    ActionButton? listening;
    void SetupShortcuts()
    {
        KeyPreview=true;
        ScanKey=Put(new ActionButton(""),24,181,(W-56)/2,34);
        ClearKey=Put(new ActionButton(""),W/2+4,181,(W-56)/2,34);
        ResetKeys=Put(new ActionButton(""),W-158,128,134,28);
        ScanKey.Click+=(_,_)=>ListenFor(ScanKey);
        ClearKey.Click+=(_,_)=>ListenFor(ClearKey);
        ResetKeys.Click+=(_,_)=>StoreKeys(new());
        foreach(var btn in new[]{ScanKey,ClearKey})
            btn.LostFocus+=(_,_)=>{if(listening==btn)ListenFor(null);};
        Deactivate+=(_,_)=>{if(listening!=null)ListenFor(null);};
    }
    void RefreshKeys()
    {
        Caption(ResetKeys,T("Varsayılanlar","Reset keys"));
        foreach(var btn in new[]{ScanKey,ClearKey}){
            bool scan=btn==ScanKey;
            btn.Primary=listening==btn;
            btn.Text=btn.Primary?T("Tuşa bas…","Press a key…"):scan?Shortcuts.Current.ScanName:Shortcuts.Current.ClearName;
            btn.AccessibleName=(scan?T("Tara","Scan"):T("Temizle","Clear"))+" · "+btn.Text;
            btn.Invalidate();
        }
    }
    void ListenFor(ActionButton? btn)
    {
        listening=btn;
        message=btn==null?default:new("Tuşa bas. Esc ile iptal et.","Press a shortcut. Esc cancels.");
        RefreshKeys();Report(message.Value);
    }
    void StoreKeys(Shortcuts keys)
    {
        if(!keys.Save(folder)){message=new("Kısayol kaydedilemedi.","Could not save shortcut.");}
        else{Shortcuts.Current=keys;message=new("Kısayollar kaydedildi.","Shortcuts saved.");}
        listening=null;RefreshKeys();Report(message.Value);
    }
    internal bool CaptureKey(Keys data)
    {
        if(listening==null)return false;
        Keys code=data&Keys.KeyCode;
        if(code is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin)return true;
        if(code==Keys.Escape){ListenFor(null);return true;}
        var next=listening==ScanKey?Shortcuts.Current with{Scan=data}:Shortcuts.Current with{Clear=data};
        if(!Shortcuts.Valid(data))message=new("Bu tuş kullanılamaz. Başka bir tuş seç.","Reserved key. Choose another shortcut.");
        else if(next.Scan==next.Clear)message=new("Bu tuş diğer işleme atanmış.","That shortcut is assigned to the other action.");
        else if(!Game.Register(Handle,0x3801,data))message=new("Bu kısayol kullanımda. Başka bir tuş seç.","Shortcut in use. Try another one.");
        else{
            Game.UnregisterHotKey(Handle,0x3801);
            StoreKeys(next);return true;
        }
        Report(message.Value);return true;
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData)=>CaptureKey(keyData)||base.ProcessCmdKey(ref msg,keyData);
    protected override void OnKeyDown(KeyEventArgs e){
        if(CaptureKey(e.KeyData)){e.SuppressKeyPress=true;return;}
        base.OnKeyDown(e);
    }
}
