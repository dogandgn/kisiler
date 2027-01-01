using System.Drawing.Drawing2D;
using static Kisiler.Style;

namespace Kisiler;

sealed partial class ExpeditionWindow:Form
{
    readonly Dashboard app;
    internal Book Economy=>app.data;
    internal bool IsExcluded(int id)=>N.Skip.Contains(id);
    Expedition E=>app.dig;
    DeskNotes N=>app.Notes;
    bool Review=>app.Reviewing;
    int Id=>app.SelectedStone;
    DigReading? Selected=>!Review?E.Readings.GetValueOrDefault(Id):null;
    DigReading? PreviewBook=>detail&&!Review?E.PendingBook:null;
    DigReading? DisplayedBook=>PreviewBook??Selected;
    int? DisplayedRow=>PreviewBook is {} preview?preview.ClickedRow:Decision?.Row??Selected?.Pick.Row;
    DigDecision? Decision=>!Review?E.Plan?.Decisions.FirstOrDefault(d=>d.Id==Id):null;
    static string L(string tr,string en)=>Ui.English?en:tr;
    static string Money(double? value)=>value==null?"—":Book.Num(value.Value)+" C";
    static string RecipeLabel(DigReading book,DigDecision? decision)
    {
        var pick=book.Options.FirstOrDefault(p=>p.Row==decision?.Row)??book.Pick;
        return decision?.Supplies is string rune?rune+" · "+pick.Name:pick.Name;
    }
    internal bool ReturnAfterCapture;
    protected override bool ShowWithoutActivation=>true;
    internal readonly Dictionary<string,Button> controlsByName=[];
    readonly ToolTip hints=new(){InitialDelay=220,ReshowDelay=120,AutoPopDelay=7000};
    static readonly Color ground=C("121516"),rail=C("1c2021"),edge=C("393d3c"),muted=C("aeb7b4"),
        pale=C("f3eada"),blue=C("86c5ff"),coral=C("ff9880"),jade=C("8be1bf");
    float unit=1;
    int U(int x)=>(int)Math.Round(x*unit);
    int W,H,split;
    bool compact,missing,detail,updating;
    Rectangle fullSize;
    DigFrame? seen;
    int lastId;
    sealed class DeskButton:Button
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            if(Enabled){base.OnPaint(e);return;}
            var g=e.Graphics;
            g.Clear(C("202425"));
            using var outline=new Pen(C("383d3d"));
            g.DrawRectangle(outline,0,0,Width-1,Height-1);
            TextRenderer.DrawText(g,Text,Font,ClientRectangle,C("939e9a"),TextFormatFlags.HorizontalCenter|
                TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
        }
    }
    internal readonly ListBox rows=new(){DrawMode=DrawMode.OwnerDrawFixed,IntegralHeight=false,BorderStyle=BorderStyle.None,
        BackColor=rail,ForeColor=pale,TabIndex=20};
    readonly List<int> rowIds=[];
    internal readonly ExpeditionCanvas canvas;
    internal readonly ContextMenuStrip layers=new();
    bool lastEnglish=Ui.English;
    internal ExpeditionWindow(Dashboard owner)
    {
        app=owner;
        using var ico=Vision.Resource("price.ico");Icon=new Icon(ico);
        AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
        BackColor=ground;ForeColor=Ink;DoubleBuffered=true;KeyPreview=true;
        var areas=Screen.AllScreens;
        var main=Screen.FromControl(owner);
        var area=(areas.FirstOrDefault(s=>s.DeviceName!=main.DeviceName)??main).WorkingArea;
        int w=Math.Min(area.Width-20,1220),h=Math.Min(area.Height-22,825);
        Bounds=new(area.Left+(area.Width-w)/2,area.Top+(area.Height-h)/2,w,h);
        MinimumSize=new(690,486);
        canvas=new ExpeditionCanvas(this,owner){TabIndex=5};
        Controls.AddRange([canvas,rows]);
        void Bind(string name,Action act){
            var b=new DeskButton{Name=name,FlatStyle=FlatStyle.Flat,UseVisualStyleBackColor=false,TabIndex=controlsByName.Count+6,
                TextAlign=ContentAlignment.MiddleCenter,Cursor=Cursors.Hand,AutoEllipsis=true,Margin=Padding.Empty};
            b.FlatAppearance.MouseOverBackColor=C("40504b");b.FlatAppearance.MouseDownBackColor=C("554931");
            b.Click+=(_,_)=>act();Controls.Add(b);controlsByName[name]=b;
        }
        Bind("guide",ShowGuide);
        Bind("atlas",()=>OpenTool(new AtlasDialog(this,app)));
        Bind("farm",()=>OpenTool(new FarmSettings(this,app)));
        Bind("compare",async ()=>{
            if(E.Plan is not {} plan||Review||app.Planning)return;
            await app.PrepareComparison();
            if(IsDisposed||!Visible||Review||app.Planning||!ReferenceEquals(E.Plan,plan))return;
            OpenTool(new RouteComparison(this,E,plan,N.Alternative),f=>{
                if(f.DialogResult==DialogResult.OK&&ReferenceEquals(N.Alternative,f.Alternative)&&
                    ReferenceEquals(E.Plan,f.Selected))controlsByName["alternative"].PerformClick();
            });
        });
        Bind("pin",()=>{TopMost=!TopMost;Sync();});
        Bind("compact",ToggleCompact);
        Bind("new",()=>{if(app.Board==null||Ask(L("Kayıtlı iki bölge de temizlenecek. Yeni haritaya geçilsin mi?","Clear saved areas and start over?")))app.NewBoard();});
        Bind("a",()=>app.SwitchSite(0));Bind("b",()=>app.SwitchSite(1));
        Bind("layers",LayerMenu);
        Bind("marks",ToggleTargets);
        Bind("effect",()=>EditField(Picked?.P??(Id>0?app.BoardStones[Id-1].P:(Point?)null)));
        Bind("fit",()=>canvas.FitMap());Bind("plus",()=>canvas.Zoom(1.22));Bind("minus",()=>canvas.Zoom(1/1.22));
        Bind("back",()=>SelectStone(0));
        Bind("prev",()=>SelectStone(Id<=1?app.BoardStones.Length:Id-1));
        Bind("next",()=>SelectStone(Id>=app.BoardStones.Length?1:Id+1));
        Bind("filter",()=>{missing=!missing;Sync();});
        Bind("photo",()=>Photo(false));
        Bind("pending",()=>Photo(true));
        Bind("discard",()=>{E.ForgetBook();N.Waiting=null;app.MoveFrom=0;app.DeskStatus("");app.SaveDesk();});
        Bind("assign",()=>ApplyBook());
        Bind("move",()=>{app.MoveFrom=Id;SelectStone(0);app.DeskStatus(L("Yeni konumu seç.","Select the destination."));});
        Bind("include",()=>RuleFor(true));Bind("skip",()=>RuleFor(false));
        Bind("recommended",()=>{
            if(Selected!=null){Selected.ClickedRow=null;E.Plan=null;app.DeskChanged();}
        });
        Bind("accept",app.ApproveDesk);Bind("cancel",app.CancelDesk);
        Bind("plan",app.PlanDesk);
        Bind("watch",app.ToggleMonitoring);
        Bind("project",app.ToggleDeskRoute);
        Bind("alternative",()=>{
            if(N.Alternative==null)return;
            (E.Plan,N.Alternative)=(N.Alternative,E.Plan);N.More=!N.More;N.Undo=null;N.Edited=false;
            app.DeskStatus(L("Rota değiştirildi.","Route switched."));app.SaveDesk();
        });
        Bind("undo",()=>{if(N.Undo!=null){var old=N.Undo;app.EditDesk(old);N.Undo=null;Sync();}});
        canvas.SendToBack();
        rows.DrawItem+=PaintRow;
        rows.MouseClick+=(_,ev)=>{if(rows.IndexFromPoint(ev.Location)>=0)OpenRow();};
        rows.KeyDown+=(_,ev)=>{if(ev.KeyCode==Keys.Enter){OpenRow();ev.SuppressKeyPress=true;}};
        rows.SelectedIndexChanged+=(_,_)=>{
            if(updating||rows.SelectedIndex<0||detail)return;
            if(Targets)FocusTarget(MapItems[rows.SelectedIndex]);else canvas.Highlight(rowIds[rows.SelectedIndex]);
        };
        rows.Leave+=(_,_)=>canvas.Highlight(0);
        Resize+=(_,_)=>{if(!IsDisposed&&WindowState!=FormWindowState.Minimized)Sync();};
        FormClosing+=(_,ev)=>{if(ev.CloseReason==CloseReason.UserClosing){ev.Cancel=true;ReturnAfterCapture=false;Hide();}};
        VisibleChanged+=(_,_)=>{if(!Visible)Guide?.Close();};
        Disposed+=(_,_)=>{hints.Dispose();layers.Dispose();foreach(var b in controlsByName.Values)(b.Tag as Font)?.Dispose();};
        Sync();
    }
    internal ExpeditionGuide? Guide {get;private set;}
    void ShowGuide()
    {
        if(Guide is {} open){open.RefreshGuide();open.Activate();return;}
        var form=new ExpeditionGuide(this);
        Guide=form;
        form.FormClosed+=(_,_)=>Guide=null;
        form.Show(this);
    }
    int guideX;
    bool Ask(string message)=>MessageBox.Show(this,message,Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,
        MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    // ShowDialog disables every top-level window on the UI thread, including
    // the unrelated dashboard. Only this planner owns the in-progress edit.
    internal Form? ActiveTool {get;private set;}
    void OpenTool<T>(T tool,Action<T>? onClosed=null) where T:Form
    {
        if(ActiveTool is {} existing){
            tool.Dispose();existing.Activate();return;
        }
        var work=Screen.FromControl(this).WorkingArea;
        int x=Left+(Width-tool.Width)/2,y=Top+(Height-tool.Height)/2;
        tool.StartPosition=FormStartPosition.Manual;
        tool.Location=new(Math.Clamp(x,work.Left,Math.Max(work.Left,work.Right-tool.Width)),
            Math.Clamp(y,work.Top,Math.Max(work.Top,work.Bottom-tool.Height)));
        // Switching the league, helper or display mode would replace the
        // session under the editor. Search, tray and Play remain independent.
        Control[] locked=[this,app.League,app.ExpeditionHelp,app.DeskSwitch];
        var restore=locked.Where(c=>c.Enabled).ToArray();
        void Release(){
            if(!ReferenceEquals(ActiveTool,tool))return;
            ActiveTool=null;
            foreach(var c in restore)
                if(!c.IsDisposed&&!c.Disposing)c.Enabled=true;
        }
        ActiveTool=tool;
        tool.FormClosed+=(_,ev)=>{
            Release();
            if(!IsDisposed&&!Disposing&&!app.IsDisposed&&!app.Disposing&&
                ev.CloseReason==CloseReason.UserClosing)onClosed?.Invoke(tool);
        };
        tool.Disposed+=(_,_)=>Release();
        try{
            foreach(var c in restore)c.Enabled=false;
            tool.Show(this);
        }catch{
            Release();tool.Dispose();throw;
        }
    }
    void ToggleCompact()
    {
        compact=!compact;
        if(compact){
            fullSize=Bounds;WindowState=FormWindowState.Normal;MinimumSize=new(380,330);Size=new(510,456);
        }else{MinimumSize=new(690,486);Bounds=fullSize;}
        Sync();
    }
    void LayerMenu()
    {
        foreach(var old in layers.Items.Cast<ToolStripItem>().ToArray())old.Dispose();
        layers.Items.Clear();
        void Item(string title,bool on,Action act){
            var item=new ToolStripMenuItem(title){Checked=on};
            item.Click+=(_,_)=>{act();canvas.Invalidate();};layers.Items.Add(item);
        }
        Item(L("Orijinal görünüm","Original image"),canvas.Original,()=>canvas.Original=!canvas.Original);
        Item(L("Zemin görüntüsü","Terrain image"),canvas.Texture,()=>{canvas.Original=false;canvas.Texture=!canvas.Texture;});
        Item(L("Ödüller","Rewards"),canvas.Loot,()=>canvas.Loot=!canvas.Loot);
        Item(L("Özel mekanikler","Special mechanics"),canvas.Special,()=>canvas.Special=!canvas.Special);
        Item(L("Yeraltı girişleri","Cave entrances"),canvas.Entrances,()=>canvas.Entrances=!canvas.Entrances);
        Item(L("Rota ve halkalar","Route and rings"),canvas.Route,()=>canvas.Route=!canvas.Route);
        Item(L("Yerleştirme izi","Placed charges"),canvas.Trail,()=>canvas.Trail=!canvas.Trail);
        var b=controlsByName["layers"];layers.Show(b,new Point(0,b.Height));
    }
    void Photo(bool waiting)
    {
        var shot=waiting?N.Waiting:N.Images.GetValueOrDefault(Id);
        if(shot==null)return;
        var image=shot.TryDecode();
        if(image==null){app.DeskStatus(L("Görüntü okunamadı. Kitabı tekrar tara.","Unreadable image. Rescan the book."));return;}
        var form=new Form{Text=waiting?L("Bekleyen kitap","Pending book"):"R"+Id,StartPosition=FormStartPosition.CenterParent,
            ClientSize=new(Math.Clamp(image.Width+24,420,940),Math.Clamp(image.Height+36,190,675)),BackColor=ground,
            BackgroundImage=image,BackgroundImageLayout=ImageLayout.Zoom,KeyPreview=true,ShowInTaskbar=false};
        form.KeyDown+=(_,ev)=>{if(ev.KeyCode==Keys.Escape)form.Close();};
        form.Disposed+=(_,_)=>image.Dispose();
        OpenTool(form);
    }
    void RuleFor(bool include)
    {
        var set=include?N.Include:N.Skip;
        (include?N.Skip:N.Include).Remove(Id);
        if(!set.Remove(Id))set.Add(Id);
        E.Plan=null;app.DeskChanged();
    }
    internal void SelectStone(int id)
    {
        if(id<0||id>app.BoardStones.Length)return;
        Targets=false;Picked=null;
        app.SelectedStone=id;detail=id!=0;missing=false;canvas.Highlight(0);Sync();
        if(id!=0){
            canvas.EnsureVisible(app.BoardStones[id-1].P);
            if(Review)rows.SelectedIndex=rowIds.IndexOf(id);
        }
    }
    void ApplyBook(bool pointed=false)
    {
        int id=Id;
        if(!Pending||id<=0||ActiveTool!=null)return;
        var next=E.PendingBook;
        // A named Update button or the advertised confirm shortcut already
        // identifies the saved stone. Redirects and pointer-only edits need a check.
        if(Selected is {PlacedRow:null} old&&next!=null&&(pointed||next.Id!=id)){
            if(!Ask(L($"R{id} kaydı yeni kitapla değiştirilsin mi?",$"Replace R{id} with the new book?"))||
                Id!=id||!ReferenceEquals(next,E.PendingBook)||!ReferenceEquals(old,Selected))return;
        }
        app.AssignDesk(id);
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern nint WindowFromPoint(Point point);
    internal bool PointBook(Point screen,bool fromGame=false)
    {
        if(!Visible||Review||E.PendingBook==null||ActiveTool!=null)return false;
        // A hidden planner behind the game may share the TAB coordinates.
        if(fromGame?WindowFromPoint(screen)!=canvas.Handle:GetChildAtPoint(PointToClient(screen))!=canvas)return false;
        int id=canvas.At(canvas.PointToClient(screen));
        if(id==0)return false;
        SelectStone(id);
        ApplyBook(pointed:true);
        return true;
    }
    void OpenRow()
    {
        if(rows.SelectedIndex<0||rows.SelectedIndex>=rowIds.Count)return;
        int id=rowIds[rows.SelectedIndex];
        if(Targets){FocusTarget(MapItems[id]);return;}
        if(!detail){SelectStone(id);return;}
        if(PreviewBook is {} waiting){
            waiting.ClickedRow=id;app.SaveDesk();Sync();return;
        }
        if(Selected is {} book&&book.PlacedRow==null&&!app.Planning){
            book.ClickedRow=id;E.Plan=null;app.DeskChanged();
        }
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key)
    {
        if(key==Keys.F1&&GuideShortcut){ShowGuide();return true;}
        if(key==Keys.Escape){
            if(ChoosingPoint){ChoosingPoint=false;app.DeskStatus("");}
            else if(Targets)ToggleTargets();
            else if(detail)SelectStone(0);
            else if(Review)app.CancelDesk();
            else Hide();
            return true;
        }
        if(key==Shortcuts.Current.Confirm&&Review){app.ApproveDesk();return true;}
        if(!Review&&E.PendingBook!=null){
            if(key==Shortcuts.Current.Scan&&PointBook(Cursor.Position))return true;
            if(key==Shortcuts.Current.Confirm&&Id>0){ApplyBook();return true;}
        }
        if(key==(Keys.Control|Keys.G)&&!compact){controlsByName["farm"].PerformClick();return true;}
        if(key==(Keys.Control|Keys.A)){controlsByName["atlas"].PerformClick();return true;}
        if(key==(Keys.Control|Keys.D)&&controlsByName["compare"].Visible){controlsByName["compare"].PerformClick();return true;}
        if(key==Keys.Home){canvas.FitMap();return true;}
        if(key==Keys.Enter&&canvas.Focused&&canvas.OpenFocused())return true;
        if(key==Shortcuts.Current.Clear){Hide();return true;}
        if(key==Keys.M&&controlsByName["marks"].Visible){ToggleTargets();return true;}
        if(key==(Keys.Control|Keys.Z)&&controlsByName["undo"].Visible){controlsByName["undo"].PerformClick();return true;}
        return base.ProcessCmdKey(ref msg,key);
    }
    static bool GuideShortcut=>Shortcuts.Current is {Scan:not Keys.F1,Clear:not Keys.F1,Map:not Keys.F1,Confirm:not Keys.F1};
    internal void ReleaseImages()=>canvas.Reset();
    bool Pending=>!Review&&(E.PendingBook!=null||app.MoveFrom>0);
    int listY,listEnd;
    internal void Sync()
    {
        if(updating||IsDisposed||ClientSize.Width<100||ClientSize.Height<100)return;
        updating=true;
        try{
            Text="KİŞİLER   ·   Expedition Help   /   "+Updates.DisplayVersion;
            if(lastEnglish!=Ui.English){
                lastEnglish=Ui.English;
                app.DeskMessage=Review?L("Taşları ve başlangıcı kontrol et.","Check the stones and the start."):
                    E.Plan==null?"":L("Oyunda yeşil alanı kontrol et.","Check the green area in game.");
            }
            bool changed=!ReferenceEquals(seen,app.Board)||lastId!=Id;
            if(!ReferenceEquals(seen,app.Board)){seen=app.Board;detail=false;missing=false;lastId=0;Targets=ChoosingPoint=false;Picked=null;}
            if(Id>0||Pending){Targets=false;Picked=null;}
            MapItems=seen==null?[]:(Review?seen.Marks:E.RouteMarks).Where(m=>MapSymbols.Order.Contains(m.Kind))
                .Concat(Review?[]:E.Fields.Where(f=>!f.Confirmed.HasValue).Select(f=>f.Pin))
                .OrderBy(m=>Array.IndexOf(MapSymbols.Order,m.Kind)).ThenBy(m=>m.Y).ThenBy(m=>m.X).ToArray();
            if(!MapItems.Contains(Picked))Picked=null;
            if(MapItems.Length==0)Targets=false;
            if(lastId!=Id){lastId=Id;detail=Id>0&&!Review;}
            if(Id==0||Id>app.BoardStones.Length||Review)detail=false;
            unit=Math.Min(DeviceDpi/96f,Math.Min(ClientSize.Width/(compact?365f:760f),ClientSize.Height/(compact?280f:558f)));
            W=(int)(ClientSize.Width/unit);H=(int)(ClientSize.Height/unit);
            split=compact?W:W-Math.Clamp(W/3,320,372);
            HashSet<string> live=[];
            bool empty=app.Board==null;
            void ButtonAt(string key,string title,int x,int y,int w,int h=30,bool hot=false,bool enabled=true){
                var b=controlsByName[key];live.Add(key);
                b.Text=b.AccessibleName=title;b.Enabled=enabled;
                b.SetBounds(U(x),U(y),U(w),U(h));
                var prior=b.Tag as Font;
                float size=Math.Max(10,unit*12.5f);
                if(prior==null||Math.Abs(prior.Size-size)>.01f){
                    var next=Style.Font(size,true);
                    b.Font=next;b.Tag=next;prior?.Dispose();
                }
                b.BackColor=hot?C("254940"):C("262b2b");b.ForeColor=hot?jade:pale;
                b.FlatAppearance.BorderColor=hot?C("538e79"):C("494d49");b.Visible=true;
            }
            int top=compact?48:80;
            if(!compact){
                ButtonAt("new",L("Yeni harita","New map"),W-326,20,107);
                ButtonAt("watch",app.MonitorCharges?L("Takip açık","Tracking on"):L("Takip kapalı","Tracking off"),W-212,20,97,30,app.MonitorCharges);
            }
            int rightEdge=W-(app.CanSwitch?410:326);
            int groupWidth=W<905?185:270;
            int atlasX=compact?W-(app.CanSwitch?256:175):rightEdge-groupWidth;
            int guideWidth=compact?32:atlasX>=368?142:atlasX>=215?77:33;
            guideX=atlasX-guideWidth-7;
            string guideTitle=L("Nasıl kullanılır?","How to use");
            ButtonAt("guide",guideWidth>=140?guideTitle:guideWidth>=70?L("Rehber","Guide"):"?",guideX,compact?9:20,guideWidth);
            controlsByName["guide"].AccessibleName=guideTitle;
            controlsByName["guide"].ForeColor=Gold;
            Guide?.RefreshGuide();
            string atlasTitle=compact?"Atlas":W<905?"Passives":"Exp passives · "+app.Profile.Points;
            ButtonAt("atlas",atlasTitle,atlasX,compact?9:20,compact?60:W<905?103:141,30,true,!app.Planning&&!Review);
            if(!compact)ButtonAt("farm",W<905?"Farm":FarmProfile.Title(app.Profile.Mode)+"  ▾",
                rightEdge-(W<905?75:122),20,W<905?68:115,30,false,!app.Planning&&!Review);
            ButtonAt("pin",TopMost?L("Sabit","Pinned"):L("Sabitle","Pin"),W-108,compact?9:20,66,30,TopMost);
            ButtonAt("compact",compact?"↗":"↙",W-37,compact?9:20,29);
            void Hint(string key,string help){
                controlsByName[key].AccessibleDescription=help;
                hints.SetToolTip(controlsByName[key],help);
            }
            Hint("atlas","Choose Expedition passives   Ctrl+A");
            Hint("guide",guideTitle+(GuideShortcut?"   F1":""));
            Hint("farm",L("Farm hedefi ve alan ayarları   Ctrl+G","Farming goal and area settings   Ctrl+G"));
            Hint("compare",L("Rota, güvenlik payı ve taş önerileri   Ctrl+D","Route, margins and stone advice   Ctrl+D"));
            Hint("compact",L("Kompakt / tam görünüm","Compact / full view"));
            Hint("pin",L("Pencereyi üstte tut","Keep this window on top"));
            Hint("marks",L("Ödüller, mekanikler ve girişler  ·  M","Rewards, mechanics and entrances  ·  M"));
            Hint("effect",L("Etki için haritaya sağ tıkla veya seçili noktayı düzenle.","Right-click the map to add an effect or edit the selected point."));
            Hint("watch",L("TAB görünürken yerleştirilen patlayıcıları doğrula","Track placed charges while TAB is visible"));
            Hint("project",L("Oyuna dönüp TAB’ı aç. Yalnızca rota ve yerleştirme izi görünür.","Return to the game and open TAB to see the route and placed charges only."));
            Hint("recommended",L("Bu taşın satır seçimini otomatik yap","Let the planner choose this recipe"));
            Hint("plan",L("Tüm kitaplar kaydedilince rotayı hesapla","Plan after recording every book"));
            Hint("undo",L("Son sürüklemeyi geri al  Ctrl+Z","Undo the last drag  Ctrl+Z"));
            if(app.CanSwitch){
                int left=compact?W-188:W-410;
                ButtonAt("a","A",left,compact?9:20,34,30,app.Board?.Site?.Selected==0);
                ButtonAt("b","B",left+38,compact?9:20,34,30,app.Board?.Site?.Selected==1);
            }
            int cy=top, mapBottom=H-(compact?39:95);
            canvas.SetBounds(U(12),U(cy),U(split-24),U(mapBottom-cy));
            canvas.UpdateMap(app.BackgroundMap,unit);
            if(!empty){
                ButtonAt("layers",L("Katmanlar","Layers"),24,cy+12,88);
                if(!Pending&&MapItems.Length>0){
                    string title=Targets?L("Taşlar","Stones"):L("İşaretler","Markers");
                    bool fitEffect=!Review&&split is >=440 and <510;
                    if(split>=410&&!fitEffect)title+=" · "+(Targets?app.BoardStones.Length:MapItems.Length);
                    ButtonAt("marks",title,118,cy+12,fitEffect?85:Math.Min(115,split-294),30,Targets);
                }
                if(!Review&&!Pending&&split>=440){
                    bool ready=E.PendingField!="";
                    int xEffect=split>=510?240:206;
                    ButtonAt("effect",ready&&split>=510?L("Etki hazır","Effect ready"):(split<510?L("Etki","Effect"):L("+ Etki","+ Effect")),xEffect,cy+12,split>=510?88:62,30,ready,!app.Planning);
                }
                ButtonAt("minus","−",split-169,cy+12,32);
                ButtonAt("fit",L("Sığdır","Fit"),split-133,cy+12,70);
                ButtonAt("plus","+",split-59,cy+12,33);
            }
            int was=changed?0:rows.TopIndex;
            rows.BeginUpdate();rows.Items.Clear();rowIds.Clear();
            int x=split+13,w=W-x-16;
            if(app.HasDeskRoute)
                ButtonAt("project",N.ShowOnMap?L("Haritada gizle","Hide on map"):L("Haritada göster","Show on map"),
                    split-151,compact?H-33:H-91,138,28,N.ShowOnMap);
            if(!compact){
                if(Review){
                    ButtonAt("cancel",L("Vazgeç","Cancel"),x,H-84,88,38);
                    ButtonAt("accept",L("Haritayı onayla","Confirm map"),x+96,H-84,w-96,38,true,E.Draft!=null);
                }else if(!empty){
                    ButtonAt("plan",E.Plan==null?L("Rota oluştur","Plan route"):L("Yeniden hesapla","Recalculate"),x,H-84,w-85,38,true,E.CanRoute&&!app.Planning);
                    ButtonAt("undo",L("Geri al","Undo"),x+w-78,H-84,78,38,false,N.Undo!=null&&!app.Planning);
                    if(E.Plan!=null&&!app.Planning){
                        ButtonAt("compare",N.Alternative!=null||E.Placed.Count==0?L("Karşılaştır","Compare"):L("Rota ayrıntıları","Route details"),
                            x,H-122,N.Alternative!=null?106:w);
                    }
                    if(N.Alternative!=null&&E.Plan!=null&&!app.Planning){
                        var other=N.Alternative;
                        var label=N.More?(E.Map is {Regular:false}&&!E.DisableTransfer?L("Rün zinciri","Rune chain"):L("Değer","Value")):
                            other.Included.Length>E.Plan?.Included.Length?L("Daha çok taş","More stones"):
                            other.Value>E.Plan?.Value+.005?L("Daha yüksek fiyat","Higher price"):
                            other.Waves<E.Plan?.Waves?L("Daha az dalga","Fewer waves"):L("Alternatif","Alternative");
                        ButtonAt("alternative",label+"  ·  "+Money(other.Value),x+112,H-122,w-112);
                    }
                }
                if(detail){
                    ButtonAt("back",L("‹  Tüm taşlar","‹  All stones"),x,top,109);
                    ButtonAt("prev","‹",x+w-73,top,33);ButtonAt("next","›",x+w-36,top,36);
                    if(N.Images.ContainsKey(Id))ButtonAt("photo",PreviewBook!=null?L("Kayıtlı","Saved"):L("Kitap","Book"),x+114,top,69);
                }else if(!Review&&!empty&&!Targets)
                    ButtonAt("filter",missing?L("Tümü","Show all"):L("Eksikler","Missing"),x+w-90,top,90,30,missing);
                listY=top+(detail?(Selected!=null&&!Pending?132:102):50);
                listEnd=H-(live.Contains("compare")?132:97);
                if(Pending){
                    listEnd-=42;
                    if(N.Waiting!=null)ButtonAt("pending",PreviewBook!=null&&Selected!=null?L("Yeni","New"):L("Kitap","Book"),x,listEnd,59);
                    int left=N.Waiting!=null?64:0;
                    string action=Selected!=null&&PreviewBook!=null?L($"R{Id} güncelle",$"Update R{Id}"):L("Eşleştir","Assign");
                    ButtonAt("assign",action,x+left,listEnd,w-left-78,30,true,Id>0&&Id!=app.MoveFrom&&Selected?.PlacedRow==null&&(app.MoveFrom==0||Selected==null));
                    ButtonAt("discard",L("İptal","Cancel"),x+w-73,listEnd,73);
                }
                if(detail&&Selected!=null&&Selected.PlacedRow==null&&!Pending){
                    listEnd-=70;
                    int half=(w-5)/2;
                    ButtonAt("include",L("Zorunlu","Require"),x,listEnd,half,29,N.Include.Contains(Id));
                    ButtonAt("skip",L("Rotadan çıkar","Exclude"),x+half+5,listEnd,half,29,N.Skip.Contains(Id));
                    ButtonAt("move",L("Taşı düzelt","Reassign"),x,listEnd+34,half,29);
                    ButtonAt("recommended",L("Öneriye dön","Use suggested"),x+half+5,listEnd+34,half,29,false,Selected.ClickedRow!=null);
                }
                rows.SetBounds(U(x),U(listY),U(w),U(Math.Max(42,listEnd-listY-5)));
                rows.ItemHeight=U(detail?61:Targets?35:Math.Clamp((listEnd-listY-6)/Math.Max(1,app.BoardStones.Length),31,44));
            }
            foreach(var (key,b) in controlsByName)if(!live.Contains(key))b.Visible=false;
            rows.AccessibleDescription=null;
            if(detail&&Selected!=null&&!Pending){
                var advice=RuneAdvice.For(E,Selected,Decision,app.data,IsExcluded(Id));
                rows.AccessibleDescription=advice.Title+" · "+advice.Reason;
            }
            rows.AccessibleName=detail?L("Tarif seçimi","Recipes"):L("Haritadaki taşlar","Map stones");
            if(Targets){
                rows.AccessibleName=L("Harita işaretleri","Map markers");
                for(int i=0;i<MapItems.Length;i++){rowIds.Add(i);rows.Items.Add(Describe(MapItems[i]));}
            }else if(detail&&DisplayedBook is {} book){
                foreach(var r in book.Options){rowIds.Add(r.Row);rows.Items.Add($"{r.Row}  {r.Name}  {Money(r.Chaos)}");}
            }else if(!detail){
                for(int i=1;i<=app.BoardStones.Length;i++){
                    if(missing&&E.Readings.ContainsKey(i))continue;
                    rowIds.Add(i);rows.Items.Add($"R{i}   "+(!Review&&E.Readings.TryGetValue(i,out var b)?
                        RecipeLabel(b,E.Plan?.Decisions.FirstOrDefault(d=>d.Id==i)):L("Eksik","Missing")));
                }
            }
            rows.Visible=!compact&&!empty&&rowIds.Count>0;
            if(rowIds.Count>0){
                rows.TopIndex=Math.Clamp(was,0,rowIds.Count-1);
                if(Targets&&Picked!=null)rows.SelectedIndex=Array.IndexOf(MapItems,Picked);
                if(detail&&DisplayedRow is int current){
                    int index=rowIds.IndexOf(current);
                    if(index>=0)rows.SelectedIndex=index;
                }
            }
            rows.EndUpdate();
            canvas.Invalidate();Invalidate();
        }finally{updating=false;}
    }

    void PaintRow(object? sender,DrawItemEventArgs ev)
    {
        if(ev.Index<0||ev.Index>=rowIds.Count)return;
        int id=rowIds[ev.Index];
        if(Targets?id<0||id>=MapItems.Length:!detail&&(id<1||id>app.BoardStones.Length))return;
        var g=ev.Graphics;
        var state=g.Save();
        g.TranslateTransform(ev.Bounds.Left,ev.Bounds.Top);g.ScaleTransform(unit,unit);
        int w=(int)(ev.Bounds.Width/unit)-14,h=(int)(ev.Bounds.Height/unit);
        bool active=(ev.State&DrawItemState.Selected)!=0;
        using var fill=new SolidBrush(active?C("344643"):ev.Index%2==0?C("24292a"):rail);g.FillRectangle(fill,0,0,w+22,h);
        void T(string v,int x,int y,int width,int height,int size,Color c,bool bold=false,bool right=false)=>
            Style.Text(g,v,x,y,width,height,size,c,bold,right);
        if(Targets){
            var m=MapItems[id];
            bool blocked=E.IsGround(m);
            MapSymbols.Draw(g,m.Kind,new(16,h*.5f),1,blocked);
            T(TargetName(m),32,0,w-146,h,12,blocked?C("ff9279"):MapSymbols.Tint(m.Kind),true);
            T($"{m.X}, {m.Y}",w-116,0,81,h,12,muted,false,true);
            T(Coverage(m),w-34,0,41,h,12,jade,true,true);
        }else if(detail&&DisplayedBook?.Options.FirstOrDefault(o=>o.Row==id) is {} r){
            bool chosen=id==DisplayedRow;
            if(chosen){using var bar=new SolidBrush(jade);g.FillRectangle(bar,0,2,3,h-4);}
            string name=(r.Hit.Quantity is >1?r.Hit.Quantity+"× ":"")+r.Name;
            T((chosen?"✓ ":"")+id+"  "+name,8,1,w-75,22,13,chosen?jade:pale,true);
            T(Money(r.Chaos),w-75,1,82,22,12,Gold,true,true);
            T((r.Waves>0?r.Waves.ToString():"?")+L(" dalga"," waves")+"   ·   "+
                (E.DisableTransfer?L("Aktarım kapalı","Transfer off"):r.Rune??"—"),9,21,w-94,19,12,muted);
            if(r.Chaos.HasValue&&app.data.Chaos>0)
                T(Book.Num(r.Chaos.Value/app.data.Chaos)+" Div",w-96,21,103,19,11,muted,false,true);
            var shapes=Vision.Combinations.Where(c=>c.Name==r.Name&&c.Quantity==r.Hit.Quantity).Take(2).ToArray();
            T(shapes.Length==1?shapes[0].Runes:L("Rün dizisi belirsiz","Runes unknown"),9,40,w-4,18,11,Dim);
        }else if(!detail){
            var decision=Review?null:E.Plan?.Decisions.FirstOrDefault(d=>d.Id==id);
            var book=Review?null:E.Readings.GetValueOrDefault(id);
            var marker=app.BoardStones[id-1];
            var color=Review?Lilac:book==null||decision?.Reason==DigReason.Check?Gold:decision?.Reason==DigReason.Placed?blue:decision?.Charge==null&&decision!=null?coral:jade;
            T("R"+id,9,0,39,h,13,color,true);
            string value=Review?$"{marker.X}, {marker.Y}":book==null?L("Eksik","Missing"):Money(decision==null?book.Pick.Chaos:decision.Price);
            string action=decision?.Charge is int charge?"#"+charge+(decision.Reason==DigReason.Check?"?":""):decision!=null?L("Geç","Skip"):book!=null?"✓":"";
            string label=Review?L("Konumu kontrol et","Check position"):book==null?L("Kitap bekleniyor","Awaiting book"):
                RecipeLabel(book,decision);
            if(book is {TwinConfirmed:false}&&E.DuplicateOf(id,book.Options,
                other=>N.SamePhoto(other,N.Images.GetValueOrDefault(id))) is >0 and var twin&&
                twin<id&&!E.Readings[twin].TwinConfirmed){
                label=L($"R{twin} ile aynı · ",$"Same as R{twin} · ")+label;
                color=Gold;
            }
            T(label,48,0,w-165,h,12,book!=null?pale:muted);
            T(value,w-114,0,81,h,12,color,true,true);
            T(action,w-32,0,39,h,12,color,true,true);
        }
        g.Restore(state);
        if((ev.State&DrawItemState.Focus)!=0)ev.DrawFocusRectangle();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;Prepare(g,unit);
        using var sidebar=new SolidBrush(rail);
        using var border=new Pen(edge);
        if(!compact){g.FillRectangle(sidebar,split,68,W-split,H-104);g.DrawLine(border,split,68,split,H-36);}
        void T(string v,int x,int y,int w,int h,int size,Color color,bool bold=false,bool right=false)=>
            Style.Text(g,v,x,y,w,h,size,color,bold,right);
        var map=app.Board;
        var plan=Review?null:E.Plan;
        string coverage=plan!=null?E.CoverageWarning():"";
        int total=app.BoardStones.Length;
        string name=string.IsNullOrWhiteSpace(map?.Area)?"Expedition":map.Area;
        string stage=map==null?L("BAŞLANGIÇ","START"):Review?L("ÖNİZLEME","PREVIEW"):app.Planning?L("HESAPLANIYOR","PLANNING"):
            E.Remaining==0?L("TAMAMLANDI","COMPLETE"):plan==null?L("TAŞLAR","STONES"):L("ROTA","ROUTE");
        string status=app.SaveFailed?L("Kayıt diske yazılamadı. Pencereyi kapatmadan klasörü kontrol et.","Save failed. Check the folder before exiting."):
            app.Planning?L("Rota hesaplanıyor…","Planning route…"):app.AwaitingPlacement&&plan!=null?
            L("Son doğrulanan yerleşim korunuyor. Takip için TAB’da sayaç ve son noktaları göster.",
                "Keeping confirmed placements. Show the counter and last charges on TAB."):app.DeskMessage;
        if(compact){
            T(name,15,5,guideX-19,34,17,Gold,true);
            if(plan!=null&&!app.SaveFailed)status=ProgressLine(plan)+(app.AwaitingPlacement?L("   ·   TAB bekleniyor","   ·   Waiting for TAB"):"");
        }else{
            Jewel(g,28,32,9);
            bool showCount=guideX>=430&&map!=null;
            int headingWidth=guideX-55-(showCount?242:0);
            T(headingWidth<177?stage:"EXPEDITION   /   "+stage,49,9,headingWidth,19,11,Gold,true);
            T(name,48,26,headingWidth,33,headingWidth<177?17:22,pale,true);
            if(showCount&&map!=null){
                int right=guideX-14;
                T((Review?"":E.Readings.Count+"/")+total+" Remnant    ·    "+
                    (Review?map.Remaining:E.Remaining)+L(" patlayıcı"," charges"),right-235,17,235,31,14,jade,true,true);
            }
            g.DrawLine(border,0,67,W,67);
            int x=split+14,w=W-x-17;
            if(Targets){
                T(L("Harita işaretleri","Map markers")+"   "+MapItems.Length,x,80,w-87,30,16,pale,true);
                if(plan!=null)T(L("Tahmini #","Est. #"),x+w-89,80,87,30,12,jade,true,true);
            }else if(!detail)T(map==null?L("Nasıl başlanır?","Getting started"):Review?L("Harita kontrolü","Map review"):L("Remnantlar","Remnants")+"   "+E.Readings.Count+" / "+total,
                x,80,w-85,30,16,pale,true);
            else if(PreviewBook!=null){
                int twin=app.PendingTwin;
                T("R"+Id+L("    Yeni kitap","    New book"),x,119,w,29,16,Gold,true);
                T(Selected?.PlacedRow!=null?L("Patlayıcı yerleştirildi. Kayıt korundu.","Charge placed. Saved book kept."):
                    Selected!=null?L("Kayıtlı · ","Saved · ")+RecipeLabel(Selected,Decision):
                    twin>0?L($"R{twin} ile aynı kitap. Taşı kontrol et.",$"Same book as R{twin}. Check the stone."):
                    L("Eşleştir ile kaydet.","Select Assign to save."),x,148,w,24,13,Selected?.PlacedRow!=null||twin>0?coral:jade);
            }else{
                T("R"+Id+"    "+(Selected==null?(Pending?L("Taş seçildi","Stone selected"):L("Kitap bekleniyor","Awaiting book")):Selected.PlacedRow!=null?
                    L("Yerleştirildi","Placed"):Selected.ClickedRow!=null?L("Seçilen satır","Selected row"):L("Önerilen satır","Suggested row"))+
                    (Selected==null?"":"  "+(Decision?.Row??Selected.Pick.Row)),x,119,w,29,16,Gold,true);
                T(N.Include.Contains(Id)?L("Zorunlu taş","Required"):N.Skip.Contains(Id)?L("Rotadan çıkarıldı","Excluded"):
                    Decision!=null?DigOverlay.ReasonText(Decision):Selected!=null?
                    L("Plan için bir satır seçebilirsin.","Select a recipe for the plan."):
                    Pending?L("Eşleştir ile kaydet.","Select Assign to save."):
                    Shortcuts.Current.ScanName+L(" ile kitaptan oku"," to read the book"),x,148,w,24,13,jade);
                if(rows.AccessibleDescription is {Length:>0} advice)
                    T(advice,x,173,w,33,12,Gold,true);
            }
            if(rowIds.Count==0){
                string[] lines=map==null?new[]{L("01   Oyunda TAB haritasını aç.","01   Open TAB in game."),
                    "02   "+Shortcuts.Current.MapName+L(" ile alanı tara."," to capture the site."),
                    L("03   Konumları kontrol edip onayla.","03   Check and confirm positions."),
                    "04   "+Shortcuts.Current.ScanName+L(" ile kitapları kaydet."," to read each book.")}:
                    detail&&Pending?(app.MoveFrom>0?new[]{"R"+app.MoveFrom+" → R"+Id}:
                        E.PendingBook!.Options.Take(Math.Max(0,(listEnd-listY-12)/41)).Select(p=>p.Row+"    "+p.Name).ToArray()):
                    new[]{detail?L("Taşın kitabını aç ve tara.","Open and scan the book."):L("Eksik taş yok.","All stones recorded.")};
                for(int i=0;i<lines.Length;i++)T(lines[i],x,listY+13+41*i,w,36,14,muted);
            }
            if(app.MoveFrom!=0&&!app.SaveFailed&&!app.Planning)
                status="R"+app.MoveFrom+L(" için boş bir taş seç ve eşleştir."," · Choose a free stone and assign.");
            if(plan!=null){
                T(ProgressLine(plan),18,H-89,split-(app.HasDeskRoute?176:31),24,15,Gold,true);
                bool priced=plan.Decisions.Any(d=>d.Charge!=null&&d.Price!=null);
                string value=priced?Money(plan.Value)+(app.data.Chaos>0?"   ≈  "+Book.Num(plan.Value/app.data.Chaos)+" Div":""):"—";
                string waves=plan.Decisions.Any(d=>d.Charge!=null&&d.Waves<=0)?
                    (plan.Waves>0?plan.Waves+"+":"?"):plan.Waves.ToString();
                if(coverage!=""&&(Pending||Targets||app.SaveFailed))T(coverage,18,H-65,split-29,24,13,coral,true);
                else T((coverage!=""?"Plan  ":L("Tarifler  ","Recipes  "))+value+"    ·    "+plan.Included.Length+" R    ·    "+waves+L(" dalga"," waves")+
                    (plan.Decisions.Any(d=>d.Charge!=null&&d.Price==null)?L("   ·   Eksik fiyat","   ·   Partial prices"):""),18,H-65,split-29,24,13,jade,true);
            }else{
                T(Review?L("Önce Detonator ve taşları kontrol et.","Check the trigger and stones."):
                    map==null?L("Yeni harita bekleniyor","Waiting for a map"):L("Eksik  ","Missing  ")+
                    (E.Complete?"—":string.Join(", ",E.MissingIds.Select(n=>"R"+n))),18,H-88,split-35,25,14,Gold,true);
                string hint=Review&&map is {SurveyRadius:>0}?
                    L($"Yeşil halka · Yarıçap ×{map.SurveyRadius:0.##}   Menzil ×{map.SurveyRange:0.##}",
                      $"Green preview · Radius ×{map.SurveyRadius:0.##}   Reach ×{map.SurveyRange:0.##}"):
                    map==null?L($"İsteğe bağlı · Yeşil halkayı menzil ucunda tutup TAB + {Shortcuts.Current.MapName} kullan.",
                        $"Optional · Hold a green preview at max reach and use TAB + {Shortcuts.Current.MapName}."):
                    L("Sürükle • Kaydır     Tekerlek • Yakınlaştır     Home • Sığdır","Drag to pan     Wheel to zoom     Home to fit");
                T(hint,18,H-64,split-32,23,12,muted);
            }
        }
        if(!app.SaveFailed&&!app.Planning&&Targets&&!ChoosingPoint&&E.PendingField=="")status=Picked==null?
            L("Konumu görmek için bir satır seç. Esc ile taşlara dön.","Select a row to locate it. Esc returns to stones."):Describe(Picked);
        g.DrawLine(border,0,H-36,W,H-36);
        var keys=Shortcuts.Current;
        if(!Review&&E.PendingBook!=null&&!app.SaveFailed){
            status=Id<=0?L($"Taşı seçip eşleştir veya TAB’da simgesine gel ve {keys.ScanName} kullan.",
                $"Select a stone and assign, or point at its TAB icon and press {keys.ScanName}."):
                Selected?.PlacedRow!=null?L($"R{Id} yerleştirildi. Önce oyunda yerleştirmeyi geri al.",$"R{Id} placed. Undo placement in game first."):
                Selected!=null?L($"R{Id} · Yeni kitabı onayla   {keys.ConfirmName}",$"R{Id} · Confirm new book   {keys.ConfirmName}"):
                L($"R{Id} · Kitabı eşleştir   {keys.ConfirmName}",$"R{Id} · Assign book   {keys.ConfirmName}");
            if(app.PendingTwin is >0 and var source)
                status=L($"R{source} ile aynı kitap. İkinci taşı kontrol edip Eşleştir veya İptal seç.",
                    $"Same book as R{source}. Verify the second stone and choose Assign or Cancel.");
        }
        if(status.Length==0)status="TAB + "+keys.MapName+L("  Harita     ","  Map     ")+keys.ScanName+L("  Kitap     ","  Book     ")+keys.ClearName+L("  Planlayıcı","  Planner");
        bool warn=false;
        if(!app.SaveFailed&&!app.Planning&&!Pending&&!Targets&&coverage!=""){
            status=coverage;warn=true;
        }
        T(status,15,H-34,W-(compact&&!app.HasDeskRoute?29:175),32,13,app.SaveFailed||warn?coral:pale);
        if(!compact)T(app.data.Old?L("Eski fiyatlar","Old prices"):app.data.At,W-160,H-34,141,32,12,Dim,false,true);
    }
    string ProgressLine(DigPlan plan)
    {
        if(plan.Steps.Length==0)return E.Remaining==0?L("Yerleştirme tamamlandı","Placement complete"):L("Rota sonu","Route end");
        if(E.CheckNext)return L($"#{E.Placed.Count+1}  ·  Menzili kontrol et. Rota sabit.",$"#{E.Placed.Count+1}  ·  Check reach. Route fixed.");
        var first=plan.Steps[0];
        var label=first.Targets.Length>0?string.Join(" + ",first.Targets.Select(n=>"R"+n)):
            first.Extras.Length>0?DigOverlay.Label(first.Extras[0]):L("Bağlantı","Link");
        return L("Sıradaki  ","Next  ")+(E.Placed.Count+1)+" / "+E.Initial+"    ·    "+label+
            "    ·    "+E.Remaining+L(" kaldı"," left");
    }
}
