using static Kisiler.Style;
namespace Kisiler;

sealed partial class ExpeditionWindow
{
    internal Marker[] MapItems=[];
    internal Marker? Picked;
    internal bool Targets;
    string TargetName(Marker m)=>m.Kind==Landmark.Field?E.Fields.FirstOrDefault(f=>f.At==m.P)?.Title??"—":DigOverlay.Label(m.Kind);
    string Coverage(Marker m)=>Review||E.IsGround(m)?"":MapSymbols.Step(E,m.P) is int n?"#"+n:E.Plan!=null?"—":"";
    internal string Describe(Marker m)
    {
        string extra=m.Kind switch{
            Landmark.Light=>L("Yeraltında tarif bulunabilir.","Recipes may be found underground."),
            Landmark.Special=>L("Haritaya özel. Etkisini oyun içinde kontrol et.","Map specific. Check its effect in game."),
            Landmark.Field=>E.Fields.FirstOrDefault(f=>f.At==m.P)?.Summary(E)??"",
            Landmark.Golden or Landmark.Violet=>L("Oyunda doğrula ve + Etki ile türünü seç.","Verify in game and set its type with + Effect."),
            _=>""
        };
        string coverage=Coverage(m);
        return $"{TargetName(m)}   ·   {m.X}, {m.Y}   "+(coverage=="—"?L("Rota dışında","Outside route"):
            coverage!=""?L("Tahmini ","Estimated ")+coverage:"")+"   "+extra;
    }
    void ToggleTargets(){
        if(Targets){SelectStone(0);rows.Focus();return;}
        if(MapItems.Length>0&&!Pending)SelectTarget(MapItems[0]);
    }
    void FocusTarget(Marker m){
        Picked=m;
        if(m.Kind==Landmark.Light)canvas.Entrances=true;
        else if(m.Kind==Landmark.Special)canvas.Special=true;
        else if(m.Kind!=Landmark.Field)canvas.Loot=true;
        canvas.EnsureVisible(m.P);canvas.Invalidate();Invalidate();
    }
    internal void SelectTarget(Marker m){
        if(Pending||!MapItems.Contains(m))return;
        if(compact)ToggleCompact();
        app.SelectedStone=0;detail=missing=false;Targets=true;
        canvas.Highlight(0);FocusTarget(m);Sync();rows.Focus();
    }
    internal bool ChoosingPoint;
    internal void EditField(Point? position)
    {
        if(Review||app.Planning||Pending||E.Map==null)return;
        if(position is not Point p){
            ChoosingPoint=true;canvas.Focus();
            app.DeskStatus(L("Haritada etkinin yerine tıkla. Esc ile vazgeç.","Click a location on the map. Esc cancels."));
            return;
        }
        ChoosingPoint=false;
        if((p.X<0||p.Y<0||p.X>=E.Map.Width||p.Y>=1080)&&!E.Map.Marks.Any(m=>m.P==p)&&!E.Fields.Any(f=>f.At==p))return;
        var old=E.Fields.FirstOrDefault(f=>f.At==p);
        var map=E.Map;
        OpenTool(new FieldEditor(p,old,E.PendingField,E.Farm),editor=>{
            var result=editor.DialogResult;
            if(result is not (DialogResult.OK or DialogResult.Yes)||map!=E.Map||Review||app.Planning){
                if(map==E.Map&&!Review)app.DeskStatus(L("Etki değiştirilmedi.","No change to effect."));
                return;
            }
            var fields=E.Fields.Where(f=>f.At!=p).ToList();
            if(result==DialogResult.OK){
                if(fields.Count>=32){app.DeskStatus(L("Etki sınırına ulaşıldı.","Effect limit reached."));return;}
                fields.Add(editor.Value);
            }
            E.PendingField="";E.Fields=[..fields];E.Plan=null;
            app.SelectedStone=0;Picked=result==DialogResult.OK?(editor.Value.Confirmed is Landmark kind?new Marker(kind,p):editor.Value.Pin):null;Targets=Picked!=null;
            app.DeskStatus(result==DialogResult.OK?L("Etki kaydedildi.","Effect saved."):L("Etki silindi.","Effect removed."));
            app.DeskChanged();
            if(Picked!=null)SelectTarget(Picked);
        });
    }
}

