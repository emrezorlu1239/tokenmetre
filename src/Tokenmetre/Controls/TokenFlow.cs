namespace Tokenmetre;

/// <summary>
/// The start screen's animation: prompt tokens (blue) stream into model nodes
/// and leave as cost (amber) towards the meter on the right edge.
/// Also draws the headline and live figures, so no transparent labels are needed.
/// </summary>
public sealed class TokenFlow : Control
{
    private sealed class Particle
    {
        public int Node;
        public float Y0, Cx, Cy, Oy, T, V;
    }

    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 16 };
    private readonly Random _rnd = new(7);
    private readonly List<Particle> _particles = new();
    private PointF[] _nodes = Array.Empty<PointF>();
    private float[] _radius = Array.Empty<float>();
    private int _frame;

    public string Headline { get; set; } = "Her token'ın bir bedeli var.";
    public string Lead { get; set; } = "";
    public (string Value, string Label)[] Facts { get; set; } = Array.Empty<(string, string)>();
    public string Odometer { get; set; } = "";
    public string OdometerCaption { get; set; } = "token ölçüldü";

    public TokenFlow()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Ink;
        _timer.Tick += (_, _) => { Step(); _frame++; Invalidate(); };
    }

    public void Start() { Layout2(); _timer.Start(); }

    protected override void OnResize(EventArgs e) { base.OnResize(e); Layout2(); }

    private void Layout2()
    {
        if (Width < 10 || Height < 10) return;
        const int n = 5;
        _nodes = new PointF[n];
        _radius = new float[n];
        for (var i = 0; i < n; i++)
        {
            _nodes[i] = new PointF(Width * (0.70f + 0.07f * (float)Math.Sin(i * 2.1)), Height * (0.16f + 0.62f * i / (n - 1)));
            _radius[i] = 12 + (i % 3) * 6;
        }
        _particles.Clear();
        for (var i = 0; i < 520; i++) { var p = new Particle(); Spawn(p, true); _particles.Add(p); }
    }

    private float R(float a, float b) => a + (float)_rnd.NextDouble() * (b - a);

    private void Spawn(Particle p, bool initial)
    {
        p.Node = _rnd.Next(_nodes.Length);
        p.Y0 = R(Height * 0.05f, Height * 0.95f);
        p.Cx = R(Width * 0.25f, Width * 0.5f);
        p.Cy = (p.Y0 + _nodes[p.Node].Y) / 2 + R(-Height * 0.12f, Height * 0.12f);
        p.Oy = R(-14, 14);
        p.T = initial ? R(0, 1.7f) : 0;
        p.V = R(0.0035f, 0.0085f);
    }

    private void Step()
    {
        foreach (var p in _particles)
        {
            p.T += p.V;
            if (p.T > 1.7f) Spawn(p, false);
        }
    }

    private static float Bez(float a, float c, float b, float t) => (1 - t) * (1 - t) * a + 2 * (1 - t) * t * c + t * t * b;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Smooth(g);
        g.Clear(Theme.Ink);
        if (_nodes.Length == 0) return;

        using var blue = new SolidBrush(Color.FromArgb(200, Theme.Cool));
        using var amber = new SolidBrush(Theme.Signal);
        var outlet = new PointF(Width + 30, Height * 0.5f);
        foreach (var p in _particles)
        {
            var nd = _nodes[p.Node];
            float x, y;
            Brush b;
            if (p.T <= 1)
            {
                x = Bez(-20, p.Cx, nd.X, p.T);
                y = Bez(p.Y0, p.Cy, nd.Y, p.T);
                b = blue;
            }
            else
            {
                var t = (p.T - 1) / 0.7f;
                x = nd.X + (outlet.X - nd.X) * t;
                y = nd.Y + (outlet.Y + p.Oy - nd.Y) * t * t;
                b = amber;
            }
            g.FillRectangle(b, x, y, 2.6f, 2.6f);
        }

        for (var i = 0; i < _nodes.Length; i++)
        {
            var alpha = (int)(60 + 30 * Math.Sin(_frame / 40.0 + i));
            using var pen = new Pen(Color.FromArgb(alpha, 255, 255, 255), 1.2f);
            var r = _radius[i];
            g.DrawEllipse(pen, _nodes[i].X - r, _nodes[i].Y - r, r * 2, r * 2);
            g.FillEllipse(amber, _nodes[i].X - 3.5f, _nodes[i].Y - 3.5f, 7, 7);
        }

        // text layer
        using var white = new SolidBrush(Color.White);
        using var muted = new SolidBrush(Theme.OnInkMuted);
        using var lead = new SolidBrush(ColorTranslator.FromHtml("#AEB9D3"));
        DrawLogo(g, 40, 32);
        g.DrawString("Tokenmetre", Theme.Semi(13f), white, 76, 34);
        g.DrawString("Kurumsal", Theme.Ui(9f), muted, 182, 38);

        var headFont = Theme.Display(Math.Max(30f, Math.Min(50f, Width / 22f)));
        g.DrawString(Headline, headFont, white, new RectangleF(36, Height * 0.17f, Width * 0.52f, Height * 0.4f));
        var headSize = g.MeasureString(Headline, headFont, (int)(Width * 0.52f));
        g.DrawString(Lead, Theme.Ui(12f), lead, new RectangleF(40, Height * 0.17f + headSize.Height + 14, Width * 0.44f, 120));

        var fx = 40f;
        foreach (var (value, label) in Facts)
        {
            g.DrawString(value, Theme.Mono(15f), white, fx, Height - 76);
            g.DrawString(label, Theme.Ui(9f), muted, fx + 2, Height - 48);
            fx += Math.Max(110, g.MeasureString(label, Theme.Ui(9f)).Width + 30);
        }

        var odo = Theme.Mono(34f);
        var ow = g.MeasureString(Odometer, odo).Width;
        g.DrawString(Odometer, odo, white, Width - ow - 32, Height - 104);
        var cw = g.MeasureString(OdometerCaption, Theme.Ui(9f)).Width;
        g.DrawString(OdometerCaption, Theme.Ui(9f), muted, Width - cw - 40, Height - 50);
    }

    public static void DrawLogo(Graphics g, float x, float y, float size = 28)
    {
        using (var bg = new SolidBrush(Color.FromArgb(26, 255, 255, 255)))
        using (var path = Theme.Rounded(new RectangleF(x, y, size, size), size * 0.22f))
            g.FillPath(bg, path);
        var s = size / 32f;
        using var arc = new Pen(Color.White, 2.4f * s) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round };
        g.DrawArc(arc, x + 7 * s, y + 12 * s, 18 * s, 18 * s, 180, 180);
        using var needle = new Pen(Theme.Signal, 2.4f * s) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round };
        g.DrawLine(needle, x + 16 * s, y + 21 * s, x + 21 * s, y + 15 * s);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}
