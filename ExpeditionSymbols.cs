using System.Drawing.Drawing2D;
using static Kisiler.Style;
namespace Kisiler;

static class MapSymbols
{
    internal static readonly Landmark[] Order=[Landmark.Field,Landmark.Light,Landmark.Unique,Landmark.Special,
        Landmark.Rare,Landmark.Currency,Landmark.Waystone,Landmark.Mystery,Landmark.Violet,Landmark.Golden];
    internal static Color Tint(Landmark k)=>k switch{
        Landmark.Unique=>C("ff655c"),Landmark.Light=>C("61eaff"),Landmark.Special=>C("89bfff"),
        Landmark.Waystone=>C("f0eaff"),Landmark.Mystery=>C("e3cd96"),Landmark.Rare=>C("fff473"),
        Landmark.Violet=>C("e4a2ff"),Landmark.Field=>C("86edbb"),Landmark.Golden=>C("ffab43"),_=>C("ecb65c")
    };
    internal static string Short(Landmark k)=>k switch{
        Landmark.Light=>Ui.English?"Entrance":"Giriş",Landmark.Unique=>"Unique",Landmark.Special=>Ui.English?"Special":"Özel",
        Landmark.Rare=>Ui.English?"Rare":"Nadir",Landmark.Waystone=>Ui.English?"Map":"Harita",
        Landmark.Mystery=>Ui.English?"Chest":"Sandık",Landmark.Field=>Ui.English?"Effect":"Etki",_=>DigOverlay.Label(k)
    };
    internal static int? Step(Expedition e,Point p)
    {
        for(int i=0;i<e.Placed.Count;i++)
            if(DigPlanner.Blast(e.Placed[i],p)<=e.PlacedRadius[i])return i+1;
        if(e.Plan is {} plan)
            for(int i=0;i<plan.Steps.Length;i++)
                if(DigPlanner.Blast(plan.Steps[i].Center,p)<=e.RadiusFactor)return e.Placed.Count+i+1;
        return null;
    }
    // Same silhouettes on the map, legend and list, distinguishable without colour.
    internal static void Draw(Graphics g,Landmark k,PointF p,float scale,bool blocked=false)
    {
        var state=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TranslateTransform(p.X,p.Y);g.ScaleTransform(scale,scale);
        var tint=blocked?C("ff9279"):Tint(k);
        using var dark=new SolidBrush(C("0a1015"));
        using var b=new SolidBrush(tint);
        using var line=new Pen(tint,2.2f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        using var ink=new Pen(dark,2);
        g.FillEllipse(dark,-9,-9,18,18);
        switch(k){
            case Landmark.Unique:
                g.FillRectangle(dark,-8,-8,16,16);g.FillRectangle(b,-6,-6,12,12);
                g.DrawLine(ink,-6,-1,6,-1);g.FillRectangle(dark,-1,-1,3,4);break;
            case Landmark.Light:
                g.DrawArc(line,-6,-7,12,12,180,180);g.DrawLines(line,new PointF[]{new(-6,-1),new(-6,6),new(6,6),new(6,-1)});
                g.FillEllipse(b,-2,-3,4,4);g.FillRectangle(b,-1,0,2,3);break;
            case Landmark.Special:
                g.DrawLine(line,-5,-5,5,5);g.DrawLine(line,-5,5,5,-5);break;
            case Landmark.Mystery:
                g.DrawArc(line,-3,-6,6,6,192,258);g.DrawLine(line,0,0,0,1);g.FillEllipse(b,-1.5f,4,3,3);break;
            case Landmark.Waystone:
                g.FillPolygon(b,new PointF[]{new(0,-8),new(2,-2),new(8,0),new(2,2),new(0,8),new(-2,2),new(-8,0),new(-2,-2)});break;
            case Landmark.Golden:
                g.FillPolygon(b,new PointF[]{new(0,-8),new(6,0),new(0,8),new(-6,0)});break;
            case Landmark.Violet:
                g.DrawEllipse(line,-5,-3,10,9);g.FillRectangle(b,-2,-7,4,4);break;
            case Landmark.Field when blocked:
                g.DrawEllipse(line,-7,-7,14,14);g.DrawLine(line,-5,5,5,-5);break;
            case Landmark.Field:
                g.DrawLine(line,-5,0,5,0);g.DrawLine(line,0,-5,0,5);break;
            case Landmark.Rare:
                g.DrawEllipse(line,-6,-6,12,12);g.FillEllipse(b,-3,-3,6,6);break;
            default:
                g.FillEllipse(b,-5,-5,10,10);g.DrawLine(ink,0,-3,0,3);break;
        }
        g.Restore(state);
    }
}
