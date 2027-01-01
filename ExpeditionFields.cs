using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.RegularExpressions;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
namespace Kisiler;

// Append only. Existing journals persist these values by number.
enum FieldKind { Other,Experience,MonsterQuantity,MonsterRarity,ChestQuantity,ChestRarity,Logbooks,Artifacts,Radius,
    PackSize,RareCount,MagicCount,DuplicateRunic,RunicFlag,Effectiveness,RareAndMagic,Sentry,Tomb,ChestArtifacts,ConfirmedChest,Currency,Entrance,Special,RareChest,BlockedGround,
    MissingLife,Coalesce,Corrupt,NoWeapons,NoArmour,NoJewellery,UniqueChest,WaystoneChest }

sealed partial record FieldNote(Point At,FieldKind Kind,int Percent,bool Avoid,string Text)
{
    public bool Prefer {get;init;}
    internal bool Terrain=>Kind==FieldKind.BlockedGround;
    internal double ZoneRadius=>Percent>0?Math.Clamp(Percent,5,100)/DigPlanner.RadiusX:.8;
    internal Marker Pin=>new(Landmark.Field,At);
    internal static bool Chest(Landmark k)=>k is Landmark.Mystery or Landmark.Currency or Landmark.Rare or Landmark.Waystone or Landmark.Unique;
    // Relative preferences per recipient. Never multiply a recipe or a currency
    // quote by a loot modifier. An unconfirmed radius has no geometric effect.
    internal Landmark? Confirmed=>Kind switch{
        FieldKind.ConfirmedChest=>Landmark.Mystery,FieldKind.Currency=>Landmark.Currency,
        FieldKind.UniqueChest=>Landmark.Unique,FieldKind.WaystoneChest=>Landmark.Waystone,
        FieldKind.Entrance=>Landmark.Light,FieldKind.Special=>Landmark.Special,FieldKind.RareChest=>Landmark.Rare,_=>null};
    internal bool NeedsPercent=>!Terrain&&Confirmed==null&&Kind is not (FieldKind.Other or FieldKind.Radius or FieldKind.DuplicateRunic or FieldKind.RunicFlag or FieldKind.Sentry or FieldKind.Tomb or FieldKind.NoWeapons or FieldKind.NoArmour or FieldKind.NoJewellery);
    // A confirmed flag is one location, not one extra recipe or a known wave count.
    internal double TargetValue(bool regular)=>Avoid?0:(Prefer?1:0)+(Kind==FieldKind.RunicFlag?(regular?.55:.23):0);
    internal double WaveWeight=>Kind==FieldKind.Logbooks?0:MonsterWeight;
    internal double FlagWeight(bool regular)=>Kind==FieldKind.Logbooks&&!regular?0:MonsterWeight;
    internal double MonsterWeight=>Kind==FieldKind.DuplicateRunic?.16:Math.Min(.18,Percent*(Kind switch{
        FieldKind.MissingLife=>.0004,FieldKind.Experience=>.00065,FieldKind.MonsterQuantity=>.003,
        FieldKind.PackSize=>.0025,FieldKind.RareCount=>.0015,FieldKind.MagicCount=>.0008,
        FieldKind.Effectiveness=>.003,FieldKind.RareAndMagic=>.0023,
        FieldKind.MonsterRarity=>.001,FieldKind.Logbooks=>.0015,_=>0d}));
    internal double ChestWeight=>Math.Min(.20,Percent*(Kind switch{
        FieldKind.ChestQuantity=>.004,FieldKind.ChestRarity=>.0015,_=>0d}));
    internal static string Name(FieldKind kind)=>kind switch{
        FieldKind.UniqueChest=>Ui.English?"Unique chest":"Unique sandığı",
        FieldKind.WaystoneChest=>Ui.English?"Waystone chest":"Waystone sandığı",
        FieldKind.MissingLife=>Ui.English?"Missing life on spawn":"Eksik canla doğma",
        FieldKind.Coalesce=>Ui.English?"Coalesce Corruption":"Corruption birikimi",
        FieldKind.Corrupt=>Ui.English?"Corrupted item chance":"Corrupted eşya şansı",
        FieldKind.NoWeapons=>Ui.English?"Replace weapons":"Silah yerine diğer eşya",
        FieldKind.NoArmour=>Ui.English?"Replace armour":"Zırh yerine diğer eşya",
        FieldKind.NoJewellery=>Ui.English?"Replace jewellery":"Takı yerine diğer eşya",
        FieldKind.BlockedGround=>Ui.English?"Blocked ground":"Yerleştirilemez zemin",
        FieldKind.ConfirmedChest=>Ui.English?"Confirmed chest":"Doğrulanan sandık",
        FieldKind.Currency=>"Currency",FieldKind.RareChest=>Ui.English?"Rare reward":"Nadir ödül",
        FieldKind.Entrance=>Ui.English?"Underground entrance":"Yeraltı girişi",
        FieldKind.Special=>Ui.English?"Special encounter":"Özel mekanik",
        FieldKind.Sentry=>"Verisium Sentry",FieldKind.Tomb=>"Tomb of the Fallen Knight",
        FieldKind.Experience=>"XP",FieldKind.MonsterQuantity=>Ui.English?"Monster quantity":"Canavar · miktar",
        FieldKind.MonsterRarity=>Ui.English?"Monster rarity":"Canavar · nadirlik",
        FieldKind.ChestQuantity=>Ui.English?"Chest quantity":"Sandık · miktar",
        FieldKind.ChestRarity=>Ui.English?"Chest rarity":"Sandık · nadirlik",
        FieldKind.Logbooks=>"Logbook",FieldKind.Artifacts=>Ui.English?"Artifact · monsters":"Artifact · canavar",FieldKind.ChestArtifacts=>Ui.English?"Artifact · chests":"Artifact · sandık",FieldKind.Radius=>Ui.English?"Blast radius":"Patlama alanı",
        FieldKind.PackSize=>Ui.English?"Pack size":"Grup büyüklüğü",
        FieldKind.RareCount=>Ui.English?"Rare monster count":"Nadir canavar sayısı",
        FieldKind.MagicCount=>Ui.English?"Magic monster count":"Büyülü canavar sayısı",
        FieldKind.DuplicateRunic=>Ui.English?"Duplicated Runic Monsters":"Runik canavar kopyası",
        FieldKind.RunicFlag=>Ui.English?"Runic Monster flag":"Runik canavar bayrağı",
        FieldKind.Effectiveness=>Ui.English?"Monster effectiveness":"Canavar etkinliği",
        FieldKind.RareAndMagic=>Ui.English?"Rare and magic monster count":"Nadir ve büyülü canavar sayısı",
        _=>Ui.English?"Note":"Not"
    };
    internal string Title=>(Avoid?(Ui.English?"Avoid · ":"Kaçın · "):Prefer?"★ ":"")+Name(Kind)+(NeedsPercent&&Percent>0?" +"+Percent+"%":"");
    internal static string Danger(string text)
    {
        string s=RiskText(text);
        var immunity=Regex.Match(s,@"\bmonsters\s+are\s+immune\s+to\s+(physical|fire|cold|lightning|chaos)\s+damage\b");
        var extra=Regex.Match(s,@"(?<![\d.,])([1-9]\d{0,2})\s*%\s+of\s+damage\s+as\s+extra\s+(fire|cold|lightning|chaos)\b");
        var mask=FindRisks(text);
        if(mask==0)return "";
        string Element(string name)=>Ui.English?name:name switch{
            "fire"=>"ateş","cold"=>"soğuk","lightning"=>"yıldırım","physical"=>"fiziksel",_=>"kaos"};
        List<string> warnings=[];
        if(immunity.Success){
            string element=Element(immunity.Groups[1].Value);
            warnings.Add(Ui.English?$"immune to {element} damage":$"{element} hasarına bağışık");
        }
        if(extra.Success&&(mask&BuildRisk.Extra)!=0){
            string element=Element(extra.Groups[2].Value);
            warnings.Add(Ui.English?$"{extra.Groups[1].Value}% extra {element} damage":$"%{extra.Groups[1].Value} ek {element} hasarı");
        }
        foreach(var c in Conditions)
            if((mask&c.Key)!=0&&!(extra.Success&&c.Key==BuildRisk.Extra)&&
                !(immunity.Success&&c.Key<=BuildRisk.Chaos&&string.Equals(c.Key.ToString(),immunity.Groups[1].Value,StringComparison.OrdinalIgnoreCase)))
                warnings.Add(Ui.English?c.En:c.Tr);
        return "Risk · "+string.Join(" · ",warnings);
    }
    internal string Summary(Expedition e)
    {
        if(Terrain)return (Ui.English?"Charge centres excluded · ":"Patlayıcı merkezi konulmaz · ")+Book.Num(ZoneRadius*DigPlanner.RadiusX)+" px";
        string risk=Danger(Text);
        string prefix=risk.Length>0?risk+" · ":"";
        if(Additional.Length>0)prefix+=string.Join(" · ",Additional.Select(x=>x.Title))+" · ";
        if(MapSymbols.Step(e,At) is int first&&e.Plan is {} plan){
            if(e.Farm.Blocked(this))return prefix+(Ui.English?"Already covered. Check risk.":"Zaten kapsandı. Riski kontrol et.");
            if(Kind==FieldKind.Logbooks){
                if(e.Map?.Regular!=true)return prefix+(Ui.English?"Only scored on normal sites":"Yalnızca normal Expedition’da puanlanır");
                int flags=e.Fields.Count(f=>!f.Avoid&&f.Kind==FieldKind.RunicFlag&&MapSymbols.Step(e,f.At)>=first);
                return prefix+flags+(Ui.English?" marked Runic flags":" işaretli runik bayrak");
            }
            if(MonsterWeight>0||Kind==FieldKind.Artifacts){
                int waves=plan.Decisions.Where(d=>d.Charge>=first).Sum(d=>d.Waves);
                return prefix+waves+(Ui.English?" potential waves":" olası dalga");
            }
            if(ChestWeight>0||Kind==FieldKind.ChestArtifacts){
                int chests=e.RouteMarks.Count(m=>Chest(m.Kind)&&MapSymbols.Step(e,m.P)>=first);
                return prefix+chests+(Ui.English?" potential chests":" olası sandık");
            }
        }
        return prefix.Length>0?prefix.TrimEnd(' ','·'):Text.ReplaceLineEndings(" ");
    }
    internal static FieldNote Parse(Point p,string text)
    {
        var kind=FieldKind.Other;
        var trimmed=text.Trim().ReplaceLineEndings("\r\n");if(trimmed.Length>600)trimmed=trimmed[..600];
        string normalized=Regex.Replace(trimmed.Replace('İ','I').Replace('ı','i').ToLowerInvariant(),@"\s+"," ")
            .Replace("quantiiy","quantity").Replace("artifact5","artifacts").Replace("8y monsters","by monsters")
            .Replace("oroppeo monsters","dropped by monsters").Replace("oroppeo ey monsters","dropped by monsters");
        // Require the percentage belonging to the reward clause. Damage,
        // resistances and unrelated numbers often precede the actual reward.
        var hit=Regex.Match(normalized,@"(?<![\d.,])(\d{1,3})\s*%\s*increased\s+(experience|(?:monster )?effectiveness(?! of\b)|pack size|number of (?:rare and magic|magic and rare|rare|magic) monsters|(?:quantity|rarity) of items (?:dropped by (?:runic )?monsters|found in (?:excavated )?chests)|quantity of expedition logbooks dropped by runic monsters|quantity of artifacts (?:dropped by monsters|found in (?:excavated )?chests))\b");
        int percent=0;
        if(hit.Success){
            percent=int.Parse(hit.Groups[1].Value);
            var clause=hit.Groups[2].Value;
            bool chest=clause.EndsWith("chests"),quantity=clause.StartsWith("quantity");
            kind=clause.EndsWith("effectiveness")?FieldKind.Effectiveness:
                clause.Contains(" and ")?FieldKind.RareAndMagic:clause=="pack size"?FieldKind.PackSize:
                clause=="number of rare monsters"?FieldKind.RareCount:
                clause=="number of magic monsters"?FieldKind.MagicCount:
                clause=="experience"?FieldKind.Experience:clause.Contains("artifacts")?(chest?FieldKind.ChestArtifacts:FieldKind.Artifacts):
                clause.Contains("logbooks")?FieldKind.Logbooks:chest?
                    quantity?FieldKind.ChestQuantity:FieldKind.ChestRarity:
                    quantity?FieldKind.MonsterQuantity:FieldKind.MonsterRarity;
            if(kind is FieldKind.RareCount or FieldKind.MagicCount){
                string other=kind==FieldKind.RareCount?"magic":"rare";
                if(Regex.IsMatch(normalized,$@"(?<![\d.,]){percent}\s*%\s*increased number of {other} monsters\b"))
                    kind=FieldKind.RareAndMagic;
            }
        }else if(Regex.Match(normalized,@"(?:additional |have \+?)(\d{1,3})\s*% (of life missing|chance to coalesce corruption|chance to be corrupted)\b") is {Success:true} effect){
            percent=int.Parse(effect.Groups[1].Value);
            kind=effect.Groups[2].Value switch{
                "of life missing"=>FieldKind.MissingLife,
                "chance to coalesce corruption"=>FieldKind.Coalesce,
                _=>FieldKind.Corrupt};
        }else if(Regex.Match(normalized,@"runic monsters drop other items instead of (weapons|armour|jewellery)\b") is {Success:true} swap){
            kind=swap.Groups[1].Value switch{
                "weapons"=>FieldKind.NoWeapons,"armour"=>FieldKind.NoArmour,_=>FieldKind.NoJewellery};
        }else if(normalized.Contains("runic monsters are duplicated"))kind=FieldKind.DuplicateRunic;
        else if(normalized.Contains("tomb of the fallen knight"))kind=FieldKind.Tomb;
        else if(normalized.Contains("verisium sentry"))kind=FieldKind.Sentry;
        else if(normalized.Contains("subsequent explosives have a larger detonation radius")||normalized.Contains("oil derrick"))kind=FieldKind.Radius;
        return new(p,kind,percent,false,trimmed);
    }
}