sealed class FieldEditor:Form
{
    readonly Point at;
    readonly TextBox text=new(){Multiline=true,ScrollBars=ScrollBars.Vertical,MaxLength=600};
    readonly ComboBox type=new(){DropDownStyle=ComboBoxStyle.DropDownList};
    readonly NumericUpDown percent=new(){Maximum=999};
    readonly CheckBox avoid=new(){AutoSize=false};
    readonly CheckBox prefer=new(){AutoSize=false};
    static string L(string tr,string en)=>Ui.English?en:tr;
    internal FieldNote Value=>new FieldNote(at,(FieldKind)type.SelectedIndex,percent.Enabled?(int)percent.Value:0,
        avoid.Enabled&&avoid.Checked,text.Text.Trim()){Prefer=prefer.Enabled&&prefer.Checked&&!avoid.Checked};
    internal FieldEditor(Point p,FieldNote? old,string suggested,FarmProfile? profile=null)
    {
        at=p;Text=L("Alan etkisi","Site effect")+$"   ·   {p.X}, {p.Y}";
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;ShowInTaskbar=false;
        StartPosition=FormStartPosition.CenterParent;BackColor=C("15191a");ForeColor=Ink;ClientSize=new(492,443);
        Font=SystemFonts.MessageBoxFont!;
        void Place(Control c,int x,int y,int width,int height){
            c.SetBounds(x,y,width,height);Controls.Add(c);
        }
        void LabelAt(string s,int x,int y,int width,int h)=>Place(new System.Windows.Forms.Label{Text=s,TextAlign=ContentAlignment.MiddleLeft},x,y,width,h);
        Button Act(string s,int x,int y,int w,DialogResult answer=DialogResult.None){
            var b=new Button{Text=s,FlatStyle=FlatStyle.Flat,DialogResult=answer,BackColor=C("28433e"),ForeColor=Ink};
            Place(b,x,y,w,32);return b;
        }
        LabelAt(L("Oyundaki açıklama ve riskler","In-game description and risks"),18,12,253,32);
        var paste=Act(L("Görsel veya metin yapıştır","Paste image or text"),279,12,195);
        text.AccessibleName=L("Açıklama","Description");Place(text,18,54,456,96);
        foreach(Control input in new Control[]{text,type,percent}){
            input.BackColor=C("263034");input.ForeColor=Ink;
        }
        text.BorderStyle=BorderStyle.FixedSingle;type.FlatStyle=FlatStyle.Flat;
        LabelAt(L("Etki veya zemin","Effect or terrain"),18,158,210,25);
        var terrainLabel=new System.Windows.Forms.Label{ForeColor=Gold,TextAlign=ContentAlignment.MiddleLeft,
            Text=L("Merkez için kapalı alan   ·   5–100 px","Blocked centres   ·   5–100 px")};
        Place(terrainLabel,18,220,456,28);
        var amountLabel=new System.Windows.Forms.Label{TextAlign=ContentAlignment.MiddleLeft};
        Place(amountLabel,344,158,130,25);
        type.AccessibleName=L("Etki","Effect");percent.AccessibleName=L("Artış","Increase");
        foreach(var k in Enum.GetValues<FieldKind>())type.Items.Add(FieldNote.Name(k));
        Place(type,18,186,312,30);Place(percent,344,186,130,30);
        prefer.Text=L("Rotada öncelik ver","Prioritize on route");
        avoid.Text=L("Bu noktadan kaçın","Avoid this point");
        Place(prefer,18,220,211,28);Place(avoid,242,220,232,28);
        var hint=new System.Windows.Forms.Label{ForeColor=Gold,AutoSize=true,MaximumSize=new(432,0)};
        var detail=new Panel{AutoScroll=true,BorderStyle=BorderStyle.FixedSingle,AccessibleName=L("Etki özeti","Effect summary")};
        Place(detail,18,253,456,115);
        // A scrollable label keeps all lines, including multiple risks, accessible.
        detail.Controls.Add(hint);hint.Location=new(7,6);
        hint.TextChanged+=(_,_)=>{detail.AutoScrollPosition=Point.Empty;detail.AccessibleDescription=hint.Text;};
        void Explain(){
            bool terrain=Value.Terrain;
            amountLabel.Text=terrain?L("Yarıçap (px)","Radius (px)"):L("Artış (%)","Increase (%)");
            percent.AccessibleName=amountLabel.Text;
            percent.Enabled=terrain||Value.NeedsPercent;
            terrainLabel.Visible=terrain;avoid.Visible=prefer.Visible=!terrain;
            avoid.Enabled=!terrain;prefer.Enabled=!terrain&&!avoid.Checked;
            if(terrain){
                if(percent.Value==0)percent.Value=24;
                hint.Text=L("Kırmızı taralı alana yeni patlayıcı merkezi konmaz. Patlama alanı bu bölgeye uzanabilir. Yarıçap TAB haritasının pikseliyle ölçülür (5–100).",
                    "New charge centres cannot lie inside the hatched area. Blasts may overlap it. Radius is in TAB map pixels (5–100).");
                return;
            }
            if(!percent.Enabled&&percent.Value!=0)percent.Value=0;
            string risk=FieldNote.Danger(text.Text);
            var field=Value;
            if(risk.Length>0&&!field.Avoid){
                var farm=profile??FarmProfile.Default;
                risk+="\r\n"+(farm.Blocked(field)?
                    L("Risk seçimin bu noktayı rota dışında tutar.","Your risk filter excludes this point."):
                    (field.Risks&farm.Risks)!=0?
                    L("Bu risk dalga puanını düşürür. Engellemek için kaçınmayı seç.","This risk lowers wave scores. Select Avoid to exclude the point."):
                    L("Bu risk seçili değil. Rota bu noktayı kullanabilir.","This risk is not selected. The route may include this point."));
            }
            var additional=field.Additional;
            if(additional.Length>0)risk+= (risk.Length>0?"\r\n":"")+L("Ayrıca  ","Also  ")+string.Join(" · ",additional.Select(f=>f.Title));
            hint.Text=(risk.Length>0?risk+"\r\n":"")+(avoid.Checked?L("Henüz yerleştirilmemiş patlayıcılar bu noktadan kaçınacak.","Future charges will avoid this point."):
                Value.Confirmed!=null?L("Rota bu noktada seçtiğin simgeyi kullanır. Aynı konum iki kez sayılmaz.","The route uses this marker once, replacing the detected type here."):
                Value.Kind is FieldKind.Artifacts or FieldKind.ChestArtifacts?L("Artifact miktarı yalnızca ilgili canavar veya sandıkların puanını artırır.","Artifacts only affect the relevant monster or chest preference."):
                Value.Kind is FieldKind.Corrupt or FieldKind.Coalesce or FieldKind.NoWeapons or FieldKind.NoJewellery or FieldKind.NoArmour?
                    L("Ganimet türünü değiştirebilir. Hedefine göre öncelik ver veya kaçın. Otomatik fiyat eklenmez.","May change drop types. Prefer or avoid for your build. No automatic price added."):
                Value.Kind==FieldKind.RunicFlag?L("Bayrağın yerini oyunda doğrula. Tek hedef olarak sayılır. Değeri Ganimet sekmesinden girilir.","Verify the flag in game. Set its value on the Loot tab."):
                Value.Kind==FieldKind.Logbooks?L("Normal Expedition’da aynı ve sonraki patlamalardaki işaretli runik bayraklara öncelik verir.","Favors marked Runic flags from this blast onward on normal sites."):
                Value.Kind==FieldKind.Radius?L("Sonraki patlamalara yardımcı olması için erken alınır. Gerçek alanı oyunda doğrula.","Prefer early placement for later charges. Check the actual radius in game."):
                Value.Kind==FieldKind.DuplicateRunic?L("Aynı ve sonraki patlamalardaki runik canavarlar dikkate alınır. Tarif fiyatı değişmez.","Counts Runic Monsters from this blast onward. Recipe prices stay unchanged."):
                Value.MonsterWeight>0?L("Aynı ve sonraki patlamalardaki canavar dalgalarına öncelik verir. Yüzdeyi ve riski doğrula.","Prioritizes monster waves from this blast onward. Verify percentage and risk."):
                Value.ChestWeight>0?L("Aynı ve sonraki patlamalardaki sandıklara öncelik verir. Yüzdeyi doğrula.","Prioritizes chests from this blast onward. Check the percentage."):
                prefer.Checked?L("Rota bu noktayı tercih eder. Tahmini fiyat artmaz.","The route will favour this point. Quoted value stays unchanged."):
                field.Risks!=0?L("Ek ödül okunmadı.","No bonus detected."):
                L("Yalnızca not. Artış, eşya fiyatına veya patlama yarıçapına eklenmez.","Note only. No increase to price or blast radius."));
        }
        string analyzed="";
        void LoadData(FieldNote f){
            text.Text=f.Text;analyzed=text.Text;
            type.SelectedIndex=(int)f.Kind;percent.Value=f.Percent;avoid.Checked=f.Avoid;Explain();
        }
        LoadData(old??FieldNote.Parse(p,suggested));
        prefer.Checked=old?.Prefer==true;prefer.Enabled=!Value.Terrain&&!avoid.Checked;
        prefer.CheckedChanged+=(_,_)=>Explain();
        avoid.CheckedChanged+=(_,_)=>prefer.Enabled=!avoid.Checked;
        Explain();
        text.TextChanged+=(_,_)=>Explain();
        text.Leave+=(_,_)=>{
            if(text.Text==analyzed||Value.Terrain)return;
            analyzed=text.Text;
            var f=FieldNote.Parse(p,text.Text);
            // Replacing a tooltip with an unknown effect must not carry
            // the previous reward or percentage over to the new content.
            type.SelectedIndex=(int)f.Kind;percent.Value=f.Percent;
        };
        type.SelectedIndexChanged+=(_,_)=>Explain();percent.ValueChanged+=(_,_)=>Explain();avoid.CheckedChanged+=(_,_)=>Explain();
        paste.Click+=async (_,_)=>{
            try{
                paste.Enabled=false;hint.Text=L("Okunuyor…","Reading…");
                string value;
                if(Clipboard.ContainsImage()){
                    using var image=Clipboard.GetImage()??throw new InvalidDataException();
                    using var bmp=new Bitmap(image);
                    value=await Task.Run(()=>FieldReader.Read(bmp));
                }else value=Clipboard.GetText();
                if(IsDisposed)return;
                if(string.IsNullOrWhiteSpace(value))throw new InvalidDataException();
                LoadData(FieldNote.Parse(p,value) with{Avoid=avoid.Checked});
            }catch{if(!IsDisposed)hint.Text=L("Okunamadı. Yalnızca yazı alanını kopyala veya elle gir.","Could not read. Copy just the tooltip or enter it manually.");}
            finally{if(!IsDisposed)paste.Enabled=true;}
        };
        if(old!=null)Act(L("Sil","Remove"),18,387,79,DialogResult.Yes);
        CancelButton=Act(L("Vazgeç","Cancel"),218,387,96,DialogResult.Cancel);
        var ok=Act(L("Doğrula ve kaydet","Confirm and save"),324,387,150,DialogResult.OK);
        ok.Click+=(_,_)=>{
            if(!paste.Enabled||Value.Terrain&&percent.Value is <5 or >100||!avoid.Checked&&(Value.Kind==FieldKind.Other&&Value.Text.Length==0&&!prefer.Checked||
                Value.NeedsPercent&&Value.Percent==0)){
                DialogResult=DialogResult.None;hint.Text=Value.Terrain?L("Yarıçap 5–100 px olmalı.","Radius must be 5–100 px."):L("Etki türünü ve yüzdeyi kontrol et.","Check the effect type and percentage.");
            }
        };
        // Validation above can veto OK. Close the owned tool only after it ran.
        foreach(var button in Controls.OfType<Button>().Where(b=>b.DialogResult!=DialogResult.None))
            button.Click+=(_,_)=>{if(!Modal&&DialogResult!=DialogResult.None)Close();};
    }
}
