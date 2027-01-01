using static Kisiler.Style;

namespace Kisiler;

// Native controls with a fixed action bar and independent section scroll positions.
internal abstract class FarmDialog:Form
{
    protected static string L(string tr,string en)=>Ui.English?en:tr;
    protected static readonly Color BG=C("15191a"),Line=C("2a3031"),Sub=C("b8c3c0"),Light=C("f3eada");
    readonly Font body,heading,small,bold;
    protected Panel page=new(){AutoScroll=true,TabIndex=1};
    readonly List<(Panel Body,Button Button)> sections=[];
    int current;
    protected void Section(string name,string title){
        if(sections.Count>0){
            page.AutoScrollMinSize=new(0,S(y+6));
            page=new Panel{AutoScroll=true,Visible=false,TabIndex=10};
            Controls.Add(page);
        }
        page.AccessibleName=title;page.TabIndex=10;footer.TabIndex=11;
        page.SetBounds(0,S(115),ClientSize.Width,footer.Top-S(115));
        int i=sections.Count;
        var button=new Button{Name=name,Text=title,FlatStyle=FlatStyle.Flat,Font=bold,TabIndex=i,
            AccessibleName=title,Cursor=Cursors.Hand,UseMnemonic=false};
        button.Click+=(_,_)=>Display(i);
        sections.Add((page,button));Controls.Add(button);y=0;
    }
    protected void CompleteSections(){
        page.AutoScrollMinSize=new(0,S(y+6));
        int span=(wide-32)/sections.Count;
        for(int i=0;i<sections.Count;i++)
            sections[i].Button.SetBounds(S(16+i*span),S(70),S(span-3),S(34));
        Display(0,false);
    }
    protected void Display(int selected,bool focus=true){
        current=selected;page=sections[selected].Body;
        for(int i=0;i<sections.Count;i++){
            var (body,button)=sections[i];bool active=i==selected;
            body.Visible=active;
            button.ForeColor=active?Gold:Sub;
            button.BackColor=active?C("3a3021"):C("1d2324");
            button.FlatAppearance.BorderColor=active?C("ae854c"):C("414440");
            button.AccessibleDescription=active?L("Seçili","Selected"):"";
        }
        if(!focus)return;
        string[] first=sections[selected].Button.Name switch{
            "goalTop"=>["mode"],"mapTop"=>["duplicate","slots","placementRange","globalQty"],
            "tabletTop"=>["adjusted"],"lootTop"=>["cost","waves"],"riskTop"=>["always"],_=>[]};
        var target=first.SelectMany(k=>page.Controls.Find(k,true)).FirstOrDefault(c=>c.CanSelect);
        if(target!=null)SelectField(target);
        else if(!page.SelectNextControl(null,true,true,true,true))SelectField(sections[selected].Button);
    }
    protected void SelectField(Control field){
        // Set the logical focus even while Windows is switching between windows.
        // Never activate the application over the game from a delayed callback.
        ActiveControl=field;
        if(ContainsFocus||ActiveForm==this)field.Focus();
        if(page.Contains(field))page.ScrollControlIntoView(field);
    }
    protected override void OnActivated(EventArgs e){
        base.OnActivated(e);
        if(ActiveControl is {CanFocus:true} currentField&&!currentField.ContainsFocus)currentField.Focus();
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        if(sections.Count==0)return;
        var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var edge=new Pen(C("795c39"),scale);
        using var jewel=new SolidBrush(C("d39746"));
        using var shade=new SolidBrush(C("783d20"));
        Point[] Diamond(int size)=>[new(S(30),S(33-size)),new(S(30+size*3/4),S(33)),
            new(S(30),S(33+size)),new(S(30-size*3/4),S(33))];
        g.FillPolygon(shade,Diamond(14));g.DrawPolygon(edge,Diamond(16));g.FillPolygon(jewel,Diamond(8));
        g.DrawLine(edge,S(16),S(61),S(wide-19),S(61));
    }
    protected readonly Panel footer=new(){TabIndex=2};
    protected readonly float scale;
    protected int S(int x)=>(int)Math.Round(x*scale);
    protected readonly int wide;
    protected int y;
    protected FarmDialog(Control owner,string title,string subtitle,int width,int height)
    {
        Text="Expedition Help   /   "+title;ShowInTaskbar=false;ShowIcon=false;
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;
        AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.CenterParent;
        BackColor=BG;ForeColor=Light;
        var screen=Screen.FromControl(owner).WorkingArea;
        scale=Math.Min(owner.DeviceDpi/96f,Math.Min((screen.Width-38)/552f,(screen.Height-68)/400f));
        wide=Math.Min(width,(int)((screen.Width-38)/scale));
        int high=Math.Min(height,(int)((screen.Height-68)/scale));
        ClientSize=new(S(wide),S(high));
        body=Style.Font(S(14));bold=Style.Font(S(14),true);small=Style.Font(S(13));heading=Style.Font(S(21),true);
        Font=body;
        int inset=this is AtlasDialog?22:56;
        LabelAt(this,title,inset,5,wide-inset-18,30,Gold,2);
        LabelAt(this,subtitle,inset+1,34,wide-inset-19,23,Sub,0);
        Add(this,page,0,74,wide,high-138);
        footer.BackColor=C("202526");Add(this,footer,0,high-64,wide,64);
    }
    protected void Add(Control parent,Control item,int x,int y,int w,int h)
    {
        item.SetBounds(S(x),S(y),S(w),S(h));parent.Controls.Add(item);item.BringToFront();
    }
    protected System.Windows.Forms.Label LabelAt(Control parent,string text,int x,int y,int w,int h,Color color,int face=1,bool right=false)
    {
        var label=new System.Windows.Forms.Label{Text=text,Font=face switch{0=>small,1=>body,2=>heading,_=>bold},ForeColor=color,
            TextAlign=right?ContentAlignment.MiddleRight:ContentAlignment.MiddleLeft,UseMnemonic=false,AutoEllipsis=true};
        Add(parent,label,x,y,w,h);return label;
    }
    protected Button ActionButton(string name,string title,int x,int w,bool primary=false)
    {
        var b=new Button{Name=name,Text=title,Font=bold,FlatStyle=FlatStyle.Flat,
            BackColor=primary?C("254940"):Line,ForeColor=primary?Mint:Light,Cursor=Cursors.Hand};
        b.FlatAppearance.BorderColor=primary?C("528b77"):C("515a59");
        Add(footer,b,x,13,w,38);
        return b;
    }
    protected void Finish(DialogResult result){
        DialogResult=result;
        if(!Modal)Close();
    }
    protected void Cancel(string label,int x){
        var b=ActionButton("cancel",label,x,99);b.DialogResult=DialogResult.Cancel;CancelButton=b;
        b.Click+=(_,_)=>Finish(DialogResult.Cancel);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key)
    {
        if(sections.Count>0&&(key== (Keys.Control|Keys.Tab)||key==(Keys.Control|Keys.Shift|Keys.Tab))){
            Display((current+(key.HasFlag(Keys.Shift)?-1:1)+sections.Count)%sections.Count);return true;
        }
        if(key is Keys.PageDown or Keys.PageUp&&ActiveControl is not ComboBox {DroppedDown:true}){
            int offset=-page.AutoScrollPosition.Y+(key==Keys.PageDown?1:-1)*(page.ClientSize.Height-45);
            page.AutoScrollPosition=new(0,Math.Max(0,offset));return true;
        }
        return base.ProcessCmdKey(ref msg,key);
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if(disposing){body.Dispose();heading.Dispose();bold.Dispose();small.Dispose();}
    }
}

