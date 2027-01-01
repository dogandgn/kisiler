using System.Globalization;
namespace Kisiler;

// Resolve saved messages at paint time so existing status and scan counts switch too.
internal readonly record struct MessageText(string Tr,string En)
{
    public string Value=>Shortcuts.Expand((Ui.English?En:Tr)??"");
    public MessageText With(string value)=>new(Tr.Replace("{0}",value),En.Replace("{0}",value));
}

internal static class Ui
{
    internal const string Name="KİŞİLER";
    internal static bool English { get; set; }
    internal static CultureInfo Culture=>CultureInfo.GetCultureInfo(English?"en-US":"tr-TR");
    internal static string AlreadyOpen=>English?"KİŞİLER is already running.":"KİŞİLER zaten açık.";
    internal static string TrayOpen=>English?"Open KİŞİLER":"KİŞİLER’i aç";
    internal static string TrayExit=>English?"Exit":"Çıkış";
    internal static string TrayHint=>"KİŞİLER "+Updates.Current[1..]+(English?" · Running in the background":" · Arka planda çalışıyor");
    internal static string OtherVersion=>English?
        $"Another version of KİŞİLER is running. To open {Updates.Current[1..]}, right-click the KİŞİLER tray icon, choose Exit, then click Retry. Exiting clears the current map. Cancel keeps the session open.":
        $"KİŞİLER’in farklı bir sürümü çalışıyor. {Updates.Current[1..]} sürümünü açmak için saat yanındaki KİŞİLER simgesine sağ tıkla, Çıkış’ı seç ve Yeniden Dene’ye bas. Çıkış yaparsan mevcut harita kayıtları silinir. Oturumu korumak için İptal’e bas.";
    internal static string Auto=>English?"Auto":"Otomatik";
    internal static string UnitName=>English?"Price currency, ":"Fiyat birimi, ";
    internal static string LeagueName=>English?"Market league, ":"Fiyat ligi, ";
    internal static string Reload=>English?"Refresh prices":"Fiyatları yenile";
    internal static string Screenshot=>English?"Take screenshot":"Ekran görüntüsü al";
    internal static string ScreenshotHelp=>English?"Bring PoE 2 to the front and preview one frame.":"PoE 2’yi öne getirip tek kareyi önizle.";
    internal static string Play=>English?"Minimize and play":"Küçült ve oyna";
    internal static string SearchHint=>English?"Search by English item name":"İngilizce eşya adıyla fiyat ara";
    internal static string SearchName=>English?"Search prices":"Fiyat ara";
    internal static string NoQuote=>English?"No current price in this league.":"Bu ligde güncel fiyat yok.";
    internal static string ChooseItem=>English?"Enter the full name or pick a suggestion.":"Tam adı yaz veya listeden seç.";
    internal static string LeagueHeading=>English?"MARKET LEAGUE":"PİYASA LİGİ";
    internal static string Updating=>English?"Updating…":"Güncelleniyor…";
    internal static string Offline=>English?"Offline":"Çevrimdışı";
    internal static string Stale=>English?"Out of date":"Eski veri";
    internal static string Ready=>English?"Prices ready":"Fiyatlar hazır";
    internal static string NoPrices=>English?"No saved prices for this league.":"Bu lig için kayıtlı fiyat yok.";
    internal static string Hourly=>English?"Hourly prices":"Saatlik fiyatlar";
    internal static string UnitHeading=>English?"CURRENCY":"FİYAT BİRİMİ";
    internal static string Highest=>English?"By highest trade volume":"En yüksek işlem hacmine göre";
    internal static string Fixed=>English?"All items in ":"Tüm eşyalarda ";
    internal static string Scan=>English?"Scan visible items and rewards":"Görünen eşyaları ve ödülleri tara";
    internal static string Clear=>English?"Clear price overlays":"Fiyatları ekrandan kaldır";
    internal static string ShiftHint=>English?"In Ange, scroll with Shift. Release to refresh.":"Ange’de Shift ile kaydır, yenilemek için bırak.";
    internal static string SearchHelp=>English?"Search by name. Middle-click to refresh Ange.":"İngilizce eşya adıyla ara. Ange’de orta tıkla yenile.";
    internal static string Disclaimer=>English?"Independent tool  ·  Not endorsed by Grinding Gear Games":"Bağımsız araç  ·  Grinding Gear Games onayı yoktur.";
    internal static string Hotkeys=>Shortcuts.Expand(English?"{scan} to scan. {clear} to clear.":"{scan} ile tara. {clear} ile temizle.");
    internal static string Cached=>English?"Offline. Showing the last saved prices.":"Bağlanılamadı. Son kayıt gösteriliyor.";
    internal static string Retry=>English?"No prices available. Try again in 5 minutes.":"Fiyat alınamadı. 5 dk sonra tekrar dene.";
    internal static string PreviewTitle=>English?"Local preview":"Yerel önizleme";
    internal static string PreviewName=>English?"Item preview":"Eşya önizlemesi";
    internal static string PreviewGuide=>English?"Browse prices with the arrow keys. Press Escape to go back.":"Ok tuşlarıyla fiyatlara geç. Escape ile geri dön.";
    internal static string NoPrice=>English?"No price":"Fiyat yok";
    internal static string UnknownPrice=>English?"Price unknown":"Fiyat belirsiz";
    internal static string Unreadable=>English?"Unreadable":"Okunamadı";
    internal static string RewardRetry=>English?"Show the entire reward and scan again.":"Ödülü tamamen görünür yapıp tekrar tara.";
    internal static string RewardNoQuote=>English?"No verified price for this reward.":"Bu ödül için doğrulanmış fiyat yok.";
    internal static string NoHits=>English?"No matches found":"Eşleşme bulunamadı";
    internal static string Browse=>English?"Hover or use arrow keys     ·     Esc to go back":"Mouse veya ok tuşlarıyla incele     ·     Esc ile dön";
    internal static string Item=>English?"Item":"Eşya";
    internal static string Variants=>English?"Variants":"Varyantlar";
    internal static string Unknown=>English?"Qty unknown":"Adet belirsiz";
    internal static string Similar=>English?"Similar icons":"Benzer simgeler";
    internal static string NoLeaguePrice=>English?"No price for this league.":"Bu ligde fiyat bulunamadı.";
    internal static string Range=>English?"Lowest and highest prices":"En düşük ve en yüksek değer";
    internal static string FixedUnit=>English?"Fixed currency":"Sabit birim";
    internal static string TopVolume=>English?"Highest trade volume":"En yüksek işlem hacmi";
    internal static string Estimate=>English?"Estimated value":"Tahmini karşılık";
    internal static string Single=>English?"Each":"Birim";
    internal static string Display=>English?"Pricing":"Gösterim";
    internal static string Total=>English?"Total":"Toplam";
    internal static string Each=>English?"Unit price":"Birim fiyat";
    internal static string NotFound=>English?"Price unavailable":"Fiyat bulunamadı";
    internal static string CheckExchange=>English?"Check the Currency Exchange.":"Currency Exchange üzerinden kontrol et.";
    internal static string NoData=>English?"No data":"Veri yok";
    internal static readonly MessageText Switch=new("{scan} için oyun penceresine geç","Switch to PoE 2 to use {scan}");
    internal static readonly MessageText KeyBusy=new("{0} başka bir uygulamada kullanımda.","{0} is in use by another app.");
    internal static readonly MessageText ScanReady=new("Hazır · {scan} ile tara","Ready · Press {scan} to scan");
    internal static readonly MessageText Cleared=new("Kartlar temizlendi.","Prices cleared.");
    internal static readonly MessageText Scanning=new("Eşyalar tanınıyor…","Identifying items…");
    internal static readonly MessageText Miss=new("Eşleşme yok. Paneli açıp yeniden tara.","No matches. Open a panel and scan again.");
    internal static readonly MessageText LastScan=new("Son tarama   ·   {0}","Last scan   ·   {0}");
    internal static readonly MessageText MouseError=new("Mouse algılanamadı. {clear} ile temizle.","Mouse unavailable. Press {clear} to clear.");
    internal static readonly MessageText CaptureError=new("Görüntü alınamadı. Windowed Fullscreen dene.","Capture failed. Try Windowed Fullscreen.");
    internal static readonly MessageText RetryScan=new("Eşleşme yok. Tekrar tara · {scan}","No matches. Scan again · {scan}");
    internal static readonly MessageText Summary=new("{0}   ·   {clear}","{0}   ·   {clear}");
    internal static readonly MessageText Reading=new("Görüntü yerel olarak okunuyor…","Reading screenshot locally…");
    internal static readonly MessageText EmptyImage=new("Bu görüntüde eşleşme bulunamadı.","No matches in this screenshot.");
    internal static readonly MessageText Preview=new("Önizleme   ·   {0}","Preview   ·   {0}");
    internal static readonly MessageText NoGame=new("PoE 2’yi açıp tekrar dene.","Open PoE 2 and try again.");
    internal static readonly MessageText WaitGame=new("PoE 2’ye geçiliyor…  Esc ile iptal et.","Switching to PoE 2…  Esc to cancel.");
    internal static readonly MessageText Cancelled=new("Ekran görüntüsü iptal edildi.","Screenshot cancelled.");
    internal static readonly MessageText FocusFailed=new("PoE 2’yi öne getirip tekrar dene.","Bring PoE 2 to the front and try again.");
}
