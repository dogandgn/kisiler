namespace Kisiler;

// A transparent, nonactivating layer for the most recent manually captured list.
sealed class Badges:Tip
{
    Hit[] entries=[];
    Book? prices;
    Point origin;
    internal static Rectangle PriceBox(Rectangle row)
    {
        int w=Math.Max(88,row.Height*13/4),h=Math.Max(17,row.Height*3/4);
        return new(row.Right+Math.Max(3,row.Height/8),row.Top+(row.Height-h)/2,w,h);
    }
    internal static void Draw(Graphics g,Rectangle rect,Hit h,Book data)
    {
        if(h.Recipe){
            var box=PriceBox(rect);
            bool known=data.Items.TryGetValue(h.Key,out var q)&&q.Value>0&&double.IsFinite(q.Value);
            var price=known?data.Price(q!,h.Quantity??1):h.MissingPrice;
            var color=known?Style.Currency(data.Preferred(q!)):Style.Dim;
            Style.PanelBox(g,box.X,box.Y,box.Width-1,box.Height-1,4,Style.Bg,Style.Border,true);
            using var f=Style.Font(Math.Min(box.Height*.56f,box.Width/Math.Max(6,price.Length)*1.51f),true);
            using var brush=new SolidBrush(color);
            using var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap};
            g.DrawString(price,f,brush,box,format);
            return;
        }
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
        entries=hits.Where(h=>h.Ange||h.Recipe).ToArray();
        if(entries.Length==0){Hide();return;}
        var overlay=entries.Select(h=>h.Recipe?PriceBox(h.Box):h.Box).Aggregate(Rectangle.Union);origin=overlay.Location;overlay.Offset(area.Location);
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
