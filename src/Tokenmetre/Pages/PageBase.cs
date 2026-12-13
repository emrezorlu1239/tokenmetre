using System.Data;
using System.Globalization;

namespace Tokenmetre;

/// <summary>Base for every screen: title, subtitle and Reload() which re-reads from the database.</summary>
public abstract class PageBase : UserControl
{
    protected PageBase()
    {
        BackColor = Theme.Paper;
        DoubleBuffered = true;
        Font = Theme.Ui(10f);
    }

    public abstract string Title { get; }
    public abstract string Subtitle { get; }
    public abstract void Reload();

    /// <summary>Runs a database action; shows the (trigger / constraint) message if it fails.</summary>
    protected bool Try(Action action)
    {
        try { action(); return true; }
        catch (DbError ex) { Theme.ShowError(FindForm(), ex.Message); return false; }
    }

    /// <summary>
    /// Asks before deleting. The DELETE runs inside the dialog, so if a foreign key
    /// blocks it the database's message is shown there and nothing is removed.
    /// </summary>
    protected bool ConfirmDelete(string title, string message, Action delete)
    {
        using var dlg = new FormDialog(title, message, "Sil");
        dlg.OnSave = _ => delete();
        return dlg.ShowDialog(FindForm()) == DialogResult.OK;
    }

    // ------------------------------------------------------------------ layout helpers
    protected static TableLayoutPanel Table(int columns, int rows)
    {
        return new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = columns, RowCount = rows,
            BackColor = Theme.Paper, Margin = new Padding(0), Padding = new Padding(0),
        };
    }

    protected static FlowLayoutPanel Toolbar(params Control[] items)
    {
        var f = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, BackColor = Theme.Paper,
            Margin = new Padding(0, 0, 0, 14), Padding = new Padding(0),
        };
        foreach (var c in items)
        {
            if (c is ComboBox or TextBox or DateTimePicker) c.Margin = new Padding(0, 4, 12, 0);
            f.Controls.Add(c);
        }
        return f;
    }

    protected static Label Caption(string text) => new()
    {
        Text = text, AutoSize = true, Font = Theme.Semi(9f), ForeColor = Theme.Ink2,
        Margin = new Padding(0, 10, 6, 0), BackColor = Theme.Paper,
    };

    /// <summary>A card holding a grid and a row of buttons under it.</summary>
    protected static Card GridCard(string title, string subtitle, out DataGridView grid, params Button[] buttons)
    {
        var card = new Card { Title = title, Subtitle = subtitle, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 14, 14) };
        var inner = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Theme.Sheet };
        inner.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        inner.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid = new DataGridView { Dock = DockStyle.Fill, Margin = new Padding(0) };
        Theme.StyleGrid(grid);
        inner.Controls.Add(grid, 0, 0);
        if (buttons.Length > 0)
        {
            var bar = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, BackColor = Theme.Sheet, Margin = new Padding(0, 12, 0, 0), WrapContents = true };
            foreach (var b in buttons) { b.Margin = new Padding(0, 0, 8, 4); bar.Controls.Add(b); }
            inner.Controls.Add(bar, 0, 1);
        }
        card.Controls.Add(inner);
        return card;
    }

    protected static ComboBox Combo(int width)
    {
        var c = new ComboBox { Width = width };
        Theme.StyleInput(c);
        return c;
    }

    // ------------------------------------------------------------------ grid helpers
    /// <summary>Binds data, hides id columns and formats money / integer columns.</summary>
    protected static void Bind(DataGridView grid, DataTable data, string[] money = null, string[] ints = null, string[] hidden = null)
    {
        grid.DataSource = data;
        foreach (DataGridViewColumn c in grid.Columns)
        {
            c.SortMode = DataGridViewColumnSortMode.Automatic;
            if (c.Name == "id" || c.Name.EndsWith("_id")) c.Visible = false;
        }
        foreach (var h in hidden ?? Array.Empty<string>())
            if (grid.Columns.Contains(h)) grid.Columns[h].Visible = false;
        foreach (var m in money ?? Array.Empty<string>())
        {
            if (!grid.Columns.Contains(m)) continue;
            grid.Columns[m].DefaultCellStyle.Format = "$#,0.0000";
            grid.Columns[m].DefaultCellStyle.FormatProvider = CultureInfo.InvariantCulture;
        }
        foreach (var i in ints ?? Array.Empty<string>())
        {
            if (!grid.Columns.Contains(i)) continue;
            grid.Columns[i].DefaultCellStyle.Format = "#,0";
            grid.Columns[i].DefaultCellStyle.FormatProvider = CultureInfo.GetCultureInfo("tr-TR");
        }
        Theme.AlignNumbers(grid, (money ?? Array.Empty<string>()).Concat(ints ?? Array.Empty<string>()).ToArray());
    }

    protected static int? SelectedId(DataGridView grid, string column = "id")
    {
        if (grid.CurrentRow?.DataBoundItem is DataRowView row && row.Row.Table.Columns.Contains(column) && row[column] is not DBNull)
            return Convert.ToInt32(row[column]);
        return null;
    }

    protected static DataRow SelectedRow(DataGridView grid) =>
        grid.CurrentRow?.DataBoundItem is DataRowView row ? row.Row : null;

    /// <summary>Paints a status column as a coloured pill.</summary>
    protected static void PillColumn(DataGridView grid, string column, Func<string, (Color Back, Color Fore)> colors)
    {
        grid.CellPainting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || grid.Columns[e.ColumnIndex].Name != column || e.Graphics == null) return;
            e.PaintBackground(e.CellBounds, true);
            var text = Db.Str(e.FormattedValue);
            if (text.Length > 0)
            {
                var (back, fore) = colors(text);
                var g = e.Graphics;
                Theme.Smooth(g);
                var font = Theme.Semi(8.5f);
                var size = g.MeasureString(text, font);
                var r = new RectangleF(e.CellBounds.X + 8, e.CellBounds.Y + (e.CellBounds.Height - 20) / 2f, size.Width + 12, 20);
                using var path = Theme.Rounded(r, 10);
                using var b = new SolidBrush(back);
                g.FillPath(b, path);
                using var f = new SolidBrush(fore);
                g.DrawString(text, font, f, r.X + 6, r.Y + 2);
            }
            e.Handled = true;
        };
    }

    protected static (Color, Color) StatusColors(string s) => s switch
    {
        "Aktif" or "Başarılı" or "AKTIF" => (Theme.OkSoft, Theme.Ok),
        "Hata" or "Bütçe doldu" => (Theme.DangerSoft, Theme.Danger),
        "API" => (Theme.CobaltSoft, ColorTranslator.FromHtml("#20399A")),
        "Lokal" => (ColorTranslator.FromHtml("#E7E3F6"), ColorTranslator.FromHtml("#4A3891")),
        "%80" => (Theme.SignalSoft, ColorTranslator.FromHtml("#7A4F00")),
        "%100" => (Theme.DangerSoft, Theme.Danger),
        _ => (ColorTranslator.FromHtml("#E4E7EC"), ColorTranslator.FromHtml("#5A6378")),
    };

    /// <summary>Month options from two months back to three ahead, for budget dialogs.</summary>
    protected static IEnumerable<Opt> MonthOptions()
    {
        var first = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        for (var i = -2; i <= 3; i++)
        {
            var d = first.AddMonths(i);
            yield return new Opt(d.ToString("yyyy-MM-dd"), Theme.Month(d) + (i == 0 ? " (bu ay)" : ""));
        }
    }
}