internal sealed partial class FarmSettings:FarmDialog
{
    readonly ComboBox mode;
    readonly CheckBox adept;
    readonly CheckBox? duplicate;
    readonly ComboBox master;
    readonly CheckBox pressure,translations,always,inscriptions,breeding,known;
    readonly CheckBox? adjusted,slotHistory;
    readonly Dictionary<BuildRisk,CheckBox> risks=[];
    readonly Dictionary<string,NumericUpDown> numbers=[];
    ComboBox? slots;
    readonly System.Windows.Forms.Label message;
    readonly Dashboard app;
    internal FarmSettings(Control owner,Dashboard dashboard,int width=720,int height=666):base(owner,L("Farm hedefi","Farming goal"),
        L("Hedef ve riskler bu cihazda saklanır.","Your goal and risks are saved on this device."),width,height)
    {
        app=dashboard;
        Section("goalTop",L("Hedef","Goal"));
        mode=Pick("mode",L("Farm hedefi","Farming goal"),Enum.GetValues<FarmMode>().Select(FarmProfile.Title).ToArray(),
            L("Fiyat, rün, dalga ve sandıkları birlikte değerlendirir.","Balance price, runes, waves and chests."),
            L("Erken rün aktarımı ve güçlü son dalgalar.","Transfer useful runes early to strengthen later waves."),
            L("Bilinen tarif fiyatlarına ve Currency sandıklarına öncelik verir.","Prioritize quoted recipes and Currency chests."),
            L("Wisdom, XP bonusları ve daha çok dalga.","Prioritize Wisdom, experience and additional waves."),
            L("Normal Expedition’da işaretli runik bayraklara öncelik verir.","Prioritize marked Runic flags in normal Expeditions."),
            L("İşaretlediğin tehlikeleri içeren noktalardan kaçınır.","Avoids the risks you select below."));
        Group(L("Ana Atlas ağacı","Main Atlas tree"));
        adept=Toggle("adept",app.Profile.Biome==OceanBiome.None?L("Biyom pasifi","Biome passive"):app.Profile.Biome+" Adept","");
        var adeptRow=(System.Windows.Forms.Label)adept.Tag!;
        adept.Enabled=app.Profile.Biome!=OceanBiome.None;
        if(!adept.Enabled)adept.Visible=false;
        adept.AccessibleDescription=adeptRow.Text=app.Profile.Biome switch{
                OceanBiome.Forest=>L("Forest Adept  ·  +%30 nadir canavar","Forest Adept  ·  +30% rare monsters"),
                OceanBiome.Water=>L("Water Adept  ·  +%20 büyülü canavar","Water Adept  ·  +20% magic monsters"),
                OceanBiome.Mountain=>L("Mountain Adept  ·  +%20 sandık eşya miktarı","Mountain Adept  ·  +20% chest item quantity"),
                OceanBiome.Grass=>L("Grass Adept  ·  +%6 grup büyüklüğü","Grass Adept  ·  +6% pack size"),
                OceanBiome.Desert=>L("Desert Adept  ·  Nadir canavarların ek özellik şansı","Desert Adept  ·  Extra rare monster modifiers"),
                OceanBiome.Swamp=>L("Swamp Adept  ·  Unique canavar bonusu kaydedilir.","Swamp Adept  ·  Records the unique monster bonus."),
                _=>L("Önce Cultivate the Sea biyomunu seç.","Choose a Cultivate the Sea biome first.")
            };
        master=Pick("master",L("Atlas ustası","Atlas master"),[L("Seçilmedi","None"),"Doryani","Jado","Hilda"],
            L("Usta seçerek aşağıdaki pasifi etkinleştir.","Only the active master's checked passive applies."),
            L("Evolutionary Pressure için haritanın mod sayısını gir.","Enter the map mod count for Evolutionary Pressure."),
            L("Partial Translations için gerçekleşen artışı gir.","Enter the actual roll for Partial Translations."),
            L("Tablet çeşitlerini ve nadir canavarları etkiler.","Affects tablet types and rare monsters."));
        pressure=Toggle("pressure","Evolutionary Pressure",L("Her açık mod için %1 nadirlik, %2 etkinlik, %3 ek mod şansı.","Per explicit mod, 1% rarity, 2% effectiveness, 3% extra mod chance."));
        translations=Toggle("translations","Partial Translations",L("Sadece ham tablet değerlerine uygula. Rastgele artış %0–40.","Use only with base tablet rolls. Random bonus of 0–40%."));
        inscriptions=Toggle("inscriptions","Ancient Inscriptions",L("Her farklı tablet türü için açık tablet modlarına +%8.","+8% to explicit tablet mods per distinct tablet type."));
        breeding=Toggle("breeding","Breeding Season",L("+%15 nadir canavar, +%25 ek özellik şansı.","+15% rare monsters, +25% extra modifier chance."));
        Group("Expedition passives");
        known=Toggle("known","Certain runes only","Turn off to score other possible runes with equal odds.");
        known.Text="Enabled";
        string active=app.Profile.Points+"/24     ·     Double or Nothing: "+AtlasTree.TransferLabel(app.Profile)+
            (app.Profile.Investment==Investment.None?"":"     ·     Calculated Investment: "+app.Profile.Investment);
        LabelAt(page,active,24,y,wide-65,37,Mint,0);y+=39;
        int option=AtlasTree.Option(app.Profile,AtlasTree.TransferNode);
        string effect=option==0?"Without this passive, each Remnant passes one Runic Modifier.":
            AtlasTree.Description(AtlasTree.TransferNode,option);
        LabelAt(page,effect,24,y,wide-65,51,Sub,0);y+=53;
        if(app.dig.Map!=null&&!app.Reviewing)Section("mapTop",L("Harita","Map"));
        if(app.dig.Map is {Regular:false}&&!app.Reviewing){
            Group(L("Yalnızca bu Grand Expedition","This Grand Expedition only"));
            duplicate=Toggle("duplicate","Runic Monsters are Duplicated",L("Alan açıklamasında varsa işaretle.","Check only if listed for the area."));
            duplicate.Text=L("Etkin","Active");
        }
        if(app.dig.Map!=null&&!app.Reviewing){
            if(app.dig.Map.Regular)Group(L("Yalnızca bu Expedition","This Expedition only"));
            else{
                slots=Pick("slots",L("Tüm taşlarda en az","Minimum slots on every stone"),
                    [L("Bilinmiyor","Unknown"),"5","6","7"],L("Liquid Verisium önerisi için haritadaki alt sınır.","Map minimum, used for Liquid Verisium advice."));
                Number("doubleChest",L("Sandıkta çift eşya şansı","Double chest contents"),100);
            }
            Group(L("Patlayıcı bonusları · 0 otomatik","Explosive bonuses · 0 for automatic"));
            Number("placementRange",L("Yerleştirme menzili artışı","Explosive Placement Range increase"),100);
            Number("explosiveRadius",L("Patlama yarıçapı artışı","Explosive Radius increase"),100);
            LabelAt(page,L("Haritadaki toplam artışı gir. Otomatik ölçümde son yerleşimler ve yeşil halka kullanılır.",
                "Enter total increases for this map. Auto uses confirmed placements and the green ring."),24,y,wide-65,43,Sub,0);y+=47;
            Group(L("Canavarlar ve eşyalar","Monsters and items"));
            Number("quantity",L("Canavardan eşya miktarı","Monster item quantity"));
            Number("rarity",L("Canavardan eşya nadirliği","Monster item rarity"));
            Number("globalQty",L("Alan · eşya miktarı","Area · item quantity"));
            Number("globalRarity",L("Alan · eşya nadirliği","Area · item rarity"));
            Number("rare",L("Nadir canavar sayısı","Rare monster count"));
            Number("magic",L("Büyülü canavar sayısı","Magic monster count"));
            Number("monsterTier",L("Canavar nadirliği","Monster rarity"));
            Number("effect",L("Canavar etkinliği","Monster effectiveness"));
            Number("pack",L("Grup büyüklüğü","Pack size"));
            Number("chests",L("Sandıkta eşya miktarı","Chest item quantity"));
            Number("mods",L("Doryani · toplam açık mod sayısı","Doryani · total explicit modifier count"),30);
            Section("tabletTop",L("Tablet","Tablet"));
            Group(L("Tablet  ·  değer kaynağı","Tablet  ·  input values"));
            adjusted=Toggle("adjusted",L("Artışlar zaten dahil","Already adjusted"),L("Açıksa Jado veya Hilda artışı bir daha uygulanmaz.","Prevents counting Jado or Hilda twice."));
            adjusted.Text=L("Son değerler","Final totals");
            adjusted.CheckedChanged+=(_,_)=>EnableMaster();
            Number("types",L("Hilda · farklı tablet türü","Hilda · distinct tablet types"),12);
            Number("twins",L("of Twins · runik kopya şansı","of Twins · Runic duplication chance"));
            LabelAt(page,L("Her %100 bir kopya verir. Kalan yüzde bir sonraki kopyanın şansıdır.",
                "Each full 100% gives one copy. The remainder is the chance of another."),24,y,wide-68,40,Sub,0);y+=43;
            Number("tabEffect",L("Canavar etkinliği","Monster effectiveness"));
            Number("tabRare",L("Nadir canavar sayısı","Rare monster count"));
            Number("tabRarity",L("Eşya nadirliği","Item rarity"));
            Number("tabTier",L("Canavar nadirliği","Monster rarity"));
            Number("extra",L("Ek Runic Modifier şansı","Additional Runic Modifier chance"),100);
            if(app.dig.Map.Regular)Number("books",L("Runik canavardan Logbook miktarı","Runic Monster Logbook quantity"));
            Number("tablet",L("Jado · gerçekleşen artış","Jado · actual increase"),40);
            LabelAt(page,L("Son değeri girdiysen yukarıda Son değerler’i seç. Pasif ve + Etki bonuslarını tekrar girme.",
                "Select Final totals for adjusted numbers. Exclude passives and pinned effects."),22,y,wide-62,44,Sub,0);y+=50;
            Section("lootTop",L("Ganimet","Loot"));
            if(!app.dig.Map.Regular){
                Group("Liquid Verisium");
                Number("cost",L("Tek yenileme maliyeti","Cost of one reroll"),9999,true);
                Number("average",L("Yenileme sonrası ortalama tarif","Average recipe after reroll"),9999,true);
                slotHistory=Toggle("slotHistory",L("Yuva sayısına göre yenileme","Rerolls by slot count"),
                    L("Aynı lig ve yuva sayısının ortalamasını önce kullan.","Prefer the same league and slot count over the general average."));
                slotHistory.Text=L("Geçmişi kullan","Use history");
                double cost=RuneAdvice.Cost(new(),app.data);
                string market=cost>0?L("Piyasa ","Market ")+Book.Num(cost)+" C. ":L("Güncel fiyat yok. ","No current price. ");
                LabelAt(page,market+L("Maliyet 0 ise piyasa fiyatı kullanılır. Yenileme önermek için maliyet ve ortalama gerekir.",
                    "Zero cost uses the market. Reroll advice requires both cost and average."),22,y,wide-64,51,Sub,0);y+=53;
            }
            Group(L("Hedef başına ortalama değer","Average per target"));
            Number("waves",L("Dalga başına ganimet","Loot per wave"),9999,true);
            Number("flags",L("Runik bayrak","Runic flag"),9999,true);
            Number("uniqueValue",L("Unique sandığı","Unique chest"),9999,true);
            Number("waystone",L("Waystone sandığı","Waystone chest"),9999,true);
            Number("currency",L("Currency sandığı","Currency chest"),9999,true);
            Number("rareValue",L("Nadir ödül","Rare reward"),9999,true);
            Number("generic",L("Diğer sandıklar","Other chests"),9999,true);
            Number("entrance",L("Yeraltı girişi","Underground entrance"),9999,true);
            Number("special",L("Özel mekanik","Special encounter"),9999,true);
            LabelAt(page,L("0 bıraktığın hedefler standart önceliğini korur. Tahminler yalnızca bu haritada kullanılır ve tarif toplamına eklenmez.",
                "Zero keeps the default priority. Estimates apply to this site only and are separate from recipe prices."),22,y,wide-64,54,Sub,0);y+=56;
        }
        history.AddRange(app.Profile.Observations??[]);
        if(numbers.Count>0) LootInputs();
        Section("riskTop",L("Riskler","Risks"));
        Group(L("Karakterim için tehlikeli","Risks for my character"));
        always=Toggle("always",L("Seçilen risklerden her hedefte kaçın","Always avoid selected risks"),
            L("Kapalıysa yalnız Güvenli hedef engeller. Diğerleri puan düşürür.","Off means only Safe blocks risks. Other goals reduce their score."));
        always.Text=L("Tüm hedefler","All goals");
        int part=(wide-48)/2;
        foreach(var c in FieldNote.Conditions){
            int i=risks.Count;
            var box=new CheckBox{Name="risk"+c.Key,Text=L(c.Tr,c.En),TabIndex=page.Controls.Count,BackColor=C("1d2324"),ForeColor=Light,Padding=new(9,0,4,0)};
            Add(page,box,14+i%2*part,y+i/2*44,part-2,42);risks.Add(c.Key,box);
        }
        y+=44*((risks.Count+1)/2);
        CompleteSections();
        master.SelectedIndexChanged+=(_,_)=>EnableMaster();
        pressure.CheckedChanged+=(_,_)=>EnableMaster();
        translations.CheckedChanged+=(_,_)=>EnableMaster();
        inscriptions.CheckedChanged+=(_,_)=>EnableMaster();
        var reset=ActionButton("reset",L("Sıfırla","Reset"),20,90);
        message=LabelAt(footer,"",120,4,wide-389,56,Sub,0);
        Cancel(L("Vazgeç","Cancel"),wide-257);
        var save=ActionButton("save",L("Kaydet","Save"),wide-150,131,true);AcceptButton=save;
        reset.Click+=(_,_)=>{Set(FarmProfile.Default);SetArea(new());if(duplicate!=null)duplicate.Checked=false;Display(0);page.AutoScrollPosition=Point.Empty;
            message.Text=L("Kaydet ile uygula.","Save to apply.");mode.Focus();};
        save.Click+=(_,_)=>{
            if(!app.ApplyProfile(Read(),duplicate?.Checked,ReadArea())){
                message.ForeColor=C("ffad8b");message.Text=L("Kaydedilemedi. Tekrar dene.","Could not save. Retry.");return;
            }
            Finish(DialogResult.OK);
        };
        Set(app.Profile);SetArea(app.dig.Bonuses);if(duplicate!=null)duplicate.Checked=app.dig.AreaDuplicates;
        message.Text=app.ProfileError?L("Kayıt okunamadı. Kontrol et.","Unreadable file. Check settings."):
            app.dig.LocalTransferOff==true?L("Kaydet, bölge ayarını da günceller.","Save also updates the local override."):
            L("Ctrl+Tab  ·  Sekmeler","Ctrl+Tab  ·  Tabs");
        ActiveControl=mode;
        Shown+=(_,_)=>SelectField(mode);
    }
    void Group(string title){
        LabelAt(page,title,22,y+3,wide-60,32,Gold,3);y+=38;
    }
    System.Windows.Forms.Label Row(string title){
        var bg=new Panel{BackColor=y==0?C("203832"):C("1d2324")};
        Add(page,bg,14,y,wide-48,58);
        LabelAt(bg,title,11,2,wide-262,24,y==0?Mint:Light,3);
        var hint=LabelAt(bg,"",11,23,wide-262,35,Sub,0);
        y+=61;
        return hint;
    }
    ComboBox Pick(string name,string title,string[] items,params string[] hints){
        var hint=Row(title);
        var c=new ComboBox{Name=name,AccessibleName=title,DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,
            BackColor=C("303a3a"),ForeColor=Light,TabIndex=page.Controls.Count};
        c.Items.AddRange(items);
        c.SelectedIndexChanged+=(_,_)=>c.AccessibleDescription=hint.Text=hints[Math.Min(c.SelectedIndex,hints.Length-1)];
        Add(page,c,wide-218,y-45,168,30);return c;
    }
    CheckBox Toggle(string name,string title,string help){
        var hint=Row(title);hint.Text=help;
        var c=new CheckBox{Name=name,Tag=hint,AccessibleName=title,AccessibleDescription=help,
            Text=L("Aldım","Allocated"),AutoSize=false,BackColor=C("1d2324"),ForeColor=Mint,TabIndex=page.Controls.Count};
        Add(page,c,wide-218,y-47,168,30);return c;
    }
    void Number(string key,string title,int max=999,bool money=false){
        var panel=new Panel{BackColor=C("1d2324")};
        Add(page,panel,14,y,wide-48,41);
        LabelAt(panel,title,11,0,wide-252,41,Light);
        var box=new NumericUpDown{Name=key,AccessibleName=title,Minimum=0,Maximum=max,DecimalPlaces=money?3:0,Increment=money?.1m:1m,TabIndex=page.Controls.Count,
            BackColor=C("303a3a"),ForeColor=Mint,TextAlign=HorizontalAlignment.Right,BorderStyle=BorderStyle.FixedSingle};
        // Do not change a roll when scrolling a long settings page.
        box.MouseWheel+=(_,e)=>{if(e is HandledMouseEventArgs a)a.Handled=true;};
        Add(page,box,wide-218,y+9,128,24);
        LabelAt(panel,money?"C":key is "mods" or "types" or "sampleCount"?"":"%",wide-99,0,35,41,Sub);
        numbers.Add(key,box);y+=43;
    }
    void EnableMaster(){
        pressure.Enabled=master.SelectedIndex==(int)AtlasMaster.Doryani;
        translations.Enabled=master.SelectedIndex==(int)AtlasMaster.Jado;
        pressure.Visible=pressure.Enabled;translations.Visible=translations.Enabled;
        if(numbers.TryGetValue("mods",out var m))m.Enabled=pressure.Enabled&&pressure.Checked;
        inscriptions.Enabled=breeding.Enabled=master.SelectedIndex==(int)AtlasMaster.Hilda;
        inscriptions.Visible=breeding.Visible=inscriptions.Enabled;
        if(numbers.TryGetValue("tablet",out var t))t.Enabled=translations.Enabled&&translations.Checked&&adjusted?.Checked!=true;
        if(numbers.TryGetValue("types",out var a))a.Enabled=inscriptions.Enabled&&inscriptions.Checked&&adjusted?.Checked!=true;
    }
    void SetArea(SiteBonuses s){
        if(numbers.Count==0)return;
        if(slots!=null)slots.SelectedIndex=Math.Max(0,s.MinSlots-4);
        void SetValue(string name,decimal value){if(numbers.TryGetValue(name,out var input))input.Value=value;}
        SetValue("placementRange",s.PlacementRange);SetValue("explosiveRadius",s.ExplosiveRadius);
        SetValue("globalQty",s.ItemQuantity);SetValue("globalRarity",s.ItemRarity);
        SetValue("rare",s.RareCount);SetValue("magic",s.MagicCount);SetValue("monsterTier",s.MonsterTier);
        SetValue("tabRarity",s.TabletItemRarity);SetValue("tabEffect",s.TabletEffectiveness);SetValue("tabRare",s.TabletRare);SetValue("tabTier",s.TabletTier);
        if(adjusted!=null)adjusted.Checked=s.AdjustedTablets;
        SetValue("types",s.TabletTypes);SetValue("twins",s.TwinsChance);SetValue("waves",s.WaveValue);SetValue("flags",s.FlagValue);
        SetValue("uniqueValue",s.UniqueValue);SetValue("waystone",s.WaystoneValue);
        SetValue("cost",s.LiquidCost);SetValue("average",s.RollAverage);
        SetValue("currency",s.CurrencyValue);SetValue("rareValue",s.RareValue);SetValue("generic",s.ChestValue);
        SetValue("entrance",s.EntranceValue);SetValue("special",s.SpecialValue);
        SetValue("mods",s.ExplicitMods);SetValue("tablet",s.TabletEffect);SetValue("extra",s.RunicChance);
        SetValue("books",s.Logbooks);SetValue("doubleChest",s.DoubleChest);SetValue("quantity",s.MonsterQuantity);
        SetValue("rarity",s.MonsterRarity);SetValue("pack",s.PackSize);SetValue("effect",s.Effectiveness);SetValue("chests",s.Chests);
        EnableMaster();
    }
    internal SiteBonuses? ReadArea(){
        if(numbers.Count==0)return null;
        int N(string name)=>numbers.TryGetValue(name,out var input)?(int)input.Value:0;
        decimal Money(string name)=>numbers.TryGetValue(name,out var input)?decimal.Round(input.Value,3):0;
        return new(){TabletTypes=N("types"),TwinsChance=N("twins"),AdjustedTablets=adjusted?.Checked==true,
            PlacementRange=N("placementRange"),ExplosiveRadius=N("explosiveRadius"),
            WaveValue=Money("waves"),FlagValue=Money("flags"),UniqueValue=Money("uniqueValue"),WaystoneValue=Money("waystone"),
            ItemQuantity=N("globalQty"),ItemRarity=N("globalRarity"),RareCount=N("rare"),MagicCount=N("magic"),
            MonsterTier=N("monsterTier"),TabletEffectiveness=N("tabEffect"),TabletRare=N("tabRare"),TabletTier=N("tabTier"),TabletItemRarity=N("tabRarity"),
            LiquidCost=Money("cost"),RollAverage=Money("average"),CurrencyValue=Money("currency"),RareValue=Money("rareValue"),
            ChestValue=Money("generic"),EntranceValue=Money("entrance"),SpecialValue=Money("special"),
            MonsterQuantity=N("quantity"),MonsterRarity=N("rarity"),Effectiveness=N("effect"),PackSize=N("pack"),
            Chests=N("chests"),DoubleChest=N("doubleChest"),ExplicitMods=N("mods"),TabletEffect=N("tablet"),
            Logbooks=N("books"),RunicChance=N("extra"),MinSlots=slots is {SelectedIndex:>0}?slots.SelectedIndex+4:0};
    }
    void Set(FarmProfile f){
        master.SelectedIndex=(int)f.Master;pressure.Checked=f.Pressure;translations.Checked=f.Translations;
        if(slotHistory!=null)slotHistory.Checked=f.SlotHistory;
        inscriptions.Checked=f.Inscriptions;breeding.Checked=f.Breeding;known.Checked=f.KnownRunesOnly;
        always.Checked=f.AlwaysBlock;
        foreach(var (risk,box) in risks)box.Checked=(f.Risks&risk)!=0;
        EnableMaster();
        mode.SelectedIndex=(int)f.Mode;adept.Checked=f.BiomeAdept;
    }
    internal FarmProfile Read()=>app.Profile with{
        Mode=(FarmMode)mode.SelectedIndex,BiomeAdept=adept.Checked,Master=(AtlasMaster)master.SelectedIndex,
        Observations=history.Count==0?null:history.SequenceEqual(app.Profile.Observations??[])?app.Profile.Observations:[..history],
        SlotHistory=slotHistory?.Checked??app.Profile.SlotHistory,
        Inscriptions=inscriptions.Checked,Breeding=breeding.Checked,KnownRunesOnly=known.Checked,
        Pressure=pressure.Checked,Translations=translations.Checked,AlwaysBlock=always.Checked,
        Risks=risks.Where(x=>x.Value.Checked).Aggregate(BuildRisk.None,(mask,x)=>mask|x.Key)
    };
}