static class FieldReader
{
    // Read only the supplied tooltip. Never save or upload a whole game frame.
    internal static string Read(Bitmap image)
    {
        if(image.Width is <80 or >2600||image.Height is <12 or >850)return "";
        string text=Recognize(image,4,false);
        // A clear pale reward is not evidence that the darker penalty was read.
        // Look for rows of saturated blue letters, never infer a risk from
        // colour alone. Only retry this small strip on an explicit read.
        if(FieldNote.Parse(default,text).Risks==0){
            int top=-1,bottom=-1,minX=image.Width,maxX=0;
            for(int y=0;y<image.Height;y++){
                int blue=0,lo=image.Width,hi=0;
                for(int x=0;x<image.Width;x++){
                    var c=image.GetPixel(x,y);
                    if(c.B>91&&c.B>c.G+47&&c.B>c.R+35){blue++;lo=Math.Min(lo,x);hi=x;}
                }
                if(blue<Math.Max(6,image.Width/40))continue;
                minX=Math.Min(minX,lo);maxX=Math.Max(maxX,hi);
                if(top<0)top=y;
                bottom=y;
            }
            if(top>=0&&bottom-top is >=3 and <=150){
                var box=Rectangle.Intersect(new(Point.Empty,image.Size),new(minX-6,top-2,maxX-minX+13,bottom-top+5));
                using var line=image.Clone(box,image.PixelFormat);
                var risk=Recognize(line,5,false,true);
                if(FieldNote.Parse(default,risk) is {Risks:not BuildRisk.None,Kind:FieldKind.Other})
                    text=risk+"\n"+text;
            }
        }
        if(FieldNote.Parse(default,text).Kind!=FieldKind.Other)return text;
        // A high-contrast second pass isolates the pale reward row from
        // the adjacent risk line and the ornamental frame.
        int first=-1,last=-1;
        for(int y=0;y<image.Height;y++){
            int count=0;
            for(int x=0;x<image.Width;x++){
                var c=image.GetPixel(x,y);
                if(c.B>=145&&c.G>120&&c.B>c.R+15)count++;
            }
            if(count>image.Width/16){
                if(y-last>4||first<0)first=y;
                last=y;
            }
        }
        if(first<0||last-first<4)return text;
        int left=image.Width,right=0;
        for(int y=first;y<=last;y++)
        for(int x=0;x<image.Width;x++){
            var c=image.GetPixel(x,y);
            if(c.B<145||c.G<=120||c.B<=c.R+15)continue;
            left=Math.Min(left,x);right=Math.Max(right,x);
        }
        var area=Rectangle.Intersect(new(Point.Empty,image.Size),new(left-7,first-6,right-left+15,last-first+14));
        using var band=image.Clone(area,image.PixelFormat);
        string extra=Recognize(band,4,true);
        if(FieldNote.Parse(default,extra).Kind==FieldKind.Other)return text;
        // Replace a partial reward when its clearer second read is ready,
        // but never drop a penalty split across the final two lines.
        int lastLine=text.LastIndexOf('\n');
        if(lastLine>=0&&Regex.IsMatch(text[(lastLine+1)..],@"increased|quantity|rarity|artifacts",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)){
            var prefix=text[..lastLine];
            if(FieldNote.Parse(default,prefix).Risks==FieldNote.Parse(default,text).Risks)text=prefix;
        }
        return text+"\n"+extra;
    }
    static string Recognize(Bitmap image,int mult,bool threshold,bool blueOnly=false)
    {
        if(image.Width is <80 or >2600||image.Height is <12 or >850)return "";
        int factor=Math.Min(mult,Math.Min(3600/image.Width,3000/image.Height));
        int w=image.Width*factor+32,h=image.Height*factor+32;
        var engine=OcrEngine.TryCreateFromLanguage(new Language("en-US"))??OcrEngine.TryCreateFromUserProfileLanguages()
            ??OcrEngine.AvailableRecognizerLanguages.Select(OcrEngine.TryCreateFromLanguage).FirstOrDefault();
        if(engine==null||w>OcrEngine.MaxImageDimension||h>OcrEngine.MaxImageDimension)return "";
        byte[] pixels=new byte[w*h];Array.Fill(pixels,(byte)255);
        for(int y=0;y<image.Height;y++)
        for(int x=0;x<image.Width;x++){
            var c=image.GetPixel(x,y);
            // Pale blue and deep blue lines must both survive the dark background.
            byte value=(byte)Math.Clamp(345-(Math.Max(c.G,c.B)*2),0,255);
            if(blueOnly){
                // Boost low-luminance blue strokes and retain their faint
                // antialiased edges instead of binarising their outline.
                int blue=c.B;
                if(blue<=128&&blue>c.G*1.4+21&&blue>c.R*1.4+16)blue*=2;
                value=(byte)Math.Clamp(345-2*blue,0,255);
            }
            if(threshold)value=(byte)(Math.Max(c.G,c.B)>123?0:255);
            for(int row=0;row<factor;row++)Array.Fill(pixels,value,(16+factor*y+row)*w+16+factor*x,factor);
        }
        using var sb=new SoftwareBitmap(BitmapPixelFormat.Gray8,w,h,BitmapAlphaMode.Ignore);
        sb.CopyFromBuffer(pixels.AsBuffer());
        var raw=string.Join("\n",engine.RecognizeAsync(sb).AsTask().GetAwaiter().GetResult().Lines.Select(l=>l.Text));
        return raw.Replace('İ','I').Replace('ı','i').Replace("G41N ","GAIN ").Replace("DAM4GE","DAMAGE").Replace("8Y MONSTERS","BY MONSTERS")
            .Replace("OROPPEO MONSTERS","DROPPED BY MONSTERS").Replace("OlL DERRICK","OIL DERRICK");
    }
}

