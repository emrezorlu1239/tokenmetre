namespace Tokenmetre;

/// <summary>Monthly spend (navy bars) against the budget limit (amber steps). Bars grow on load.</summary>
public sealed class SpendChart : Control
{
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private float _grow = 1f;
    private List<(string Label, double Spent, double Limit)> _data = new();

    public SpendChart()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Sheet;
        _timer.Tick += (_, _) =>
        {
            _grow += (1f - _grow) * 0.14f;
            if (_grow > 0.995f) { _grow = 1f; _timer.Stop(); }
            Invalidate();
        };
    }

    public void SetData(IEnumerable<(string Label, double Spent, double Limit)> data)
    {
        _data = data.ToList();
        _grow = 0f;
        _timer.Start();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Smooth(g);
        g.Clear(BackColor);
        if (_data.Count == 0) return;

        float left = 52, right = 12, top = 10, bottom = 52;
        var plotW = Width - left - right;
        var plotH = Height - top - bottom;
        var max = Math.Max(_data.Max(d => Math.Max(d.Spent, d.Limit)), 0.01) * 1.12;

        using var grid = new Pen(Theme.RuleSoft);
        using var axisText = new SolidBrush(Theme.Ink2);
        var small = Theme.Ui(8.5f);
        for (var i = 0; i <= 4; i++)
        {
            var v = max * i / 4;
            var y = top + plotH - (float)(v / max) * plotH;
            g.DrawLine(grid, left, y, left + plotW, y);
            g.DrawString("$" + v.ToString("0.00", Theme.Inv), small, axisText, 4, y - 8);
        }

        var slot = plotW / _data.Count;
        var barW = Math.Min(42, slot * 0.5f);
        using var bar = new SolidBrush(Theme.Ink);
        using var limitPen = new Pen(Theme.Signal, 2.4f);
        using var dot = new SolidBrush(Theme.Signal);
        var center = new StringFormat { Alignment = StringAlignment.Center };
        for (var i = 0; i < _data.Count; i++)
        {
            var d = _data[i];
            var cx = left + slot * i + slot / 2;
            var h = (float)(d.Spent / max) * plotH * _grow;
            g.FillRectangle(bar, cx - barW / 2, top + plotH - h, barW, h);
            var ly = top + plotH - (float)(d.Limit / max) * plotH;
            g.DrawLine(limitPen, cx - slot / 2 + 6, ly, cx + slot / 2 - 6, ly);
            g.FillEllipse(dot, cx - 4, ly - 4, 8, 8);
            g.DrawString(d.Label, small, axisText, new RectangleF(cx - slot / 2, top + plotH + 6, slot, 18), center);
        }

        // legend
        var ly2 = Height - 20;
        g.FillRectangle(bar, left, ly2, 12, 12);
        g.DrawString("Harcanan", small, axisText, left + 16, ly2 - 2);
        g.FillRectangle(dot, left + 100, ly2, 12, 12);
        g.DrawString("Bütçe limiti", small, axisText, left + 116, ly2 - 2);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>Cost (log scale) against average rating, one labelled point per model.</summary>
public sealed class CostQualityChart : Control
{
    private List<(string Label, double Cost, double Rating)> _points = new();

    public CostQualityChart()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Sheet;
    }

    public void SetData(IEnumerable<(string Label, double Cost, double Rating)> points)
    {
        _points = points.Where(p => p.Cost > 0).ToList();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Smooth(g);
        g.Clear(BackColor);
        float left = 52, right = 150, top = 12, bottom = 48;
        var plotW = Width - left - right;
        var plotH = Height - top - bottom;
        var small = Theme.Ui(8.5f);
        using var grid = new Pen(Theme.RuleSoft);
        using var text = new SolidBrush(Theme.Ink2);

        // y: rating 1..5
        for (var r = 1; r <= 5; r++)
        {
            var y = top + plotH - (r - 1) / 4f * plotH;
            g.DrawLine(grid, left, y, left + plotW, y);
            g.DrawString(r.ToString(), small, text, left - 18, y - 8);
        }
        g.DrawString("Ortalama puan", small, text, 2, top - 2);

        if (_points.Count == 0)
        {
            g.DrawString("Puanlanmış çağrı yok.", Theme.Ui(10f), text, left + 10, top + plotH / 2);
            return;
        }

        var lo = Math.Log10(_points.Min(p => p.Cost)) - 0.3;
        var hi = Math.Log10(_points.Max(p => p.Cost)) + 0.3;
        if (hi - lo < 0.5) { lo -= 0.25; hi += 0.25; }
        float X(double cost) => left + (float)((Math.Log10(cost) - lo) / (hi - lo)) * plotW;

        for (var p = Math.Ceiling(lo); p <= Math.Floor(hi); p++)
        {
            var x = X(Math.Pow(10, p));
            g.DrawLine(grid, x, top, x, top + plotH);
            g.DrawString("$" + Math.Pow(10, p).ToString("0.######", Theme.Inv), small, text, x - 18, top + plotH + 6);
        }
        g.DrawString("Çağrı başına ortalama maliyet (log ölçek)", small, text, left, Height - 20);

        using var dot = new SolidBrush(Theme.Ink);
        using var label = new SolidBrush(Theme.Ink);
        foreach (var pt in _points)
        {
            var x = X(pt.Cost);
            var y = top + plotH - (float)((pt.Rating - 1) / 4.0) * plotH;
            g.FillEllipse(dot, x - 6, y - 6, 12, 12);
            g.DrawString(pt.Label, Theme.Ui(9f), label, x + 9, y - 9);
        }
    }
}
