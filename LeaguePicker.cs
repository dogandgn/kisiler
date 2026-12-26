using static HoverPrice.Style;
namespace HoverPrice;

// Keep Windows menu navigation, but use the same surface and selection colours as the panel.
sealed class LeaguePicker : Button
{
    sealed class ListTheme : ToolStripProfessionalRenderer
    {
        public ListTheme(){RoundedEdges=false;}
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using var bg=new SolidBrush(Style.Panel);
            e.Graphics.FillRectangle(bg,e.AffectedBounds);
        }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var edge=new Pen(Border);
            e.Graphics.DrawRectangle(edge,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            using var brush=new SolidBrush(e.Item.Selected?C("51341f"):Style.Panel);
            e.Graphics.FillRectangle(brush,1,0,(e.Item.Owner?.Width??e.Item.Width)-3,e.Item.Height);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if(e.Item.Selected)e.TextColor=Gold;
            base.OnRenderItemText(e);
        }
    }
    readonly ContextMenuStrip menu=new(){ShowImageMargin=false,ShowCheckMargin=false,Renderer=new ListTheme(),BackColor=Style.Panel,ForeColor=Ink,DropShadowEnabled=false,Padding=new Padding(2)};
    int selected=-1;
    bool hover;
    internal bool DroppedDown=>menu.Visible;
    internal event EventHandler? SelectedIndexChanged;
    internal string SelectedItem=>Text;
    [System.ComponentModel.DefaultValue(-1)]
    internal int SelectedIndex
    {
        get=>selected;
        set{
            if(value==selected||value<0||value>=Prices.Leagues.Length)return;
            selected=value;
            Text=Prices.Leagues[selected];
            Localize();
            for(int i=0;i<menu.Items.Count;i++){
                menu.Items[i].ForeColor=i==selected?Gold:Ink;
                menu.Items[i].Text=(i==selected?"◆   ":"      ")+Prices.Leagues[i];
            }
            Invalidate();SelectedIndexChanged?.Invoke(this,EventArgs.Empty);
        }
    }
    internal void Localize()=>AccessibleName=Ui.LeagueName+Text;
    internal LeaguePicker()
    {
        FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;UseVisualStyleBackColor=false;
        SetStyle(ControlStyles.SupportsTransparentBackColor,true);
        BackColor=Color.Transparent;ForeColor=Ink;Cursor=Cursors.Hand;DoubleBuffered=true;
        foreach(var name in Prices.Leagues){
            int i=menu.Items.Count;
            menu.Items.Add(name,null,(_,_)=>SelectedIndex=i);
        }
        menu.Closed+=(_,_)=>Invalidate();
    }
    protected override void OnClick(EventArgs e){
        base.OnClick(e);
        if(DroppedDown){menu.Close();return;}
        menu.Font=Font;
        menu.MinimumSize=new Size(Width,0);
        foreach(ToolStripItem item in menu.Items){
            item.AutoSize=false;
            item.Size=new Size(Math.Max(Width-4,(int)Math.Round(249*Dpi(this))),(int)Math.Round(30*Dpi(this)));
        }
        menu.Show(this,0,Height);
        if(selected>=0)menu.Items[selected].Select();
        Invalidate();
    }
    protected override bool ProcessCmdKey(ref Message m,Keys keyData)
    {
        if(keyData is Keys.F4 or Keys.Down or Keys.Up or (Keys.Alt|Keys.Down)){
            PerformClick();return true;
        }
        return base.ProcessCmdKey(ref m,keyData);
    }
    protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int S(int n)=>(int)Math.Round(n*Dpi(this));
        PanelBox(g,1,1,Width-3,Height-3,S(5),hover||DroppedDown?C("392819"):Style.Panel,Focused||DroppedDown?Gold:Border);
        TextRenderer.DrawText(g,Text,Font,new Rectangle(S(9),0,Width-S(42),Height),Ink,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        using var edge=new Pen(Border);g.DrawLine(edge,Width-S(31),S(8),Width-S(31),Height-S(8));
        int x=Width-S(16),y=Height/2,d=DroppedDown?-1:1;
        using var arrow=new Pen(Gold,1.5f*Dpi(this));
        g.DrawLines(arrow,new Point[]{new(x-S(5),y-d*S(2)),new(x,y+d*S(3)),new(x+S(5),y-d*S(2))});
    }
    protected override void Dispose(bool disposing){if(disposing)menu.Dispose();base.Dispose(disposing);}
}
