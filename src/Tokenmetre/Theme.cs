using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;

namespace Tokenmetre;

/// <summary>
/// Visual identity: a utility meter for AI usage. Navy ink on cool paper,
/// amber as the signal colour for budget consumption, monospaced readings.
/// </summary>
public static class Theme
{
    public static readonly Color Paper = ColorTranslator.FromHtml("#E6EAF0");
    public static readonly Color Sheet = ColorTranslator.FromHtml("#F8FAFC");
    public static readonly Color Ink = ColorTranslator.FromHtml("#14213D");
    public static readonly Color InkDeep = ColorTranslator.FromHtml("#0E1830");
    public static readonly Color Ink2 = ColorTranslator.FromHtml("#4B587A");
    public static readonly Color Ink3 = ColorTranslator.FromHtml("#7D88A3");
    public static readonly Color OnInk = ColorTranslator.FromHtml("#C3CBDD");
    public static readonly Color OnInkMuted = ColorTranslator.FromHtml("#8E9ABA");
    public static readonly Color Rule = ColorTranslator.FromHtml("#CBD3DF");
    public static readonly Color RuleSoft = ColorTranslator.FromHtml("#DCE2EA");
    public static readonly Color Signal = ColorTranslator.FromHtml("#E89A0B");
    public static readonly Color SignalSoft = ColorTranslator.FromHtml("#FCEFD3");
    public static readonly Color Cobalt = ColorTranslator.FromHtml("#2F55D4");
    public static readonly Color CobaltSoft = ColorTranslator.FromHtml("#E3E9FB");
    public static readonly Color Cool = ColorTranslator.FromHtml("#5B8CFF");
    public static readonly Color Hot = ColorTranslator.FromHtml("#E5533F");
    public static readonly Color Danger = ColorTranslator.FromHtml("#B8322A");
    public static readonly Color DangerSoft = ColorTranslator.FromHtml("#F7E1DF");
    public static readonly Color Ok = ColorTranslator.FromHtml("#17806A");
    public static readonly Color OkSoft = ColorTranslator.FromHtml("#DDF1EC");

    public static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static readonly Dictionary<string, Font> Cache = new();
    private static string _mono;

    public static string MonoFamily
    {
        get
        {
            if (_mono != null) return _mono;
            using var fonts = new InstalledFontCollection();
            _mono = fonts.Families.Any(f => f.Name == "Cascadia Mono") ? "Cascadia Mono" : "Consolas";
            return _mono;
        }
    }

    private static Font Get(string family, float size, FontStyle style)
    {
        var key = $"{family}|{size}|{style}";
        if (!Cache.TryGetValue(key, out var f))
        {
            f = new Font(family, size, style, GraphicsUnit.Point);
            Cache[key] = f;
        }
        return f;
    }

    public static Font Ui(float size, FontStyle style = FontStyle.Regular) => Get("Segoe UI", size, style);
    public static Font Semi(float size) => Get("Segoe UI Semibold", size, FontStyle.Regular);
    public static Font Display(float size) => Get("Segoe UI", size, FontStyle.Bold);
    public static Font Mono(float size, FontStyle style = FontStyle.Regular) => Get(MonoFamily, size, style);

    // ------------------------------------------------------------------ formatting
    public static string Usd(object value, int digits = 4)
    {
        var v = Db.Dec(value);
        var sign = v < 0 ? "−" : "";
        v = Math.Abs(v);
        if (v != 0 && v < 0.0001m) return sign + "$" + v.ToString("0.000000", Inv);
        return sign + "$" + v.ToString("#,0." + new string('0', digits), Inv);
    }

    public static string Num(object value) =>
        Db.Long(value).ToString("#,0", Inv).Replace(",", ".");

    public static readonly string[] Months =
        { "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık" };

    public static string Month(DateTime d) => $"{Months[d.Month - 1]} {d.Year}";

    // ------------------------------------------------------------------ drawing
    public static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        var d = radius * 2;
        if (d <= 0) { path.AddRectangle(r); return path; }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void Smooth(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    }

