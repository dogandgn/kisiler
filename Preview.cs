using static Kisiler.Style;
namespace Kisiler;
sealed class Preview:Form
{
    readonly Bitmap frame;
    readonly Hit[] hits;
    readonly Book book;
    readonly bool offline;
    internal int Index=-1;
    Point pointer;
    public Preview(Bitmap bmp,Hit[] results,Book data,bool cached)
    {
        frame=bmp;hits=results;book=data;offline=cached;
        BackColor=Bg;DoubleBuffered=true;KeyPreview=true;
        Text=Ui.Name+"    /    "+Ui.PreviewTitle+"    ·    "+data.League;
        StartPosition=FormStartPosition.CenterParent;
        var area=Screen.PrimaryScreen!.WorkingArea;
        Size=new Size(Math.Min(area.Width-32,1360),Math.Min(area.Height-64,852));
        MinimumSize=new(390,330);ResizeRedraw=true;
        AccessibleName=Ui.PreviewName;AccessibleDescription=Ui.PreviewGuide;
    }
    internal Rectangle Picture
    {
        get
        {
            double sc=Math.Min(ClientSize.Width/(double)frame.Width,(ClientSize.Height-57*Dpi(this))/frame.Height);
            int w=(int)(frame.Width*sc),h=(int)(frame.Height*sc);
            return new((ClientSize.Width-w)/2,(ClientSize.Height+(int)(45*Dpi(this))-h)/2,w,h);
        }
    }
    internal Rectangle Display(Hit hit)
    {
        var b=Picture;var r=hit.Box;
        return new(b.X+r.X*b.Width/frame.Width,b.Y+r.Y*b.Height/frame.Height,Math.Max(1,r.Width*b.Width/frame.Width),Math.Max(1,r.Height*b.Height/frame.Height));
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        pointer=e.Location;int i=Array.FindIndex(hits,q=>Display(q).Contains(pointer));
        if(i!=Index){Index=i;Invalidate();}
    }
    protected override void OnMouseLeave(EventArgs e){Index=-1;Invalidate();}
    internal void Navigate(Keys key)
    {
        if(key==Keys.Escape){Close();return;}
        if(hits.Length==0)return;
        if(key is Keys.Right or Keys.Down or Keys.Tab)Index=(Index+1)%hits.Length;
        if(key is Keys.Left or Keys.Up)Index=Index<=0?hits.Length-1:Index-1;
        if(Index>=0)
        {
            var r=Display(hits[Index]);pointer=new Point(r.X+r.Width/2,r.Y+r.Height/2);
            var h=hits[Index];string q=book.Items.TryGetValue(h.Key,out var entry)?entry.Name+(entry.Value>0?" "+book.Price(entry):" "+Ui.NoPrice):
                h.Reward is {} reward?reward.Title+" "+h.MissingPrice:h.Trial?h.MissingPrice:h.Key;
            AccessibleDescription=q;AccessibilityNotifyClients(AccessibleEvents.DescriptionChange,-1);
        }
        Invalidate();
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
    {
        if(keyData is Keys.Right or Keys.Left or Keys.Down or Keys.Up or Keys.Escape or Keys.Tab){Navigate(keyData);return true;}
        return base.ProcessCmdKey(ref msg,keyData);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;var pic=Picture;float d=Dpi(this);int w=(int)(ClientSize.Width/d);
        g.DrawImage(frame,pic);
        using var pen=new Pen(Color.FromArgb(170,Mint),1.3f);
        foreach(var h in hits)if(h.HasBadge)Badges.Draw(g,Display(h),h,book);else g.DrawRectangle(pen,Display(h));
        var state=g.Save();Prepare(g,d);
        var msg=hits.Length==0?Ui.NoHits:Dashboard.Totals(hits);
        Style.Text(g,msg,14,6,w-90,32,13,Mint,true);
        Style.Text(g,w<560?"Esc":Ui.Browse,w<560?w-60:188,6,w<560?43:w-204,32,13,Dim,false,true);
        g.Restore(state);
        if(Index>=0)
        {
            var b=Display(hits[Index]);
            using var hi=new Pen(Gold,2);g.DrawRectangle(hi,b);
            float scale=Math.Min(d,Math.Min(ClientSize.Width/320f,ClientSize.Height/183f));
            var p=OverlaySession.Place(ClientRectangle,pointer,new Size((int)(316*scale),(int)(179*scale)),(int)(21*scale));
            g.TranslateTransform(p.X,p.Y);Prepare(g,scale);
            Style.Card(g,hits[Index],book,offline);
        }
    }
}
