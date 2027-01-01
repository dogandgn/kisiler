using static Kisiler.Style;

namespace Kisiler;

// An observation represents a batch, including dry runs. Each unit is weighted equally.
sealed record LootEntry(string League,bool Regular,string Key,int Count,decimal Total,int Slots=0)
{
    internal static readonly string[] Categories=["waves","flags","currency","rareValue","uniqueValue","waystone","generic","entrance","special","average"];
    internal bool Valid=>League is {Length:>0 and <=128}&&Categories.Contains(Key)&&(Slots==0||Key=="average"&&!Regular&&Slots is >=2 and <=10)&&Count is >0 and <=99999
        &&Total>=0&&Total<=9999m*Count&&decimal.Round(Total,3)==Total;
    internal static (int Units,decimal Mean) Average(IEnumerable<LootEntry> entries){
        int units=0;decimal total=0;
        foreach(var e in entries){units+=e.Count;total+=e.Total;}
        return (units,units>0?decimal.Round(total/units,3,MidpointRounding.AwayFromZero):0);
    }
}

internal sealed partial class FarmSettings
{
    readonly List<LootEntry> history=[];
    void LootInputs(){
        bool regular=app.dig.Map!.Regular;
        string league=app.data.League;
        Group(L("Gerçekleşen ganimet","Observed loot")+"  ·  "+(regular?"Normal":"Grand")+"  ·  "+league);
        LabelAt(page,L("Bir gruptaki adet ve toplam değeri gir. Aynı geliri iki kez sayma. Dalga ve bayraklara tarif fiyatını ekleme.",
            "Enter units and total for one batch. Count each drop once. Exclude recipes from wave and flag loot."),22,y,wide-65,44,Sub,0);y+=48;
        // Reach the input block without paging through every price field.
        var jump=new Button{Name="sampleJump",Text=L("Ganimet geçmişi","Loot history"),TabIndex=page.Controls.Count,
            FlatStyle=FlatStyle.Flat,BackColor=Line,ForeColor=Mint,Cursor=Cursors.Hand};
        jump.FlatAppearance.BorderColor=C("526461");
        Add(page,jump,wide-218,2,168,33);
        string[] keys=[..LootEntry.Categories.Where(numbers.ContainsKey)];
        var kind=Pick("sampleKind",L("Ganimet türü","Reward type"),keys.Select(k=>numbers[k].AccessibleName!).ToArray(),
            L("Bu lig ve Expedition türü için saklanır.","Saved per league and Expedition type."));
        jump.Click+=(_,_)=>{kind.Focus();((Panel)kind.Parent!).ScrollControlIntoView(kind);};
        ComboBox? size=null;
        if(!regular){
            size=Pick("sampleSlots",L("Yenilenen taşın yuvası","Slots before reroll"),
                [L("Genel","General"),..Enumerable.Range(2,9).Select(i=>i.ToString())],
                L("Yalnızca Liquid Verisium sonuçları için.","Only used for Liquid Verisium results."));
            size.SelectedIndex=0;
        }
        Number("sampleCount",L("Adet","Units"),99999);
        Number("sampleTotal",L("Toplam değer","Total value"),999999,true);
        var count=numbers["sampleCount"];var total=numbers["sampleTotal"];
        count.Value=1;
        int span=(wide-48)/3;
        Button Act(int i,string name,string text){
            var b=new Button{Name=name,Text=text,FlatStyle=FlatStyle.Flat,BackColor=i==0?C("254940"):Line,
                ForeColor=i==0?Mint:Light,TabIndex=page.Controls.Count,Cursor=Cursors.Hand};
            b.FlatAppearance.BorderColor=C("526461");Add(page,b,14+i*span,y,span-4,36);return b;
        }
        var add=Act(0,"sampleAdd",L("Ekle ve uygula","Add and apply"));
        var apply=Act(1,"sampleUse",L("Ortalamayı kullan","Use average"));
        var undo=Act(2,"sampleUndo",L("Son kaydı sil","Remove latest"));
        y+=39;
        var info=LabelAt(page,"",18,y,wide-56,51,Mint,0);info.Name="sampleSummary";y+=54;
        string Key()=>keys[kind.SelectedIndex];
        int Slots()=>Key()=="average"&&size is {SelectedIndex:>0}?size.SelectedIndex+1:0;
        bool Match(LootEntry x)=>x.League==league&&x.Regular==regular&&x.Key==Key()&&x.Slots==Slots();
        void UpdateMean(bool use){
            var (units,mean)=LootEntry.Average(history.Where(Match));
            undo.Enabled=apply.Enabled=units>0;
            if(size!=null)size.Enabled=Key()=="average";
            if(use){
                if(Slots()>0){if(units>0)slotHistory!.Checked=true;}
                else numbers[Key()].Value=mean;
            }
            info.ForeColor=Mint;
            string target=Slots()>0?"Liquid Verisium · "+Slots()+L(" yuva"," slots"):kind.Text;
            info.Text=target+Environment.NewLine+(units>0?units+L(" adet"," units")+"  ·  "+mean.ToString("0.###")+" C"+L(" / adet"," / unit"):
                L("Henüz kayıt yok.","No entries yet."))+L("  ·  Kaydet ile sakla.","  ·  Save to keep changes.");
        }
        kind.SelectedIndexChanged+=(_,_)=>UpdateMean(false);kind.SelectedIndex=0;
        if(size!=null)size.SelectedIndexChanged+=(_,_)=>UpdateMean(false);
        add.Click+=(_,_)=>{
            var item=new LootEntry(league,regular,Key(),(int)count.Value,total.Value,Slots());
            if(!item.Valid){
                info.ForeColor=C("ffad8b");info.Text=L("Adet en az 1, ortalama en fazla 9999 C olmalı.","Use at least one unit and at most 9999 C per unit.");return;
            }
            history.Add(item);
            if(history.Count>64)history.RemoveAt(0);
            count.Value=1;total.Value=0;UpdateMean(true);
        };
        apply.Click+=(_,_)=>UpdateMean(true);
        undo.Click+=(_,_)=>{
            int i=history.FindLastIndex(Match);
            if(i<0)return;
            var old=LootEntry.Average(history.Where(Match)).Mean;
            history.RemoveAt(i);UpdateMean(numbers[Key()].Value==old);
        };
        LabelAt(page,L("Son 64 grup saklanır. Yeni haritada istediğin türü seçip ortalamayı uygula. Sıfırla geçmişi silmez.",
            "Keeps the last 64 batches. Reapply a category on a new map. Reset keeps the history."),18,y,wide-56,44,Sub,0);y+=47;
    }
}
