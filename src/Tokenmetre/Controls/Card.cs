namespace Tokenmetre;

/// <summary>A rounded "sheet" with an optional title and subtitle drawn at the top.</summary>
public class Card : Panel
{
    private string _title;
    private string _subtitle;
    private bool _dark;

    public Card()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        BackColor = Theme.Sheet;
        Padding = new Padding(18);
        Margin = new Padding(0, 0, 0, 16);
    }

    public string Title { get => _title; set { _title = value; UpdatePadding(); Invalidate(); } }
    public string Subtitle { get => _subtitle; set { _subtitle = value; UpdatePadding(); Invalidate(); } }

    /// <summary>Navy variant (used for the console and the meter).</summary>
    public bool Dark
    {
        get => _dark;
        set { _dark = value; BackColor = value ? Theme.Ink : Theme.Sheet; Invalidate(); }
    }

    private void UpdatePadding()
    {
        var top = 18;
        if (!string.IsNullOrEmpty(_title)) top += 26;
        if (!string.IsNullOrEmpty(_subtitle)) top += 20;
        if (top > 18) top += 8;
        Padding = new Padding(18, top, 18, 16);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        Theme.Smooth(e.Graphics);
        e.Graphics.Clear(Parent?.BackColor ?? Theme.Paper);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Theme.Rounded(r, 8);
        using var fill = new SolidBrush(BackColor);
        e.Graphics.FillPath(fill, path);
        if (!_dark)
        {
            using var pen = new Pen(Theme.Rule);
            e.Graphics.DrawPath(pen, path);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Theme.Smooth(g);
        var y = 16f;
        if (!string.IsNullOrEmpty(_title))
        {
            using var b = new SolidBrush(_dark ? Color.White : Theme.Ink);
            g.DrawString(_title, Theme.Semi(12.5f), b, 16, y);
            y += 28;
        }
        if (!string.IsNullOrEmpty(_subtitle))
        {
            using var b = new SolidBrush(_dark ? Theme.OnInkMuted : Theme.Ink2);
            g.DrawString(_subtitle, Theme.Ui(9f), b, 17, y);
        }
    }

    /// <summary>Adds a styled DataGridView that fills the card.</summary>
    public DataGridView AddGrid()
    {
        var grid = new DataGridView { Dock = DockStyle.Fill };
        Theme.StyleGrid(grid);
        Controls.Add(grid);
        return grid;
    }
}
