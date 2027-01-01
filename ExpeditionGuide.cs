using static Kisiler.Style;

namespace Kisiler;

// Owned for stacking, modeless so the player can follow the steps in the planner.
sealed class ExpeditionGuide : Form
{
    readonly Panel page=new(){AutoScroll=true,TabStop=true,TabIndex=3,Name="instructions"};
    readonly Button[] tabs=new Button[3];
    readonly Button close;
    readonly System.Windows.Forms.Label title=new(){AutoSize=false,ForeColor=Gold};
    readonly System.Windows.Forms.Label footer=new(){AutoSize=false,ForeColor=C("b7c7c2")};
    readonly System.Windows.Forms.Label[] numbers=new System.Windows.Forms.Label[4],headings=new System.Windows.Forms.Label[4],details=new System.Windows.Forms.Label[4];
    readonly Font heading=Style.Font(16,true),body=Style.Font(14),button=Style.Font(13,true),caption=Style.Font(12,true);
    Shortcuts? keys;
    bool english;
    int selected;
    string L(string tr,string en)=>english?en:tr;
    internal ExpeditionGuide(Form owner)
    {
        SuspendLayout();
        AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.Sizable;
        ShowInTaskbar=false;MinimizeBox=false;MaximizeBox=false;
        StartPosition=FormStartPosition.Manual;
        BackColor=C("121516");ForeColor=C("f3eada");
        Icon=owner.Icon;
        var work=Screen.FromControl(owner).WorkingArea;
        MinimumSize=new(360,340);
        ClientSize=new(Math.Min(602,work.Width-48),Math.Min(526,work.Height-65));
        Location=new(Math.Clamp(owner.Left+(owner.Width-Width)/2,work.Left,Math.Max(work.Left,work.Right-Width)),
            Math.Clamp(owner.Top+(owner.Height-Height)/2,work.Top,Math.Max(work.Top,work.Bottom-Height)));
        title.Font=caption;footer.Font=body;
        Controls.AddRange([title,page,footer]);
        Button Make(string name,int index){
            var b=new Button{Name=name,TabIndex=index,Font=button,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,
                Margin=Padding.Empty,UseVisualStyleBackColor=false,BackColor=C("262b2b"),ForeColor=ForeColor};
            b.FlatAppearance.BorderColor=C("494d49");b.FlatAppearance.MouseOverBackColor=C("40504b");
            Controls.Add(b);return b;
        }
        for(int i=0;i<tabs.Length;i++){
            int index=i;
            tabs[i]=Make("topic"+i,i);tabs[i].Click+=(_,_)=>OpenPage(index);
        }
        close=Make("close",4);close.Click+=(_,_)=>Close();CancelButton=close;
        page.BackColor=C("1c2021");
        for(int i=0;i<4;i++){
            numbers[i]=new(){Font=button,ForeColor=Gold,Text="0"+(i+1)};
            headings[i]=new(){Font=heading,ForeColor=C("8be1bf")};
            details[i]=new(){Font=body,ForeColor=ForeColor};
            foreach(var label in new[]{numbers[i],headings[i],details[i]}){
                label.UseMnemonic=false;label.AutoSize=false;page.Controls.Add(label);
            }
        }
        RefreshGuide();
        ClientSizeChanged+=(_,_)=>FitPage();
        ResumeLayout();
    }
    internal void RefreshGuide()
    {
        if(IsDisposed||Disposing||keys==Shortcuts.Current&&english==Ui.English)return;
        keys=Shortcuts.Current;english=Ui.English;
        Text="Expedition Help   /   "+L("Nasıl kullanılır?","How to use");
        title.Text=L("EXPEDITION   /   KULLANIM REHBERİ","EXPEDITION   /   FIELD GUIDE");
        tabs[0].Text=L("Başlangıç","Quick start");
        tabs[1].Text=L("Rota","Route");
        tabs[2].Text=L("Sorunlar","Troubleshoot");
        close.Text=L("Kapat","Close");
        OpenPage(selected);
    }
    void OpenPage(int index)
    {
        selected=index;
        for(int i=0;i<tabs.Length;i++){
            var b=tabs[i];
            b.ForeColor=i==index?C("8be1bf"):ForeColor;
            b.BackColor=i==index?C("254940"):C("262b2b");
            b.FlatAppearance.BorderColor=i==index?C("619782"):C("494d49");
            b.AccessibleName=b.Text+(i==index?L(" · seçili"," · selected"):"");
        }
        var k=Shortcuts.Current;
        page.AccessibleName=tabs[index].Text;
        page.AutoScrollPosition=Point.Empty;
        void Step(int n,string tr,string en,string trText,string enText){
            headings[n].Text=L(tr,en);details[n].Text=L(trText,enText);
        }
        switch(index){
            case 0:
                Step(0,"TAB haritasını tara","Scan the TAB map",
                    $"Oyunda TAB ile haritayı aç. Detonator, mavi taşlar ve patlayıcı sayacı görünürken {k.MapName} tuşuna bas. Önizlemeye dönmek için {k.ClearName} kullan.",
                    $"Open the map with TAB in game. Press {k.MapName} with the Detonator, blue stones and charge counter visible. Press {k.ClearName} to review the map.");
                Step(1,"Konumları onayla","Confirm the positions",
                    $"İki alan varsa A veya B’yi seç. Başlangıcı ve R numaralarını kontrol et. Haritayı onayla düğmesini veya {k.ConfirmName} tuşunu kullan.",
                    $"If two sites appear, choose A or B. Check the start and numbered stones. Click Confirm map or press {k.ConfirmName}.");
                Step(2,"Her taşın kitabını kaydet","Record each book",
                    $"Taşın Runeshape Combinations kitabını açıp {k.ScanName} tuşuna bas. Fiyatlar oyunda görünür. Eksikler listesindeki her taş için tekrarla. Son kitapla rota hesaplanır.",
                    $"Open each stone’s Runeshape Combinations book and press {k.ScanName}. Prices appear in game. Check Missing and repeat until the last book starts route planning.");
                Step(3,"Rotayı takip et","Follow the route",
                    "Önerilen tarifleri incele ve oyunda kendin seç. Haritada göster’e basıp oyunda TAB’ı aç. Patlayıcıları sırayla yerleştirirken yeşil alanı kontrol et.",
                    "Review the recipes and select them yourself in game. Click Show on map and open TAB in game. Check the green area as you place each charge in order.");
                break;
            case 1:
                Step(0,"Pasifleri ve hedefi ayarla","Set passives and goal",
                    "Exp passives ile oyundaki seçimlerini kaydet. Tam görünümde Ctrl+G ile farm hedefini, harita ve tablet bonuslarını, karakter risklerini ayarla.",
                    "Match Exp passives to your in-game tree. In full view use Ctrl+G for the farming goal, map and tablet bonuses, and character risks.");
                Step(1,"İşaret ve etkileri kontrol et","Check markers and effects",
                    $"İşaretler’de sandık ve girişleri incele. Bir yer etkisini eklemek için açıklaması açıkken {k.ScanName} tuşuna bas. Planlayıcıdaki konuma sağ tıklayıp metni ve riskleri doğrula.",
                    $"Check chests and entrances in Markers. Press {k.ScanName} with a ground effect tooltip visible. Right-click its position on the planner to verify the text and risks.");
                Step(2,"Tarifleri karşılaştır","Compare recipes",
                    "Bir taşa tıklayıp tarif seç. Zorunlu veya Rotadan çıkar ile planı değiştir. Karşılaştır’da seçenekleri incele. Fiyat toplamı yalnızca fiyatı bilinen tarifleri içerir.",
                    "Click a stone to choose a recipe. Use Require or Exclude to adjust the plan. Review alternatives with Compare. The total only includes priced recipes.");
                Step(3,"Renkleri takip et","Read the colours",
                    "Mavi yerleştirildi, sarı sıradaki, yeşil kalan plan. Bağlantı adımı uzaktaki hedefe ulaşır. Yerleştirirken rota sabit kalır. Yeni plan için Yeniden hesapla’yı kullan.",
                    "Blue means placed, yellow is next, green is planned. A link reaches a distant target. Placement keeps the route fixed. Choose Recalculate for a new plan.");
                break;
            default:
                Step(0,"Harita eksik görünüyor","Map looks incomplete",
                    $"TAB’da alanı ortala, sayaç ve Detonator’ı görünür tut. Harita sabitken {k.MapName} ile tekrar tara. Yeni harita kayıtlı alanları siler.",
                    $"Centre the area on TAB with the counter and Detonator visible. Hold still and rescan with {k.MapName}. New map clears saved sites.");
                Step(1,"Kitap okunamadı veya bekliyor","Unreadable or pending book",
                    $"Yazıları örten sohbeti kapatıp {k.ScanName} ile tekrar tara. Kitap bekliyorsa doğru R numarasını seçip Eşleştir’e bas. Yanlış kaydı Taşı düzelt ile boş bir taşa taşı.",
                    $"Hide chat covering the rows and rescan with {k.ScanName}. For a pending book, select its R number and click Assign. Move an incorrect record to a free stone with Reassign.");
                Step(2,"Verisium sonrası kitap değişti","Book changed after Verisium",
                    $"Yeni kitabı {k.ScanName} ile tara. Taş numarasını kontrol edip güncellemeyi {k.ConfirmName} ile onayla. İptal eski kaydı korur.",
                    $"Rescan the new book with {k.ScanName}. Check the stone number before confirming the update with {k.ConfirmName}. Cancel keeps the original.");
                Step(3,"Oyunda rota görünmüyor","Route missing in game",
                    $"Eksikler’i kontrol et. Rota hazırsa Haritada göster’i aç. {k.ClearName} ile fiyatları kapatıp TAB’da sayaç ve son noktaları göster. Konum doğrulanana kadar bekle.",
                    $"Check Missing first. Once ready, select Show on map. Close prices with {k.ClearName}, then show TAB with the counter and last charges visible. Wait for alignment.");
                break;
        }
        footer.Text=L($"{k.ClearName}  ·  Fiyatı kapat veya planlayıcıya dön",$"{k.ClearName}  ·  Clear prices or return to the planner");
        FitPage();
    }
    void FitPage()
    {
        int w=ClientSize.Width,h=ClientSize.Height;
        title.SetBounds(16,7,w-32,25);
        for(int i=0;i<tabs.Length;i++)tabs[i].SetBounds(14+i*(w-21)/3,38,(w-21)/3-7,34);
        close.SetBounds(w-106,h-45,92,32);
        footer.SetBounds(16,h-51,w-130,44);
        page.SuspendLayout();
        page.AutoScrollPosition=Point.Empty;
        page.SetBounds(14,84,w-28,h-141);
        int y=14,width=page.Width-60-SystemInformation.VerticalScrollBarWidth;
        for(int i=0;i<4;i++){
            numbers[i].SetBounds(13,y+2,28,22);
            void Row(System.Windows.Forms.Label line,int gap){
                int height=TextRenderer.MeasureText(line.Text,line.Font,new(width,0),
                    TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+2;
                line.SetBounds(43,y,width,height);y+=height+gap;
            }
            Row(headings[i],3);Row(details[i],15);
        }
        page.AutoScrollMinSize=new(0,y);
        page.ResumeLayout();
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key)
    {
        if(key is (Keys.Control|Keys.Tab) or (Keys.Control|Keys.Shift|Keys.Tab)){
            OpenPage((selected+(key.HasFlag(Keys.Shift)?2:1))%3);tabs[selected].Focus();return true;
        }
        if(key is Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End or Keys.Up or Keys.Down){
            int delta=key switch{Keys.Home=>-10000,Keys.End=>10000,Keys.Up=>-30,Keys.Down=>30,
                Keys.PageUp=>24-page.Height,_=>page.Height-24};
            page.AutoScrollPosition=new(0,Math.Clamp(-page.AutoScrollPosition.Y+delta,0,
                Math.Max(0,page.AutoScrollMinSize.Height-page.ClientSize.Height)));
            return true;
        }
        return base.ProcessCmdKey(ref msg,key);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing){heading.Dispose();body.Dispose();button.Dispose();caption.Dispose();}
        base.Dispose(disposing);
    }
}
