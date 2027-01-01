namespace Kisiler;

static class TrialChecks
{
    static void Require(bool ok,string message)
    {
        if(!ok)throw new InvalidOperationException(message);
    }

    // Build an artificial reward frame so the normal suite needs no player screenshots.
    internal static Bitmap Frame(int x,int y)
    {
        var bmp=new Bitmap(1920,1080);
        using var g=Graphics.FromImage(bmp);
        g.Clear(Color.Black);
        using var gold=new SolidBrush(Color.FromArgb(142,92,43));
        using var copper=new SolidBrush(Color.FromArgb(132,61,28));
        g.FillRectangle(gold,x-7,y,6,111);
        g.FillRectangle(gold,x+113,y,6,111);
        g.FillRectangle(copper,x,y+113,111,6);
        g.FillRectangle(copper,x,y+126,111,5);
        g.FillRectangle(gold,x+55,y,1,111);
        g.FillRectangle(gold,x,y+55,111,1);
        return bmp;
    }

    public static void Run()
    {
        using var plain=new Bitmap(1024,768);
        Require(new Vision(plain).TrialGrid().IsEmpty,"Blank screen matched Trial");
        using var frame=Frame(681,491);
        var empty=new Vision(frame);
        Require(!empty.TrialGrid().IsEmpty&&empty.Scan().Length==0,"Empty Trial slots");
        using(var g=Graphics.FromImage(frame))g.FillRectangle(Brushes.Magenta,755,563,23,23);
        var hits=new Vision(frame).Scan();
        Require(hits.Length==1&&hits[0].TrialColumn==1&&hits[0].Key==""&&hits[0].MissingPrice==Ui.Unreadable,"Unrecognized Trial artwork");
        var input=new AngeInput();
        input.Arm(new(0,0,1920,1080),hits);
        Require(input.Armed&&input.Mouse(1,new(940,720))==ActionKind.Clear,"Trial interaction left prices visible");
        Require(input.Mouse(0x400,new(800,500))==ActionKind.Clear,"Scroll refreshed Ange during Trial");
        var priced=hits[0] with {Key="Currency/exalted",Quantity=3,Reward=null};
        var sale=Book.Seed.Items[priced.Key];
        Require(Badges.RewardPrice(priced,Book.Seed,out _)==Book.Seed.Price(sale,3),"Trial stack value");
        Require(Badges.RewardPrice(priced,Book.Empty("test"),out _)==Ui.UnknownPrice,"Missing league price");
        Require(Badges.RewardPrice(priced with {Variants=[priced.Key,"Currency/vaal"]},Book.Seed,out _)==Ui.UnknownPrice,"Ambiguous price");
        using var overlay=new Badges();
        foreach(bool en in new[]{false,true}){
            Ui.English=en;
            var rows=Enumerable.Range(0,4).Select(i=>priced with {Box=new(984+56*(i%2),380+56*(i/2),55,55),TrialColumn=i%2}).ToArray();
            rows[1]=rows[1] with {Quantity=null};
            rows[2]=rows[2] with {Key="test/missing"};
            rows[3]=rows[3] with {Key="",Reward=new("")};
            var grid=new Rectangle(984,380,111,111);
            var labels=rows.Select(r=>Badges.BadgeBox(r.Box,r)).ToArray();
            Require(labels.All(b=>!grid.IntersectsWith(b)&&labels.Count(b.IntersectsWith)==1),"Overlapping Trial labels");
            overlay.UpdateRows(rows,new(0,0,1920,1080),Book.Seed);
            overlay.Refresh();Application.DoEvents();
            Require(overlay.Visible&&labels.All(overlay.Bounds.Contains),"Clipped Trial overlay");
            overlay.UpdateRows([],new(0,0,1920,1080),Book.Seed);
            Require(!overlay.Visible,"Stale Trial labels");
            using var preview=new Preview(frame,rows,Book.Seed,true){Width=390,Height=330,ShowInTaskbar=false,Opacity=.01};
            preview.Show();preview.Refresh();
            preview.Navigate(Keys.Right);preview.Navigate(Keys.Tab);
            Require(preview.Index==1,"Trial keyboard navigation");
            preview.Navigate(Keys.Left);preview.Refresh();
            Require(preview.Index==0,"Trial previous reward");
            preview.Navigate(Keys.Escape);
            Require(!preview.Visible,"Trial preview didn't close");
        }
        Ui.English=false;
        Console.WriteLine("PASS Trial frame, unknown icon, missing/ambiguous quote, stack, TR/EN overlay, narrow preview, keyboard, clear");
    }

    // Optional private captures, supplied in order after the output directory.
    public static void Screens(string four,string single)
    {
        foreach(var path in new[]{four,single}){
            using var image=new Bitmap(path);
            string[] expected=path==four?["Currency/exalted","SoulCores/soul-core-of-ticaba","Currency/vaal","SoulCores/soul-core-of-vizoma"]:["Currency/regal"];
            foreach(int height in new[]{image.Height,720,768,800,864,900,960,1024,1080,1200,1440,1600,2160}){
                using var frame=height==image.Height?new Bitmap(image):new Bitmap(image,height*16/9,height);
                var result=new Vision(frame,Book.Seed).Scan();
                Require(result.Select(h=>h.Key).SequenceEqual(expected)&&result.All(h=>h.Trial&&h.Variants==null&&Book.Seed.Items[h.Key].Value>0),
                    $"Wrong Trial rewards at {height}p: "+string.Join(", ",result.Select(h=>h.Key)));
                Require(result.All(h=>h.Quantity==1||height!=image.Height&&h.Quantity==null),"Incorrect Trial count at "+height);
            }
        }
        Console.WriteLine("PASS Trial screenshots including tooltip and simulated resolutions");
    }
}