    public static Color Mix(Color a, Color b, float t) => Color.FromArgb(
        (int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t),
        (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    // ------------------------------------------------------------------ standard controls
    public static void StyleGrid(DataGridView g)
    {
        g.BackgroundColor = Sheet;
        g.BorderStyle = BorderStyle.None;
        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        g.EnableHeadersVisualStyles = false;
        g.ColumnHeadersDefaultCellStyle.BackColor = Sheet;
        g.ColumnHeadersDefaultCellStyle.ForeColor = Ink2;
        g.ColumnHeadersDefaultCellStyle.Font = Semi(9f);
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Sheet;
        g.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
        g.ColumnHeadersHeight = 34;
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        g.DefaultCellStyle.BackColor = Sheet;
        g.DefaultCellStyle.ForeColor = Ink;
        g.DefaultCellStyle.Font = Ui(9.75f);
        g.DefaultCellStyle.SelectionBackColor = CobaltSoft;
        g.DefaultCellStyle.SelectionForeColor = Ink;
        g.DefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
        g.AlternatingRowsDefaultCellStyle.BackColor = ColorTranslator.FromHtml("#F1F4F8");
        g.GridColor = RuleSoft;
        g.RowTemplate.Height = 32;
        g.RowHeadersVisible = false;
        g.AllowUserToAddRows = false;
        g.AllowUserToDeleteRows = false;
        g.AllowUserToResizeRows = false;
        g.ReadOnly = true;
        g.MultiSelect = false;
        g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
    }

    /// <summary>Makes numeric columns right-aligned with tabular formatting.</summary>
    public static void AlignNumbers(DataGridView g, params string[] columns)
    {
        foreach (var name in columns)
        {
            if (!g.Columns.Contains(name)) continue;
            g.Columns[name].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            g.Columns[name].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            g.Columns[name].DefaultCellStyle.Font = Mono(9.5f);
        }
    }

    public static Button MakeButton(string text, ButtonKind kind = ButtonKind.Primary)
    {
        var b = new Button
        {
            Text = text,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(12, 4, 12, 4),
            Margin = new Padding(0, 0, 8, 0),
            FlatStyle = FlatStyle.Flat,
            Font = Semi(9.5f),
            Cursor = Cursors.Hand,
            Height = 36,
        };
        switch (kind)
        {
            case ButtonKind.Primary:
                b.BackColor = Ink; b.ForeColor = Color.White;
                b.FlatAppearance.BorderColor = Ink;
                b.FlatAppearance.MouseOverBackColor = InkDeep;
                break;
            case ButtonKind.Signal:
                b.BackColor = Signal; b.ForeColor = Ink;
                b.FlatAppearance.BorderColor = Signal;
                b.FlatAppearance.MouseOverBackColor = ColorTranslator.FromHtml("#F5AE2A");
                break;
            case ButtonKind.Ghost:
                b.BackColor = Sheet; b.ForeColor = Ink;
                b.FlatAppearance.BorderColor = Rule;
                b.FlatAppearance.MouseOverBackColor = Color.White;
                break;
            case ButtonKind.Danger:
                b.BackColor = Sheet; b.ForeColor = Danger;
                b.FlatAppearance.BorderColor = ColorTranslator.FromHtml("#E2B4AF");
                b.FlatAppearance.MouseOverBackColor = DangerSoft;
                break;
        }
        return b;
    }

    public static Label MakeLabel(string text, Font font, Color color) => new()
    {
        Text = text, Font = font, ForeColor = color, AutoSize = true, BackColor = Color.Transparent,
    };

    public static void StyleInput(Control c)
    {
        c.Font = Ui(10f);
        c.ForeColor = Ink;
        if (c is TextBox t) { t.BorderStyle = BorderStyle.FixedSingle; t.BackColor = Color.White; }
        if (c is ComboBox cb) { cb.FlatStyle = FlatStyle.Flat; cb.BackColor = Color.White; cb.DropDownStyle = ComboBoxStyle.DropDownList; }
        if (c is NumericUpDown n) { n.BorderStyle = BorderStyle.FixedSingle; n.BackColor = Color.White; }
    }

    public static void ShowError(IWin32Window owner, string message)
    {
        using var dlg = new FormDialog("İşlem yapılamadı", message, "Tamam") { ShowCancel = false };
        dlg.ShowDialog(owner);
    }
}

public enum ButtonKind { Primary, Signal, Ghost, Danger }
