namespace HoverPrice;

// A transparent, nonactivating layer for the most recent manually captured list.
sealed class Badges:Tip
{
    Hit[] entries=[];
    Book? prices;
    Point origin;
    internal static void Draw(Graphics g,Rectangle rect,Hit h,Book data)
    {
        float side=rect.Height, scale=side/39f;
        if(side<17)return;
        string label="—";
        if(h.Variants!=null)label="…";
        else if(data.Items.TryGetValue(h.Key,out var quote)&&quote.Value>0)
        {
            var unit=data.Preferred(quote);
            double value=data.In(quote,unit);
            label=(value>=1000000?(value/1000000).ToString("0.#",Ui.Culture)+"M":
                value>=1000?(value/1000).ToString(value>=100000?"0":"0.#",Ui.Culture)+"k":
                value<.001?"<"+Book.Num(.001):value.ToString(value>=100?"0":value>=10?"0.#":value<.1?"0.###":"0.##",Ui.Culture))+(unit==UnitMode.Divine?"D":unit==UnitMode.Chaos?"C":"E");
        }
        float height=15*scale, y=rect.Bottom-height;
        using var bg=new SolidBrush(Style.Bg);
        g.FillRectangle(bg,rect.X,y,side,height);
        using var font=Style.Font((label.Length>5?9f:10.7f)*scale,true);
        using var align=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap};
        using var ink=new SolidBrush(label.EndsWith('D')?Style.Gold:label.EndsWith('E')?Style.Mint:label.EndsWith('C')?Style.Lilac:Style.Dim);
        g.DrawString(label,font,ink,new RectangleF(rect.X-2*scale,y,side+4*scale,height),align);
    }
    public void UpdateRows(Hit[] hits,Rectangle area,Book book)
    {
        entries=hits.Where(h=>h.Ange).ToArray();
        if(entries.Length==0){Hide();return;}
        var overlay=entries.Select(h=>h.Box).Aggregate(Rectangle.Union);origin=overlay.Location;overlay.Offset(area.Location);
        Bounds=overlay;prices=book;
        if(!Visible)Show();
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if(prices==null)return;
        foreach(var h in entries){var rect=h.Box;rect.Offset(-origin.X,-origin.Y);Draw(e.Graphics,rect,h,prices);}
    }
}
