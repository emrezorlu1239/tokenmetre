namespace Tokenmetre;

/// <summary>Sidebar navigation item with an amber marker when active.</summary>
public sealed class NavButton : Control
{
    private bool _active, _hover;

    public NavButton(string text)
    {
        Text = text;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = 40;
        Dock = DockStyle.Top;
        Cursor = Cursors.Hand;
        Margin = new Padding(0);
    }

    public bool Active { get => _active; set { _active = value; Invalidate(); } }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Smooth(g);
        g.Clear(Theme.Ink);
        var r = new RectangleF(12, 3, Width - 24, Height - 6);
        if (_active || _hover)
        {
            using var path = Theme.Rounded(r, 5);
            using var b = new SolidBrush(Color.FromArgb(_active ? 30 : 15, 255, 255, 255));
            g.FillPath(b, path);
        }
        if (_active)
        {
            using var marker = new SolidBrush(Theme.Signal);
            g.FillRectangle(marker, 12, 9, 3, Height - 18);
        }
        using var text = new SolidBrush(_active || _hover ? Color.White : Theme.OnInk);
        var fmt = new StringFormat { LineAlignment = StringAlignment.Center };
        g.DrawString(Text, _active ? Theme.Semi(10f) : Theme.Ui(10f), text, new RectangleF(26, 0, Width - 30, Height), fmt);
    }
}

/// <summary>Small uppercase-free group caption in the sidebar.</summary>
public sealed class NavCaption : Control
{
    public NavCaption(string text)
    {
        Text = text;
        Height = 34;
        Dock = DockStyle.Top;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Theme.Ink);
        using var b = new SolidBrush(ColorTranslator.FromHtml("#7F8AA8"));
        e.Graphics.DrawString(Text, Theme.Ui(8.5f), b, 24, 14);
    }
}
