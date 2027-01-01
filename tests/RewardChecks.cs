namespace Kisiler;

static class RewardChecks
{
    static void CheckRewardLayout()
    {
        using var screen=new Bitmap(1920,1080);
        using(var g=Graphics.FromImage(screen)){
            using var paper=new SolidBrush(Color.FromArgb(198,184,165));
            // A normal row followed by two pairs of ingredients and rewards.
            foreach(var (top,height) in new[]{(106,38),(153,39),(193,33),(234,34),(274,33)})
                g.FillRectangle(paper,56,top,484,height);
        }
        var rows=new Vision(screen).RewardRows();
        if(!rows.SequenceEqual(new[]{new Rectangle(258,109,282,32),new(56,196,484,27),new(56,277,484,27)}))
            throw new Exception("Ingredient and reward strips not separated correctly");
        foreach(var row in rows)
            if(Vision.RewardWidth(row)*row.Height<row.Width*86)
                throw new Exception("Right-aligned reward would be clipped");
    }
    public static void Run()
    {
        CheckRewardLayout();
        using var image=new Bitmap(1280,720);
        var fresh=Book.Empty("Test");
        fresh.Items.Add("Future/new",new("New Season Relic",1));
        fresh.Items.Add("SkillGems/new-18",new("Seasonal Spark (Level 18)",1));
        fresh.Items.Add("SupportGems/new",new("New Season Focus",1));
        var vision=new Vision(image,fresh);
        var typed=vision.ParseReward("Skili Level 18: Seasonal Spark");
        if(typed.Key!="SkillGems/new-18"||typed.Info.Level!=18||
           vision.ParseReward("Skill: Seasonal Spark").Key!=null||
           vision.ParseReward("Skill Level 19: Seasonal Spark").Key!=null||
           vision.ParseReward("Support; New Season Focus").Key!="SupportGems/new"||
           vision.ParseReward("Skill: New Season Focus").Key!=null||
           vision.ParseReward("Skill Level 201 Repulsion").Info!=new RewardLabel("Repulsion","Skill",20)||
           vision.ParseReward("Skill: Detonace Living").Info.Name!="Detonate Living"||
           vision.ParseReward("Skill Level 20: Uncut Skill Gem").Key!=null||
           vision.ParseReward("7x Verisium Pile") is not (null,7,{Kind:"Pile"})||
           vision.ParseReward("12x Never Listed Reward").Info.Name!="Never Listed Reward")
            throw new Exception("Reward type, name, level or unit error");
        if(Vision.Combinations.Length!=324)throw new Exception("Runeshape catalog size");
        foreach(var combo in Vision.Combinations.Where(c=>c.Kind is "Skill" or "Support" or "Pile")){
            var text=combo.Kind=="Pile"?combo.Name:combo.Kind+
                (combo.Name.EndsWith(" (Level 20)")?" Level 20: ":": ")+combo.Name.Split(" (Level")[0];
            var result=vision.ParseReward(text);
            if(result.Quantity!=1||result.Info.Title!=combo.Name||result.Info.Kind!=combo.Kind||
                vision.ParseReward("3x "+text).Quantity!=3)
                throw new Exception("Missing or replaced multiplier "+text);
        }
        if(vision.Reward("Skill Level 19: Repulsion").Quantity!=null||
            vision.Reward("Support: Unknown Reward").Quantity!=null||
            vision.Reward("Skill: Concussive Runes").Quantity!=null||
            vision.Reward("Unknown Pile").Quantity!=null)
            throw new Exception("Guessed a recipe quantity for the wrong type, level or pile");
        int priced=0;
        foreach(var combo in Vision.Combinations){
            var read=vision.ParseReward(combo.Quantity+"x "+combo.Name);
            var exact=Book.Seed.Items.SingleOrDefault(q=>q.Value.Name==combo.Name).Key;
            if(read.Quantity!=combo.Quantity||read.Key!=exact||read.Info.Kind!=combo.Kind||
               combo.Runes.Split(' ').Length is <2 or >10)
                throw new Exception($"Runeshape {combo} -> {read}, expected {exact}");
            if(read.Key!=null)priced++;
        }
        Console.WriteLine($"PASS {Vision.Combinations.Length} Runeshape labels, {priced} seed prices");
        using(var blank=new Bitmap(420,80)){
            using var g=Graphics.FromImage(blank);
            var missing=new Hit(new(10,10,200,40),"",1,false,1,Recipe:true,Reward:typed.Info);
            var unread=missing with {Reward=new RewardLabel("")};
            foreach(bool english in new[]{true,false}){
                Ui.English=english;
                if(missing.MissingPrice!=(english?"Price unknown":"Fiyat belirsiz")||
                   unread.MissingPrice!=(english?"Unreadable":"Okunamadı"))throw new Exception("Reward status");
                foreach(var row in new[]{missing,unread}){
                    g.Clear(Color.Transparent);
                    Badges.Draw(g,row.Box,row,fresh);
                    var box=Badges.PriceBox(row.Box);
                    var ink=0;
                    for(int y=box.Top+4;y<box.Bottom-4;y++)
                    for(int x=box.Left+4;x<box.Right-4;x++)
                        if(blank.GetPixel(x,y).R>130)ink++;
                    if(ink<25)throw new Exception("Reward text missing");
                }
            }
            Console.WriteLine("PASS visible unknown and unreadable badges in TR/EN");
        }
        foreach(var (key,quote) in Book.Seed.Items){
            var read=vision.Reward("12× "+quote.Name.Replace('\'','’'));
            if(read!=(key,12))throw new Exception("Catalog label "+quote.Name);
        }
        foreach(var r in Vision.Combinations.Where(r=>r is {Kind:"Random",Quantity:1})){
            if(vision.Reward(r.Name)!=(null,1)||vision.Reward("2x "+r.Name)!=(null,2))
                throw new Exception("Implicit single reward "+r.Name);
        }
        if(vision.Reward("Random Currency").Quantity!=null||vision.Reward("Unknown reward").Quantity!=null||
           vision.Reward("Unique Ring x3")!=(null,3))throw new Exception("Unsafe reward count");
        Console.WriteLine("PASS single Unique results without a multiplier and explicit quantities");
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
