using System.Text.Json;
using System.Drawing.Imaging;

namespace Kisiler;

// All coordinates and image bounds are in the approved TAB plane. Only
// the expedition crop and the recipe rows are retained, never the whole desktop.
sealed record DeskPicture(Rectangle Bounds,byte[] Jpeg,byte[]? Contours=null)
{
    internal static DeskPicture? Map(Bitmap source,DigFrame frame)
    {
        var pts=frame.Marks.Where(m=>m.Kind!=Landmark.Player).Select(m=>m.P).ToList();
        if(pts.Count==0)return null;
        var area=Rectangle.FromLTRB(pts.Min(p=>p.X)-106,pts.Min(p=>p.Y)-87,pts.Max(p=>p.X)+106,pts.Max(p=>p.Y)+87);
        area.Intersect(new(0,0,frame.Width,1080));
        double s=Math.Min(source.Height/1080d,source.Width/1350d);
        return Crop(source,Rectangle.Round(new RectangleF((float)(area.X*s),(float)(area.Y*s),
            (float)(area.Width*s),(float)(area.Height*s))),area,true,frame.Lighting,s);
    }
    internal static DeskPicture? BookRows(Bitmap source,RecipePick[] rows)
    {
        if(rows.Length==0)return null;
        var area=rows.Select(r=>r.Hit.Box).Aggregate(Rectangle.Union);
        area.Inflate(5,6);
        return Crop(source,area,area);
    }
    static DeskPicture? Crop(Bitmap image,Rectangle area,Rectangle bounds,bool terrain=false,MapTone? lighting=null,double scale=1)
    {
        area.Intersect(new(Point.Empty,image.Size));
        if(area.Width<2||area.Height<2)return null;
        using var cut=image.Clone(area,PixelFormat.Format24bppRgb);
        using var stream=new MemoryStream();
        cut.Save(stream,ImageFormat.Jpeg);
        return new(bounds,stream.ToArray(),terrain?Trace(cut,area.Location,lighting,scale):null);
    }
    // Extract thin, connected TAB strokes before JPEG compression. These are
    // visual landmarks only. Never use a terrain colour to infer walkability.
    static byte[] Trace(Bitmap cut,Point origin,MapTone? lighting,double scale)
    {
        int w=cut.Width,h=cut.Height;
        var area=new Rectangle(0,0,w,h);
        var pixels=new int[w*h];
        var raw=cut.LockBits(area,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try{System.Runtime.InteropServices.Marshal.Copy(raw.Scan0,pixels,0,pixels.Length);}
        finally{cut.UnlockBits(raw);}
        lighting?.Apply(pixels,pixels,w,origin.X,origin.Y);
        var strokes=new int[pixels.Length];
        // Admit the paler antialiased edge over bright ground only when
        // connected to a stronger lavender or blue TAB stroke.
        for(int i=0;i<pixels.Length;i++){
            int p=pixels[i],r=(p>>16)&255,g=(p>>8)&255,b=p&255;
            bool core=b is >=115 and <=190&&b-g is >=21 and <=52&&
                (Math.Abs(g-r)<14||b-r>=52&&g-r>=20&&g is >=83 and <=145);
            bool pale=b is >=149 and <=210&&b-g is >=10 and <=49&&r-g is >=-6 and <=24;
            bool edge=b is >=89 and <=183&&b-g is >=11 and <=50&&b-r>=9&&
                (Math.Abs(g-r)<18||b-r>=52&&g-r>=20&&g is >=82 and <=148);
            pixels[i]=core?2:pale||edge?1:0;
        }
        // Filled flames, portals and water can satisfy the colour range.
        // A thin line must have open space on both sides of some axis.
        int radius=Math.Max(2,(int)Math.Round(3*scale));
        for(int y=radius;y<h-radius;y++)
        for(int k=y*w+radius;k<(y+1)*w-radius;k++){
            if(pixels[k]==0)continue;
            bool Clear(int step)=>pixels[k-step]==0&&pixels[k+step]==0;
            if(!Clear(radius)&&!Clear(radius*w)&&!Clear(radius*(w-1))&&!Clear(radius*(w+1)))
                pixels[k]=-1;
        }
        List<int> cluster=new(4096);
        int reach=Math.Clamp((int)Math.Round(2.5*scale),2,4);
        for(int start=0;start<pixels.Length;start++){
            if(pixels[start]<=0)continue;
            int strong=pixels[start]==2?1:0;
            cluster.Clear();cluster.Add(start);pixels[start]=0;
            int x0=w,x1=0,y0=h,y1=0;
            for(int i=0;i<cluster.Count;i++){
                int k=cluster[i],x=k%w,y=k/w;
                x0=Math.Min(x0,x);x1=Math.Max(x1,x);y0=Math.Min(y0,y);y1=Math.Max(y1,y);
                for(int v=Math.Max(0,y-reach);v<=Math.Min(h-1,y+reach);v++)
                    for(int u=Math.Max(0,x-reach);u<=Math.Min(w-1,x+reach);u++){
                        int j=v*w+u;
                        if(pixels[j]<=0)continue;
                        if(pixels[j]==2)strong++;
                        pixels[j]=0;cluster.Add(j);
                    }
            }
            if(cluster.Count<12*scale||strong<Math.Max(3,cluster.Count/15)||
               Math.Max(x1-x0,y1-y0)<12*scale)continue;
            foreach(int p in cluster)strokes[p]=unchecked((int)0xb49eb5c7);
        }
        using var contour=new Bitmap(w,h,PixelFormat.Format32bppArgb);
        var output=contour.LockBits(area,ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
        try{System.Runtime.InteropServices.Marshal.Copy(strokes,0,output.Scan0,strokes.Length);}
        finally{contour.UnlockBits(output);}
        using var stream=new MemoryStream();
        contour.Save(stream,ImageFormat.Png);
        return stream.ToArray();
    }
    internal Bitmap? TryDecode(bool contours=false)
    {
        try{
            using var ms=new MemoryStream(contours?Contours!:Jpeg,false);
            using var bmp=new Bitmap(ms);
            if(bmp.Width>8192||bmp.Height>4320)return null;
            return new Bitmap(bmp);
        }catch(Exception ex) when(ex is ArgumentException or OutOfMemoryException or System.Runtime.InteropServices.ExternalException){
            return null;
        }
    }
}

sealed class DeskNotes
{
    internal DeskPicture? Map,Waiting;
    internal Dictionary<int,DeskPicture> Images=[];
    internal bool SamePhoto(int other,DeskPicture? photo)=>photo is {Jpeg.Length:>0}&&
        Images.TryGetValue(other,out var original)&&original.Jpeg.AsSpan().SequenceEqual(photo.Jpeg);
    internal HashSet<int> Include=[],Skip=[];
    internal bool More,Edited;
    internal bool ShowOnMap; // Local to this area and session, never restored from disk.
    internal DigPlan? Undo,Alternative;
    internal void DiscardEdits(){Undo=Alternative=null;Edited=false;}
}

// Explicit DTOs keep transient window state, input hooks and screen positions
// out of the saved game. Restore only the last approved encounter per league.
sealed record SavedReading(int Id,RecipePick[] Options,int? Clicked,int? Placed)
{
    public bool TwinConfirmed {get;init;}
    internal static SavedReading From(DigReading r)=>new(r.Id,r.Options,r.ClickedRow,r.PlacedRow){TwinConfirmed=r.TwinConfirmed};
    internal DigReading Restore()=>new(Id,Options){ClickedRow=Clicked,PlacedRow=Placed,TwinConfirmed=TwinConfirmed};
}
sealed record SavedSite(Marker[] Marks,string Area,int Width,bool Regular,SitePair? Pair,Marker[] Order,
    int Initial,int Remaining,Point[] Placed,double[] Radii,double Radius,SavedReading[] Books,SavedReading? Pending,
    DeskPicture? Picture,Dictionary<int,DeskPicture> Images,DeskPicture? Waiting,int[] Include,int[] Skip,bool More,
    Point[]? Edited)
{
    public Dictionary<int,Point> Proposed {get;init;}=[];
    public double InitialRange {get;init;}=1;
    public double InitialRadius {get;init;}=1;
    public double? PlannedRadius {get;init;}
    // Optional for journals written before fixed routes. Save the whole
    // itinerary so undo after a restart can restore the original waypoint.
    public DigPlan? Route {get;init;}
    public FieldNote[] Fields {get;init;}=[];
    public bool DisableTransfer {get;init;}
    public SiteBonuses Bonuses {get;init;}=new();
    public bool AreaDuplicates {get;init;}
    internal static SavedSite Capture(Expedition e,DeskNotes note)
    {
        var map=e.Map!;
        return new(map.Marks,map.Area,map.Width,map.Regular,map.Site,e.Stones,e.Initial,e.Remaining,
            e.Placed.ToArray(),e.PlacedRadius.ToArray(),e.ObservedRadius,e.Readings.Values.Select(SavedReading.From).ToArray(),
            e.PendingBook==null?null:SavedReading.From(e.PendingBook),note.Map,new(note.Images),note.Waiting,
            [..note.Include],[..note.Skip],note.More,note.Edited?e.Plan?.Steps.Select(s=>s.Center).ToArray():null)
            {Route=e.FixedRoute,Proposed=new(e.Proposed),Fields=e.Fields,DisableTransfer=e.DisableTransfer,AreaDuplicates=e.AreaDuplicates,Bonuses=e.Bonuses,
             InitialRange=e.InitialRange,InitialRadius=e.InitialRadius,PlannedRadius=e.PlannedRadius};
    }
    internal (Expedition Session,DeskNotes Note) Restore(Book data)=>RestoreFor(data,null);
    internal (Expedition Session,DeskNotes Note) RestoreFor(Book data,FarmProfile? farm)
    {
        var map=new DigFrame(Marks,Remaining,Width){Area=Area,Regular=Regular,Site=Pair};
        if(!map.CanReview(true)||Order.Length!=map.Of(Landmark.Remnant).Length||
            Order.Distinct().Count()!=Order.Length||Order.Any(s=>s.Kind!=Landmark.Remnant||!Marks.Contains(s))||
            Initial is <1 or >60||Remaining+Placed.Length!=Initial||Placed.Length!=Radii.Length||
            Radius is <.8 or >1.5||Radii.Any(r=>r is <.8 or >2)||Books.Any(b=>b.Id<1||b.Id>Order.Length||b.Options.Length==0))
            throw new InvalidDataException();
        var e=Expedition.Restore(map,Order,Initial,Placed,Radii,Radius,Books.Select(b=>b.Restore()),Pending?.Restore());
        if(Fields.Length>32||Fields.Any(f=>!Enum.IsDefined(f.Kind)||f.Percent is <0 or >999||f.Terrain&&f.Percent is <5 or >100||f.Text.Length>600))
            throw new InvalidDataException();
        if(Bonuses is not {Valid:true})throw new InvalidDataException();
        if(Proposed==null||Proposed.Any(x=>x.Key<0||x.Key>=Placed.Length||
            Math.Abs((long)x.Value.X)>16000||Math.Abs((long)x.Value.Y)>16000))throw new InvalidDataException();
        foreach(var (step,p) in Proposed)e.Proposed.Add(step,p);
        if(InitialRange is <1 or >2||InitialRadius is <.8 or >1.5)throw new InvalidDataException();
        e.Bonuses=Bonuses;e.SetSurvey(InitialRange,InitialRadius);e.Edges=GroundEdges.For(Picture);
        e.Fields=Fields;
        e.Farm=farm??FarmProfile.Default;e.AreaDuplicates=AreaDuplicates&&!Regular;
        e.LocalTransferOff=farm!=null?null:DisableTransfer?true:null;
        var n=new DeskNotes{Map=Picture,Waiting=Waiting,Images=Images,Include=[..Include],Skip=[..Skip],More=More};
        if(Route is {Steps:not null,Decisions:not null,Included:not null} route&&e.CanRoute&&
            route.Steps.Length<=Initial&&route.Decisions.Length==Order.Length&&
            route.Decisions.Select((d,i)=>d!=null&&d.Id==i+1&&Enum.IsDefined(d.Reason)&&
                (d.Charge==null||d.Charge>=1&&d.Charge<=route.Steps.Length)&&
                e.Readings[d.Id].Options.Any(o=>o.Row==d.Row)).All(valid=>valid)&&
            route.Included.Order().SequenceEqual(route.Decisions.Where(d=>d.Charge!=null).Select(d=>d.Id))&&
            route.Steps.All(s=>s is {Targets:not null,Extras:not null}&&
                Math.Abs((long)s.Center.X)<=16000&&Math.Abs((long)s.Center.Y)<=16000&&
                s.Targets.All(id=>id>0&&id<=Order.Length)&&s.Extras.All(k=>Enum.IsDefined(k)))){
            e.FollowRoute(route,PlannedRadius is >=.8 and <=2?PlannedRadius:e.RadiusFactor);
            n.Edited=Edited!=null;
        }
        e.Reprice(data);
        if(e.Plan==null&&Edited!=null&&e.CanRoute){
            e.Plan=DigPlanner.Evaluate(e,Edited,n.Include,n.Skip,n.More);
            n.Edited=e.Plan!=null;
        }
        return(e,n);
    }
}

sealed record DeskJournal(int Format,string League,SavedSite Current,SavedSite? Other)
{
    internal static string PathFor(Prices p,Book b)=>Path.Combine(p.Folder,"expedition-map-"+Array.IndexOf(Prices.Leagues,b.League)+".json");
    internal static DeskJournal? Read(string path,string league)
    {
        if(!File.Exists(path))return null;
        if(new FileInfo(path).Length>48000000)throw new InvalidDataException();
        using var stream=File.OpenRead(path);
        var file=JsonSerializer.Deserialize<DeskJournal>(stream);
        return file is {Format:1}&&file.League==league?file:throw new InvalidDataException();
    }
    internal static void Write(string path,DeskJournal? journal)
    {
        if(journal==null){File.Delete(path);return;}
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp=path+".tmp";
        using(var stream=File.Create(tmp))JsonSerializer.Serialize(stream,journal);
        File.Move(tmp,path,true);
    }
}
