using System.Drawing.Drawing2D;

namespace Tokenmetre;

/// <summary>
/// The panel's hero: a utility-meter style budget gauge. A large monospaced
/// reading, three side readouts and a ticked bar that fills with an animation.
/// The bar turns amber past 80 % and red at 100 %.
/// </summary>
public sealed class BudgetMeter : Control
{
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private float _shown;      // animated fill, 0..1+
    private float _target;

    public string Caption { get; set; } = "";
    public decimal Spent { get; private set; }
    public decimal? Limit { get; private set; }
    public decimal? Remaining { get; set; }
    public long Calls { get; set; }
    public long Tokens { get; set; }

    public BudgetMeter()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = 210;
        _timer.Tick += (_, _) =>
        {
            _shown += (_target - _shown) * 0.12f;
            if (Math.Abs(_target - _shown) < 0.002f) { _shown = _target; _timer.Stop(); }
            Invalidate();
        };
    }

    public void SetReading(decimal spent, decimal? limit)
    {
        Spent = spent;
        Limit = limit;
        _target = limit.HasValue && limit.Value > 0 ? (float)(spent / limit.Value) : 0f;
        _shown = 0f;
        _timer.Start();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Smooth(g);
        g.Clear(Parent?.BackColor ?? Theme.Paper);
        using (var path = Theme.Rounded(new RectangleF(0, 0, Width - 1, Height - 1), 10))
        using (var bg = new SolidBrush(Theme.Ink))
            g.FillPath(bg, path);

        const float pad = 26;
        using var muted = new SolidBrush(Theme.OnInkMuted);
        using var white = new SolidBrush(Color.White);

        var pct = Limit.HasValue ? (float)(Spent / Math.Max(0.0000001m, Limit.Value) * 100m) : 0f;
        var caption = Caption + (Limit.HasValue ? $"  ·  limitin %{pct:0} kadarı kullanıldı" : "  ·  bu dönem için bütçe tanımlı değil");
        g.DrawString(caption, Theme.Ui(9.5f), muted, pad, 22);

        // big reading
        var reading = Theme.Usd(Spent);
        var big = Theme.Mono(30f);
        g.DrawString(reading, big, white, pad - 4, 44);
        var w = g.MeasureString(reading, big).Width;
        var small = Limit.HasValue ? "/ " + Theme.Usd(Limit.Value, 2) : "";
        g.DrawString(small, Theme.Mono(14f), muted, pad - 4 + w, 62);

        // side readouts
        var items = new (string Label, string Value)[]
        {
            ("Bu ay kalan", Remaining.HasValue ? Theme.Usd(Remaining.Value) : "—"),
            ("Çağrı", Theme.Num(Calls)),
            ("Token", Theme.Num(Tokens)),
        };
        var x = Width - pad;
        for (var i = items.Length - 1; i >= 0; i--)
        {
            var valueFont = Theme.Mono(14f);
            var vw = Math.Max(g.MeasureString(items[i].Value, valueFont).Width, g.MeasureString(items[i].Label, Theme.Ui(9f)).Width);
            x -= vw;
            var fmt = new StringFormat { Alignment = StringAlignment.Far };
            g.DrawString(items[i].Label, Theme.Ui(9f), muted, new RectangleF(x, 28, vw, 20), fmt);
            g.DrawString(items[i].Value, valueFont, white, new RectangleF(x - 10, 48, vw + 10, 28), fmt);
            x -= 30;
        }

        // the ticked bar
        var barTop = Height - 82f;
        var left = pad;
        var width = Width - pad * 2;
        using (var track = new SolidBrush(Color.FromArgb(22, 255, 255, 255)))
            g.FillRectangle(track, left, barTop, width, 16);
        var fill = Math.Min(1f, _shown);
        var color = _target >= 1f ? Theme.Hot : _target >= 0.8f ? Theme.Signal : Theme.Cool;
        using (var fb = new SolidBrush(color))
            g.FillRectangle(fb, left, barTop, width * fill, 16);

        for (var i = 0; i <= 10; i++)
        {
            var tx = left + width * i / 10f;
            var major = i == 0 || i == 5 || i == 10;
            var warn = i == 8;
            using var pen = new Pen(warn ? Theme.Signal : Color.FromArgb(major ? 90 : 45, 255, 255, 255), warn ? 2f : 1f);
            g.DrawLine(pen, tx, barTop - (warn ? 8 : major ? 5 : 2), tx, barTop + 16 + (warn ? 8 : major ? 5 : 2));
        }
        var lbl = Theme.Mono(8.5f);
        g.DrawString("0", lbl, muted, left - 2, barTop + 26);
        g.DrawString("%50", lbl, muted, left + width * 0.5f - 12, barTop + 26);
        using (var amber = new SolidBrush(Theme.Signal))
            g.DrawString("%80 uyarı", lbl, amber, left + width * 0.8f + 4, barTop + 26);
        g.DrawString("%100", lbl, muted, left + width - 30, barTop + 26);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}