sealed partial class Vision
{
    internal string ReadFieldPanel(Bitmap frame)
    {
        // Find broad dark bands with several lines of blue text. Run OCR
        // only after a price miss, never on the tracking timer.
        int min=S(240),max=S(810),stride=S(4);
        List<Rectangle> bands=[];
        for(int y=S(12);y<H-S(15);y+=stride){
            int left=0,bright=0;
            for(int x=0;x<W;x+=2){
                int c=rgb[y*W+x],g=G(c),r=c>>16&255,b=c&255;
                if(r<65&&g<65&&b<76||b>r+6&&b>=g){
                    if(b>135&&g>60)bright++;
                    continue;
                }
                if(bright>=4&&x-left>=min&&x-left<max){
                    int i=bands.FindIndex(a=>y-a.Bottom<S(32)&&Math.Abs(a.Left-left)<S(55)&&Math.Abs(a.Right-x)<S(55));
                    var band=new Rectangle(left,y,x-left,stride);
                    if(i<0)bands.Add(band);else bands[i]=Rectangle.Union(bands[i],band);
                }
                left=x+2;bright=0;
            }
        }
        foreach(var band in bands.Where(a=>a.Height>=S(5)&&a.Height<S(210)).OrderByDescending(a=>a.Height).Take(3)){
            var area=Rectangle.Intersect(new(Point.Empty,frame.Size),Rectangle.FromLTRB(band.Left-S(45),band.Top-S(65),band.Right+S(45),band.Bottom+S(17)));
            using var crop=frame.Clone(area,frame.PixelFormat);
            string result=FieldReader.Read(crop);
            var parsed=FieldNote.Parse(default,result);
            if(parsed.Risks!=0||parsed.Kind!=FieldKind.Other&&
                Regex.IsMatch(result.Replace('İ','I'),@"remnant|relic|idol|derrick|monsters|chests",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))return result;
        }
        return "";
    }
}
