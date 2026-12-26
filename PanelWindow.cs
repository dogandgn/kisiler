namespace HoverPrice;

// All owner-drawn panels and their children use the same logical coordinate system.
// Rebuild from logical bounds instead of repeatedly rounding the previous layout.
abstract class PanelWindow : Form
{
    float? scale;
    internal float PanelScale=>scale??DeviceDpi/96f;
    protected virtual int LogicalHeight=>592;
    protected abstract void Relayout();
    internal void Fit(int dpi,Size workingArea)
    {
        float requested=dpi/96f;
        float available=Math.Min((workingArea.Width-32*requested)/466f,
                                 (workingArea.Height-56*requested)/LogicalHeight);
        float next=Math.Min(requested,Math.Max(.8f,available));
        if(scale==next)return;
        scale=next;
        SuspendLayout();
        try { Relayout(); }
        finally { ResumeLayout(true); }
        Invalidate(true);
    }
    protected override void OnLoad(EventArgs e)
    {
        Fit(DeviceDpi,Screen.FromControl(this).WorkingArea.Size);
        base.OnLoad(e);
    }
    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        Fit(e.DeviceDpiNew,Screen.FromRectangle(e.SuggestedRectangle).WorkingArea.Size);
    }
}
