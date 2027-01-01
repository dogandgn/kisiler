namespace Kisiler;

sealed partial class Dashboard
{
    internal bool deskMode=true;
    internal bool UseDesk=>deskMode&&ExpeditionHelp.Checked;
    internal readonly ActionButton DeskOpen=new("Harita"),DeskSwitch=new("Görünüm");
    internal ExpeditionWindow? desk;
    internal readonly Dictionary<Expedition,DeskNotes> notes=[];
    internal DeskNotes Notes=>notes.TryGetValue(dig,out var n)?n:notes[dig]=new();
    internal DigFrame? Board=>dig.Draft??dig.Partial??dig.Map;
    internal bool Reviewing=>dig.Draft!=null||dig.Partial!=null;
    internal bool HasDeskRoute=>UseDesk&&dig.Plan is {} plan&&(plan.Steps.Length>0||dig.Placed.Count>0)&&dig.CanRoute;
    bool ProjectDesk=>dig.Map!=null&&Notes.ShowOnMap&&HasDeskRoute;
    // Refresh the projection in place. An old capture is never allowed
    // to reopen a hidden layer or change the selected area's translation.
    void SyncDeskProjection()
    {
        if(!digOverlay.Visible||!digOverlay.RouteOnly)return;
        if(!ProjectDesk||!digOverlay.PinsAligned||!ReferenceEquals(dig.Map,digOverlay.AnchorMap)||
            lastGame==0||Source.Focused()!=lastGame||Game.Bounds(lastGame)!=digBounds){
            PauseDig();return;
        }
        dig.Offset=digOverlay.ShownOffset;
        digOverlay.Present(digBounds,dig,DigStage.Route,data,routeOnly:true);
    }
    internal void ToggleDeskRoute()
    {
        if(!HasDeskRoute||scanning)return;
        Notes.ShowOnMap=!Notes.ShowOnMap;
        tabRevision++;PauseDig();watchDue=0;
        DeskStatus(Notes.ShowOnMap
            ?Tr("Oyuna dön ve TAB’ı aç. Rota bu haritayla eşleştiğinde görünür.","Return to the game and open TAB. The route appears when this map matches.")
            :Tr("Oyun içi rota gizlendi. Plan ve yerleştirme izi korundu.","In-game route hidden. Plan and trail kept."));
    }
    internal Marker[] BoardStones=>dig.Draft!=null?dig.ReviewOrder(dig.Draft):
        dig.Partial?.Of(Landmark.Remnant)??dig.Stones;
    internal DeskPicture? BackgroundMap=>Reviewing?draftImage:Notes.Map;
    internal string DeskMessage="";
    internal bool Planning,MonitorCharges=true,SaveFailed;
    internal int SelectedStone,MoveFrom;
    DeskPicture? draftImage;
    readonly DigFrame?[] siteFrames=new DigFrame?[2];
    DeskPicture? pairImage;
    internal bool CanSwitch=>siteFrames.Any(s=>s!=null)||!Reviewing&&otherSite?.Map?.Site!=null;
    int deskRevision;
    long watchDue;
    bool watching;
    int missedDeskFrames;
    internal bool AwaitingPlacement=>MonitorCharges&&missedDeskFrames>=2&&!Reviewing&&dig.CanRoute;
    void ObserveDesk(bool valid)
    {
        bool prior=AwaitingPlacement;
        missedDeskFrames=valid?0:Math.Min(2,missedDeskFrames+1);
        if(prior!=AwaitingPlacement)desk?.Invalidate();
    }
    internal void ToggleMonitoring()
    {
        MonitorCharges=!MonitorCharges;
        missedDeskFrames=0;pendingCount=null;watchDue=0;desk?.Sync();
    }
    Task journalTask=Task.CompletedTask;
    internal FarmProfile Profile=FarmProfile.Default;
    internal bool ProfileError;
    internal string ProfilePath=>Path.Combine(prices.Folder,"expedition-atlas.json");
    internal bool ApplyProfile(FarmProfile value,bool? duplicate=null,SiteBonuses? bonuses=null)
    {
        if(scanning||Planning||bonuses is {Valid:false}||!value.Save(ProfilePath))return false;
        ProfileError=false;Profile=value;
        if(bonuses!=null&&dig.Map!=null)dig.Bonuses=bonuses;
        if(duplicate.HasValue&&dig.Map is {Regular:false})dig.AreaDuplicates=duplicate.Value;
        foreach(var area in new[]{dig,otherSite,beforeReview}.OfType<Expedition>().Distinct()){
            area.Farm=value;
            area.LocalTransferOff=null;
            if(!notes.TryGetValue(area,out var n)){area.Plan=null;continue;}
            n.More=false;n.Alternative=null;
            if(n.Undo!=null)n.Undo=DigPlanner.Evaluate(area,n.Undo.Steps.Select(x=>x.Center).ToArray(),n.Include,n.Skip);
            // Keep hand-dragged waypoints, unless the selected risk policy forbids them.
            if(n.Edited&&area.Plan!=null&&area.CanRoute){
                area.Plan=DigPlanner.Evaluate(area,area.Plan.Steps.Select(x=>x.Center).ToArray(),n.Include,n.Skip);
                n.Edited=area.Plan!=null;
            }else {n.Edited=false;area.Plan=null;}
        }
        DeskMessage=Tr("Atlas kaydedildi. ","Atlas saved. ")+FarmProfile.Title(value.Mode)
            +(Notes.Edited?Tr(" · Elle çizilen yol korundu. Yeni yol için yeniden hesapla."," · Kept edits. Recalculate for a new path."):"");
        DeskChanged();SyncDeskProjection();return true;
    }
    string ModeFile=>Path.Combine(prices.Folder,"expedition-window.txt");
    void SetupDesk()
    {
        Profile=FarmProfile.Load(ProfilePath,out ProfileError);dig.Farm=Profile;
        try{deskMode=!File.Exists(ModeFile)||File.ReadAllText(ModeFile).Trim()!="overlay";}catch{deskMode=true;}
        Controls.AddRange([DeskOpen,DeskSwitch]);
        DeskOpen.TabIndex=7;DeskSwitch.TabIndex=8;
        DeskOpen.Click+=(_,_)=>ShowDesk(true);
        DeskSwitch.Click+=(_,_)=>{
            Clear();CancelReview();deskMode=!deskMode;
            try{Directory.CreateDirectory(prices.Folder);File.WriteAllText(ModeFile,deskMode?"window":"overlay");}catch(IOException){}catch(UnauthorizedAccessException){}
            if(UseDesk){
                if(dig.Map!=null){ShowDesk(true);DeskChanged();}
                else StartDesk();
            }else{deskRevision++;Planning=false;if(desk!=null){desk.ReturnAfterCapture=false;desk.Hide();}}
            LocalizeDesk();Invalidate(true);
        };
        Disposed+=(_,_)=>CloseDesk();
    }
    void LayoutDesk(int w,float d)
    {
        int S(int n)=>(int)Math.Round(n*d);
        ExpeditionHelp.SetBounds(S(38),S(294),S(w-76-(UseDesk?94:0)),S(34));
        DeskOpen.SetBounds(S(w-128),S(294),S(90),S(34));
        DeskSwitch.SetBounds(S(w-173),S(431),S(134),S(25));
        DeskOpen.Visible=UseDesk;DeskSwitch.Visible=ExpeditionHelp.Checked;
    }
    void LocalizeDesk()
    {
        DeskOpen.Text=DeskOpen.AccessibleName=Tr("Planlayıcı","Planner");
        DeskSwitch.Text=DeskSwitch.AccessibleName=UseDesk?Tr("Oyun üstüne geç","Use overlay"):Tr("Pencereye geç","Use window");
        if(ClientSize.Width>0)LayoutDesk((int)Math.Round(ClientSize.Width/Style.Dpi(this)),Style.Dpi(this));
        desk?.Sync();
    }
    internal void ShowDesk(bool activate=false)
    {
        if(!UseDesk)return;
        coveredByPrices=false;
        if(desk==null||desk.IsDisposed)desk=new ExpeditionWindow(this);
        desk.Sync();
        if(!desk.Visible)desk.Show();
        if(desk.WindowState==FormWindowState.Minimized)desk.WindowState=FormWindowState.Normal;
        if(activate)(desk.ActiveTool??(Form)desk).Activate();
    }
    internal void DeskStatus(string text)
    {
        if(digOverlay.RouteOnly&&digOverlay.Visible&&!ReferenceEquals(dig.Plan,digOverlay.VisiblePlan))SyncDeskProjection();
        DeskMessage=text;desk?.Sync();
    }
    void ResetDesk()
    {
        coveredByPrices=false;
        deskRevision++;Planning=false;SelectedStone=MoveFrom=0;
        pendingCount=null;missedDeskFrames=0;DeskMessage="";SaveFailed=false;
        notes.Clear();Array.Clear(siteFrames);pairImage=draftImage=null;
        if(desk!=null){desk.ReturnAfterCapture=false;desk.Hide();desk.ReleaseImages();}
    }
    void CloseDesk()
    {
        deskRevision++;
        desk?.Dispose();desk=null;
        journalTask.GetAwaiter().GetResult();
    }
    internal void StartDesk()
    {
        journalTask.GetAwaiter().GetResult();
        try{
            var saved=DeskJournal.Read(DeskJournal.PathFor(prices,data),data.League);
            if(saved!=null){
                var current=saved.Current.RestoreFor(data,Profile);
                var other=saved.Other?.RestoreFor(data,Profile);
                dig=current.Session;notes[dig]=current.Note;
                if(other is {} second){otherSite=second.Session;notes[otherSite]=second.Note;}
                DeskMessage=Tr("Son harita yüklendi. Yeni harita için TAB ve ","Last map restored. For a new map use TAB and ")+Shortcuts.Current.MapName+".";
                foreach(var b in dig.Readings.Values.OrderByDescending(b=>b.Id)){
                    if(b.TwinConfirmed)continue;
                    int twin=dig.DuplicateOf(b.Id,b.Options,id=>Notes.SamePhoto(id,Notes.Images.GetValueOrDefault(b.Id)));
                    if(twin==0||twin>b.Id||dig.Readings[twin].TwinConfirmed)continue;
                    DeskMessage=Tr($"R{twin} ve R{b.Id} aynı kitap. Kayıtları kontrol et.",$"Identical books on R{twin} and R{b.Id}. Verify both.");
                    break;
                }
                if(dig.CanRoute&&dig.Plan==null)PlanDesk();
            }
        }catch(Exception){
            DeskMessage=Tr("Son kayıt okunamadı. Haritayı tekrar tara.","Could not read the last session. Scan the map again.");
        }
        if(ProfileError)DeskMessage=Tr("Atlas kaydı okunamadı. Atlas ayarlarını kontrol et.","Atlas could not be read. Review Atlas settings.");
        if(!test)ShowDesk();
    }
    internal void SaveDesk(bool clear=false)
    {
        if(!UseDesk||Reviewing||dig.Map==null&&!clear)return;
        string path=DeskJournal.PathFor(prices,data);
        var snapshot=dig.Map==null?null:new DeskJournal(1,data.League,SavedSite.Capture(dig,Notes),
            otherSite?.Map!=null&&notes.TryGetValue(otherSite,out var n)?SavedSite.Capture(otherSite,n):null);
        var previous=journalTask;
        journalTask=Task.Run(async ()=>{
            await previous.ConfigureAwait(false);
            bool failed=false;
            try{DeskJournal.Write(path,snapshot);}catch(Exception){failed=true;}
            try{if(IsHandleCreated&&!IsDisposed)BeginInvoke(new Action(()=>{
                if(!IsDisposed&&SaveFailed!=failed&&DeskJournal.PathFor(prices,data)==path){SaveFailed=failed;desk?.Sync();}
            }));}catch(InvalidOperationException){}
        });
    }
    internal void NewBoard()
    {
        Clear();ResetDesk();dig=new(){Farm=Profile};otherSite=beforeReview=null;SaveDesk(clear:true);ShowDesk(true);
    }
    internal void CancelDesk()
    {
        CancelReview();draftImage=null;SelectedStone=MoveFrom=0;
        if(dig.Map?.Site==null){Array.Clear(siteFrames);pairImage=null;}
        DeskStatus(Tr("Önizleme kapatıldı.","Preview closed."));
        if(dig.CanRoute&&dig.Plan==null)PlanDesk();
    }
    bool DeskKey(int id)
    {
        if(id==Game.ScanId&&scanRegistered&&!scanning&&dig.PendingBook!=null&&
            desk?.PointBook(Source.Pointer(),fromGame:true)==true)return true;
        if(id==MapKeyId&&mapBound){ScanMap(lastGame);return true;}
        if(id==AcceptKeyId&&confirmBound){
            if(Reviewing)ApproveDesk();
            else if(!scanning&&desk?.ActiveTool==null&&dig.PendingBook is {} pending){
                if(pending.Id>0&&pending.Id==SelectedStone&&dig.Readings.GetValueOrDefault(pending.Id) is {PlacedRow:null}){
                    int target=pending.Id;
                    AssignDesk(target);
                    if(dig.PendingBook==null)
                        Note(new($"R{target} güncellendi",$"R{target} updated"),2400);
                }else Note(PendingNotice(),3500);
            }
            return true;
        }
        if(id==Game.ClearId&&clearRegistered){
            if(session.Slots.Length>0||scanning){
                bool pending=dig.PendingBook!=null;
                Clear();DeskStatus(Tr("Tarama kapatıldı.","Scan closed."));
                if(pending)ShowDesk(true);
            }
            else if(Reviewing)ShowDesk(true);
            else if(desk?.Visible==true&&desk.WindowState!=FormWindowState.Minimized&&
                (desk.TopMost||!desk.Bounds.IntersectsWith(Game.Bounds(lastGame))))desk.Hide();
            else ShowDesk(true);
            return true;
        }
        return false;
    }
    // Keep the pinned planner out of a manual capture on a single screen.
    bool coveredByPrices;
    void RestoreDeskAfterPrices()
    {
        if(!coveredByPrices)return;
        coveredByPrices=false;
        if(UseDesk&&desk is {IsDisposed:false,ReturnAfterCapture:false})desk.Show();
    }
    sealed class CaptureCover(Dashboard owner,ExpeditionWindow window):IDisposable
    {
        public void Dispose()
        {
            if(window.IsDisposed||!window.ReturnAfterCapture)return;
            window.ReturnAfterCapture=false;
            // A pinned planner on the game monitor must not cover the book
            // or its price column when the manual capture completes.
            foreach(var hit in owner.session.Slots){
                var bounds=Rectangle.Union(hit.Box,Badges.BadgeBox(hit.Box,hit));
                bounds.Offset(owner.session.Bounds.Location);
                if(window.Bounds.IntersectsWith(bounds)){owner.coveredByPrices=true;return;}
            }
            window.Show();
        }
    }
    IDisposable? CoverDesk()
    {
        if(!UseDesk||desk is not {IsDisposed:false} window)return null;
        // A second F7 or F9 can start before F8. Transfer ownership of the
        // hidden window so Clear cannot flash it over the next capture.
        if(!coveredByPrices&&(!window.Visible||!window.TopMost||!window.Bounds.IntersectsWith(Game.Bounds(lastGame))))return null;
        coveredByPrices=false;
        window.ReturnAfterCapture=true;window.Hide();
        return new CaptureCover(this,window);
    }
    void PreviewDesk(DigFrame? frame,DeskPicture? picture,Point pointer,DigFrame? previous,DigFrame earlier)
    {
        if(frame==null||!frame.Surveyable){
            DeskStatus(Tr("Harita okunamadı. TAB açıkken tekrar dene.","Map not found. Retry with TAB open."));return;
        }
        deskRevision++;Planning=false;
        Array.Clear(siteFrames);pairImage=null;
        if(frame.NeedsChoice){
            pairImage=picture;
            var points=frame.Triggers();var old=earlier.Triggers();
            if(old.Length==2)for(int i=0;i<2;i++){
                var site=frame.SelectSite(points[i]);var first=earlier.SelectSite(old[i]);
                if(site.Site!=null&&first.Site!=null)siteFrames[i]=site.Verify(first);
            }
            if(frame.SelectSite(pointer).Site is {} chosen&&siteFrames[chosen.Selected] is {} local)frame=local;
        }
        ReviewDesk(frame,picture,previous);
    }
    void ReviewDesk(DigFrame frame,DeskPicture? picture,DigFrame? previous=null)
    {
        var next=SessionFor(frame);
        if(next!=dig){beforeReview=dig;dig=next;}
        dig.Review(next.RestoreSite(frame),previous);draftImage=picture;
        SelectedStone=MoveFrom=0;
        DeskStatus(frame.NeedsChoice&&CanSwitch?Tr("A veya B bölgesini seç.","Choose area A or B."):
            dig.Draft!=null?Tr("Taşları ve başlangıcı kontrol edip onayla.","Check the stones and start, then confirm."):
            Tr("Harita eksik. Detonator, sayaç ve taşlar görünürken tekrar tara.","Incomplete. Show the trigger, count and stones and rescan."));
        if(desk?.Visible!=true&&!test)ShowDesk();
    }
    internal void SwitchSite(int index)
    {
        if(scanning||index is <0 or >1)return;
        PauseDig();watchDue=0;
        CancelReview();deskRevision++;Planning=false;SelectedStone=MoveFrom=0;
        if(otherSite?.Map?.Site?.Selected==index&&dig.Map?.Site?.Selected!=index)
            (dig,otherSite)=(otherSite,dig);
        if(dig.Map?.Site?.Selected==index&&(siteFrames[index] is not {} f||dig.TrackingOffset(f)!=null)){
            pendingCount=null;DeskStatus("");SaveDesk();if(dig.CanRoute&&dig.Plan==null)PlanDesk();return;
        }
        if(siteFrames[index] is {} site)ReviewDesk(site,pairImage);
    }
    internal void ApproveDesk()
    {
        if(scanning||dig.Draft==null)return;
        var previous=dig.Map;var shift=previous?.OffsetTo(dig.Draft);
        bool edited=Notes.Edited;
        if(!dig.Accept()){DeskStatus(Tr("Onaylanamadı. Tekrar tara.","Cannot confirm. Scan again."));return;}
        if(shift==null)notes.Remove(dig);
        var note=Notes;
        note.Map=draftImage;dig.Edges=GroundEdges.For(note.Map);draftImage=null;note.DiscardEdits();
        note.Edited=edited&&dig.Plan!=null;
        if(beforeReview!=null){
            otherSite=beforeReview.Map?.Site is {} prior&&dig.Map!.Site is {} site&&prior.Selected!=site.Selected&&
                DigFrame.Distance(Point.Subtract(prior.B,(Size)prior.A),Point.Subtract(site.B,(Size)site.A))<6?beforeReview:null;
        }
        beforeReview=null;
        if(dig.Map!.Site==null)otherSite=null;
        foreach(var stale in notes.Keys.Where(k=>k!=dig&&k!=otherSite).ToArray())notes.Remove(stale);
        pendingCount=null;missedDeskFrames=0;SelectedStone=MoveFrom=0;
        var key=Shortcuts.Current.ScanName;
        DeskStatus(Tr($"Harita onaylandı. Kitap açıkken {key} ile kaydet.",$"Map confirmed. Scan each open book with {key}."));
        DeskChanged();
    }
    internal int PendingTwin=>dig.PendingBook is {Id:>0} b?
        dig.DuplicateOf(b.Id,b.Options,id=>Notes.SamePhoto(id,Notes.Waiting)):0;
    MessageText PendingNotice()
    {
        var keys=Shortcuts.Current;
        if(PendingTwin is >0 and var source&&dig.PendingBook is {} duplicate)
            return new($"R{source} ile aynı kitap · R{duplicate.Id} için {keys.ClearName} → Eşleştir",
                $"Same book as R{source} · {keys.ClearName} → Assign for R{duplicate.Id}");
        if(dig.PendingBook is {Id:>0} next&&next.Id==SelectedStone&&dig.Readings.TryGetValue(next.Id,out var old)){
            if(old.PlacedRow!=null)return new($"R{next.Id} yerleştirildi · {keys.ClearName} planlayıcı",
                $"R{next.Id} already placed · {keys.ClearName} planner");
            if(confirmBound)return new($"R{next.Id} değişti · {keys.ConfirmName} güncelle · {keys.ClearName} incele",
                $"R{next.Id} changed · {keys.ConfirmName} update · {keys.ClearName} review");
            return new($"R{next.Id} değişti · {keys.ClearName} planlayıcıda onayla",
                $"R{next.Id} changed · {keys.ClearName} confirm in planner");
        }
        return new($"Kitap bekliyor · {keys.ClearName} planlayıcı · TAB + {keys.ScanName}",
            $"Book waiting · {keys.ClearName} planner · TAB + {keys.ScanName}");
    }
    void ReadDeskBook(Bitmap image,Rectangle box,DigFrame? reading,RecipePick[] options,Hit[] hits,Point pointer,Book book)
    {
        if(reading==null){
            if(hits.Any(h=>h.Recipe))DeskStatus(dig.Map==null?
                Tr("Fiyatlar oyunda. Taş kaydı için TAB haritasını tara.","Prices shown in game. Capture the TAB map to save stones."):
                Tr("Fiyatlar oyunda. Taş eşleşmedi, kayıtlar korundu.","Prices shown in game. No match. Saved stones kept."));
            else if(hits.Length==0)Note(Ui.RetryScan);
            return;
        }
        bool bind=hits.Length==0&&dig.PendingBook!=null;
        if(!bind&&options.Length==0){DeskStatus(Tr("Kitap görülmedi. Kayıtlar korundu.","No book visible. Saved stones kept."));return;}
        // An unreadable second capture must not replace the pending book's photo
        // or silently pair the previous book with an unrelated scan.
        if(!bind&&!RecipePick.Readable(options)){
            DeskStatus(Tr("Kitap okunamadı. Tekrar dene.","Couldn't read the book. Try again."));
            return;
        }
        var rows=bind?dig.PendingBook!.Options:options;
        if(book!=data)rows=rows.Select(r=>r.Reprice(data)).ToArray();
        var photo=bind?Notes.Waiting:DeskPicture.BookRows(image,rows);
        double s=Math.Min(box.Height/1080d,box.Width/1350d);
        int id=dig.Record(reading,rows,new((int)((pointer.X-box.Left)/s),(int)((pointer.Y-box.Top)/s)),bind,
            other=>Notes.SamePhoto(other,photo));
        if(id==0){
            if(dig.PendingBook!=null){Notes.Waiting=photo;SelectedStone=dig.PendingBook.Id;}
            DeskStatus(dig.PendingBook!=null?PendingNotice().Value:
                Tr("Taş eşleşmedi. Kayıtlar korundu.","No stone matched. Saved stones kept."));
        }else{
            if(photo!=null)Notes.Images[id]=photo;
            Notes.Waiting=null;SelectedStone=id;
            DeskStatus("R"+id+(dig.Refreshed?Tr(" güncellendi."," updated."):Tr(" kaydedildi."," saved.")));
        }
        MoveFrom=0;DeskChanged();
    }
    internal void DeskChanged()
    {
        deskRevision++;Planning=false;
        if(dig.Plan==null)Notes.DiscardEdits();
        SaveDesk();desk?.Sync();
        if(dig.CanRoute&&dig.Plan==null)PlanDesk();
    }
    internal void RefreshDeskPrices()
    {
        foreach(var e in new[]{dig,otherSite,beforeReview}.OfType<Expedition>().Distinct()){
            e.Reprice(data);
            if(notes.TryGetValue(e,out var n)){
                n.Alternative=n.Undo=null;
            }
        }
        if(!Reviewing)DeskChanged();
    }
    internal async void PlanDesk()
    {
        if(!dig.CanRoute)return;
        var n=Notes;var snapshot=dig.Snapshot();
        var rules=new RouteRules([..n.Include],[..n.Skip],n.More);
        int version=++deskRevision;
        Planning=true;desk?.Sync();
        try{
            var primary=await Task.Run(()=>DigPlanner.Build(snapshot,rules with{More=false}));
            if(version!=deskRevision||IsDisposed)return;
            var result=rules.More?await Task.Run(()=>DigPlanner.Alternative(snapshot,rules,primary)):primary;
            if(version!=deskRevision||IsDisposed)return;
            n.DiscardEdits();
            dig.Plan=rules.Met(result)?result:null;
            if(dig.Plan!=null&&dig.Plan.Included.Length==0&&dig.Plan.Steps.Length==0&&dig.Placed.Count==0)dig.Plan=null;
            SyncDeskProjection();
            DeskMessage=dig.Plan==null?Tr("Uygun rota bulunamadı. Zorunlu taşları veya atlananları kontrol et.","No route found. Review required or excluded stones."):
                Tr("Rota hazır. Patlayıcı koyarken noktalar sabit kalır.","Route ready. Points stay fixed during placement.");
            SaveDesk();
        }catch(Exception){if(version==deskRevision)DeskMessage=Tr("Rota hesaplanamadı. Tekrar dene.","Planning failed. Try again.");}
        finally{if(version==deskRevision&&!IsDisposed){Planning=false;desk?.Sync();}}
    }
    // A comparison is opt-in. Never replace the active plan with the result.
    internal async Task PrepareComparison()
    {
        if(Planning||!dig.CanRoute||dig.Plan is not {} plan||Notes.Alternative!=null||
            dig.Placed.Count!=0||dig.Remaining==0)return;
        var n=Notes;var snapshot=dig.Snapshot();
        var rules=new RouteRules([..n.Include],[..n.Skip],n.More);
        int version=++deskRevision;
        Planning=true;desk?.Sync();
        try{
            var alt=await Task.Run(()=>rules.More?DigPlanner.Build(snapshot,rules with{More=false}):
                DigPlanner.Alternative(snapshot,rules,plan));
            if(version!=deskRevision||IsDisposed||!ReferenceEquals(dig.Plan,plan))return;
            if(rules.Met(alt)&&(!alt.Steps.Select(s=>s.Center).SequenceEqual(plan.Steps.Select(s=>s.Center))||
                !alt.Decisions.Select(d=>d.Row).SequenceEqual(plan.Decisions.Select(d=>d.Row))))n.Alternative=alt;
        }catch(Exception){if(version==deskRevision)DeskMessage=Tr("Karşılaştırma yapılamadı. Rota korundu.","Could not compare. Route kept.");}
        finally{if(version==deskRevision&&!IsDisposed){Planning=false;desk?.Sync();}}
    }
    internal void EditDesk(DigPlan edited)
    {
        Notes.Undo=dig.Plan;dig.Plan=edited;Notes.Edited=true;
        DeskStatus(Tr("Yerleşim güncellendi. Oyunda yeşil alanı kontrol et.","Route adjusted. Verify the green area in game."));SaveDesk();
    }
    internal void AssignDesk(int id)
    {
        int source=MoveFrom;
        if(dig.Readings.GetValueOrDefault(id)?.PlacedRow!=null){
            DeskStatus(Tr($"R{id} yerleştirildi. Önce oyunda yerleştirmeyi geri al.",$"R{id} is placed. Undo its placement in game first."));return;
        }
        if(!dig.AssignBook(id,source)){DeskStatus(Tr("Boş ve yerleştirilmemiş bir taş seç.","Choose an empty, unplaced stone."));return;}
        var image=source==0?Notes.Waiting:Notes.Images.GetValueOrDefault(source);
        if(source!=0)Notes.Images.Remove(source);
        if(image!=null)Notes.Images[id]=image;else Notes.Images.Remove(id);
        Notes.Waiting=null;MoveFrom=0;SelectedStone=id;
        DeskMessage="R"+id+(dig.Refreshed?Tr(" güncellendi."," updated."):Tr(" eşleştirildi."," assigned."));
        DeskChanged();SyncDeskProjection();
    }
    // One capture feeds both the placement watcher and the optional TAB drawing.
    // A projection can follow a hidden planner, but never starts a second planner.
    async void TickDesk(Rectangle box)
    {
        if(scanning)return;
        bool project=ProjectDesk;
        if(digOverlay.Visible&&digOverlay.RouteOnly&&(!project||!ReferenceEquals(digOverlay.VisiblePlan,dig.Plan)))
            SyncDeskProjection();
        if(project){
            bool down=Source.TabDown(),pressed=down&&!tabDown;
            tabDown=down;
            if(pressed||box!=digBounds){
                tabRevision++;PauseDig();digBounds=box;
                if(pressed){trackDue=Now+110;return;}
            }
        }else if(!MonitorCharges||Planning||desk is not {Visible:true}||desk.WindowState==FormWindowState.Minimized)return;
        if(watching||trackingBusy||Now<(project?trackDue:watchDue)){
            if(project&&!tabHidden&&digOverlay.Visible&&!motionBusy&&Now>=motionDue&&digOverlay.AnchorMap is {} anchors)
                FollowMap(lastGame,box,anchors);
            return;
        }
        if(dig.Map is not {} map||!dig.CanRoute)return;
        bool monitor=MonitorCharges&&!Planning;
        long sample=++sampleOrder;
        if(project)trackDue=Now+340;
        watchDue=Now+900;watching=true;
        int v=deskRevision,cv=captureVersion,revision=tabRevision;
        var h=lastGame;int remaining=dig.Remaining;
        var plan=dig.Plan;
        bool Stale()=>IsDisposed||!UseDesk||v!=deskRevision||cv!=captureVersion||revision!=tabRevision||
            !ReferenceEquals(map,dig.Map)||!ReferenceEquals(plan,dig.Plan)||Reviewing||project!=ProjectDesk||
            Source.Focused()!=h||Game.Bounds(h)!=box;
        try{
            var pointer=Point.Subtract(Source.Pointer(),(Size)box.Location);
            var frame=await Task.Run(()=>{
                using var bmp=Source.Read(h,box);
                try{
                    var vision=new Vision(bmp,reuse:trackingPixels);
                    if(project&&vision.RewardRows().Count>0)return null;
                    var result=vision.ReadCurrent(map,true,remaining);
                    return monitor&&result.Surveyable?result with{Preview=vision.PlacementRing(pointer)}:result;
                }finally{trackingPixels.Clear();}
            });
            if(Stale())return;
            if(frame==null||dig.TrackingOffset(frame) is not Point shift){
                if(project&&frame!=null&&sample<positionOrder&&digOverlay.Visible&&digOverlay.PinsAligned)return;
                if(project){PauseDig();trackDue=Now+700;}
                watchDue=Now+1600;pendingCount=null;
                if(monitor&&MonitorCharges)ObserveDesk(false);
                return;
            }
            if(project){
                ClearClosedBook();
                if(sample<positionOrder&&digOverlay.Visible)shift=digOverlay.ShownOffset;
                else positionOrder=sample;
            }
            if(monitor&&MonitorCharges){
                if(frame.Remaining==null){watchDue=Now+1600;pendingCount=null;ObserveDesk(false);}
                else ApplyDeskFrame(frame);
            }
            if(project){
                // A covered counter is not a lost map. Draw the last confirmed
                // trail and the entire reachable suffix even without a new count.
                if(!ProjectDesk){PauseDig();return;}
                dig.Offset=shift;
                digOverlay.Present(box,dig,DigStage.Route,data,routeOnly:true);
            }
        }catch(Exception){
            if(!Stale()){
                watchDue=Now+2200;
                if(project){PauseDig();trackDue=Now+900;}
                if(monitor&&MonitorCharges)ObserveDesk(false);
            }
        }finally{watching=false;}
    }
    void ApplyDeskFrame(DigFrame frame)
    {
        int before=dig.Placed.Count;
        double radius=dig.RadiusFactor;
        if(!ConfirmDigCount(frame)||!dig.Track(frame)){ObserveDesk(false);return;}
        ObserveDesk(true);
        if(before==dig.Placed.Count){
            if(radius!=dig.RadiusFactor){SaveDesk();desk?.Sync();}
            return;
        }
        Notes.Skip.RemoveWhere(id=>dig.Readings.GetValueOrDefault(id)?.PlacedRow!=null);
        Notes.Undo=Notes.Alternative=null;
        DeskMessage=Tr("Doğrulanan yerleşim","Confirmed placements")+"  "+dig.Placed.Count+" / "+dig.Initial;
        // Never launch the route search from a placement or an undo.
        deskRevision++;SaveDesk();desk?.Sync();
    }
}
