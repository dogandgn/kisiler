namespace Kisiler;

static class RewardChecks
{
    public static void Run()
    {
        using var image=new Bitmap(1280,720);
        var fresh=Book.Empty("Test");
        fresh.Items.Add("Future/new",new("New Season Relic",1));
        var vision=new Vision(image,fresh);
        foreach(var (key,quote) in Book.Seed.Items){
            var read=vision.Reward("12× "+quote.Name.Replace('\'','’'));
            if(read!=(key,12))throw new Exception("Catalog label "+quote.Name);
        }
        if(vision.Reward("2x New Season Relic")!=("Future/new",2)||
           vision.Reward("3x Thaumaturgic Flux (Level 99)").Key!=null||
           vision.Reward("1x Unknown reward").Key!=null||
           vision.Reward("Vaal Orb").Quantity!=null)throw new Exception("Uncertain or newly added item");
        var hit=new Hit(new(50,150,495,40),"Future/new",2,false,1,Recipe:true);
        var label=Badges.PriceBox(hit.Box);
        if(label.IntersectsWith(hit.Box)||label.Top<hit.Box.Top||label.Bottom>hit.Box.Bottom)
            throw new Exception("Badge overlaps reward");
        var input=new AngeInput();
        input.Arm(new(0,0,1280,720),[hit]);
        if(!input.Armed||input.Mouse(0x400,new(90,170))!=ActionKind.Clear)
            throw new Exception("Stale recipe after scroll");
        Console.WriteLine($"PASS {Book.Seed.Items.Count} catalog names, quantities, new item, unknown level and badge placement");
    }
}
