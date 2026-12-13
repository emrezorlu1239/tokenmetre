using System.Data;

namespace Tokenmetre;

/// <summary>A value/text pair for combo boxes and choices.</summary>
public sealed record Opt(string Value, string Text)
{
    public override string ToString() => Text;
}

/// <summary>
/// Builds small add/edit dialogs from code: labelled fields stacked vertically,
/// an error line, and Save/Cancel. <see cref="OnSave"/> runs the SQL; if it throws,
/// the message (for example a trigger's RAISE) is shown and the dialog stays open.
/// </summary>
public sealed class FormDialog : Form
{
    private const int FieldWidth = 440;
    private readonly FlowLayoutPanel _body;
    private readonly Label _error;
    private readonly Dictionary<string, Control> _fields = new();
    private readonly Dictionary<string, Control> _rows = new();
    private readonly List<(ComboBox Box, object Value)> _pendingSelections = new();

    private readonly Button _cancel;

    public Action<FormDialog> OnSave { get; set; }

    /// <summary>Hides "Vazgeç" for message-only dialogs.</summary>
    public bool ShowCancel { get => _cancel.Visible; set => _cancel.Visible = value; }

    public FormDialog(string title, string intro = null, string saveText = "Kaydet")
    {
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Sheet;
        Font = Theme.Ui(10f);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(24, 20, 24, 20);

        var root = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, BackColor = Theme.Sheet,
        };
        Controls.Add(root);

        root.Controls.Add(Theme.MakeLabel(title, Theme.Semi(15f), Theme.Ink));
        if (!string.IsNullOrEmpty(intro))
        {
            var l = Theme.MakeLabel(intro, Theme.Ui(9.5f), Theme.Ink2);
            l.MaximumSize = new Size(FieldWidth, 0);
            l.Margin = new Padding(0, 4, 0, 6);
            root.Controls.Add(l);
        }

        _body = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 10, 0, 0), BackColor = Theme.Sheet,
        };
        root.Controls.Add(_body);

        _error = new Label
        {
            AutoSize = true, MaximumSize = new Size(FieldWidth, 0), ForeColor = Theme.Danger,
            BackColor = Theme.DangerSoft, Padding = new Padding(10, 8, 10, 8), Visible = false,
            Margin = new Padding(0, 4, 0, 8), Font = Theme.Ui(9.5f),
        };
        root.Controls.Add(_error);

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Width = FieldWidth,
            Margin = new Padding(0, 8, 0, 0), BackColor = Theme.Sheet,
        };
        var save = Theme.MakeButton(saveText);
        var cancel = _cancel = Theme.MakeButton("Vazgeç", ButtonKind.Ghost);
        save.Margin = new Padding(8, 0, 0, 0);
        cancel.Margin = new Padding(0);
        save.Click += (_, _) => Save();
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        buttons.Controls.Add(save);
        buttons.Controls.Add(cancel);
        root.Controls.Add(buttons);
        AcceptButton = save;
        CancelButton = cancel;
    }

    private void Save()
    {
        _error.Visible = false;
        try
        {
            OnSave?.Invoke(this);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex) when (ex is DbError || ex is InvalidOperationException || ex is FormatException)
        {
            _error.Text = ex.Message;
            _error.Visible = true;
        }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        foreach (var (box, value) in _pendingSelections)
        {
            if (value == null) continue;
            if (box.DataSource != null) box.SelectedValue = value;
            else
            {
                foreach (var item in box.Items)
                    if (item is Opt o && o.Value == value.ToString()) { box.SelectedItem = item; break; }
            }
        }
    }

    // ------------------------------------------------------------------ field builders
    private T AddRow<T>(string key, string label, T input, string hint = null) where T : Control
    {
        var row = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true,
            Margin = new Padding(0, 0, 0, 12), BackColor = Theme.Sheet,
        };
        row.Controls.Add(new Label { Text = label, AutoSize = true, Font = Theme.Semi(9f), ForeColor = Theme.Ink2, Margin = new Padding(0, 0, 0, 4) });
        input.Width = FieldWidth;
        input.Margin = new Padding(0);
        Theme.StyleInput(input);
        row.Controls.Add(input);
        if (!string.IsNullOrEmpty(hint))
            row.Controls.Add(new Label { Text = hint, AutoSize = true, MaximumSize = new Size(FieldWidth, 0), Font = Theme.Ui(8.5f), ForeColor = Theme.Ink3, Margin = new Padding(0, 4, 0, 0) });
        _body.Controls.Add(row);
        _fields[key] = input;
        _rows[key] = row;
        return input;
    }

    public TextBox AddText(string key, string label, string value = "", bool multiline = false, string hint = null)
    {
        var box = new TextBox { Text = value ?? "", Multiline = multiline };
        if (multiline) { box.Height = 96; box.ScrollBars = ScrollBars.Vertical; }
        return AddRow(key, label, box, hint);
    }

    public ComboBox AddCombo(string key, string label, DataTable data, string display, string value, object selected = null, string hint = null)
    {
        var box = new ComboBox { DisplayMember = display, ValueMember = value, DataSource = data };
        AddRow(key, label, box, hint);
        _pendingSelections.Add((box, selected));
        return box;
    }

    public ComboBox AddOptions(string key, string label, IEnumerable<Opt> options, string selected = null, string hint = null)
    {
        var box = new ComboBox();
        foreach (var o in options) box.Items.Add(o);
        if (box.Items.Count > 0) box.SelectedIndex = 0;
        AddRow(key, label, box, hint);
        _pendingSelections.Add((box, selected));
        return box;
    }

    public NumericUpDown AddNumber(string key, string label, decimal value, decimal min, decimal max, int decimals = 0, string hint = null)
    {
        var n = new NumericUpDown
        {
            Minimum = min, Maximum = max, DecimalPlaces = decimals,
            Increment = decimals == 0 ? 1 : (decimal)Math.Pow(10, -Math.Min(decimals, 2)),
            Value = Math.Min(max, Math.Max(min, value)), ThousandsSeparator = false,
        };
        return AddRow(key, label, n, hint);
    }

    /// <summary>Two or more large toggle buttons (used for the inheritance subtype choice).</summary>
    public void AddChoice(string key, string label, Opt[] options, Action<string> onChange)
    {
        var holder = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Sheet, Height = 48 };
        var w = (FieldWidth - 10 * (options.Length - 1)) / options.Length;
        RadioButton first = null;
        foreach (var o in options)
        {
            var rb = new RadioButton
            {
                Text = o.Text, Tag = o.Value, Appearance = Appearance.Button, FlatStyle = FlatStyle.Flat,
                Width = w, Height = 44, TextAlign = ContentAlignment.MiddleCenter, Font = Theme.Semi(10f),
                BackColor = Color.White, ForeColor = Theme.Ink, Margin = new Padding(0, 0, 10, 0), Cursor = Cursors.Hand,
            };
            rb.FlatAppearance.BorderColor = Theme.Rule;
            rb.FlatAppearance.CheckedBackColor = Theme.Ink;
            rb.CheckedChanged += (_, _) =>
            {
                rb.ForeColor = rb.Checked ? Color.White : Theme.Ink;
                if (rb.Checked) { holder.Tag = o.Value; onChange?.Invoke(o.Value); }
            };
            holder.Controls.Add(rb);
            first ??= rb;
        }
        var row = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Margin = new Padding(0, 0, 0, 14), BackColor = Theme.Sheet };
        row.Controls.Add(new Label { Text = label, AutoSize = true, Font = Theme.Semi(9f), ForeColor = Theme.Ink2, Margin = new Padding(0, 0, 0, 4) });
        row.Controls.Add(holder);
        _body.Controls.Add(row);
        _fields[key] = holder;
        _rows[key] = row;
        Shown += (_, _) => { if (first != null) first.Checked = true; };
    }

    public void SetVisible(string key, bool visible)
    {
        if (_rows.TryGetValue(key, out var row)) row.Visible = visible;
    }

    // ------------------------------------------------------------------ getters
    public string S(string key)
    {
        var c = _fields[key];
        if (c is ComboBox cb) return cb.SelectedItem is Opt o ? o.Value : Db.Str(cb.SelectedValue);
        if (c is FlowLayoutPanel f) return Db.Str(f.Tag);
        return c.Text.Trim();
    }

    public decimal N(string key) => ((NumericUpDown)_fields[key]).Value;

    public int I(string key)
    {
        var c = _fields[key];
        if (c is NumericUpDown n) return (int)n.Value;
        var s = S(key);
        if (!int.TryParse(s, out var v)) throw new InvalidOperationException("Lütfen bir seçim yapın.");
        return v;
    }

    /// <summary>Text value or null when empty (for nullable columns).</summary>
    public object OrNull(string key)
    {
        var s = S(key);
        return string.IsNullOrWhiteSpace(s) ? null : s;
    }

    public void Require(params string[] keys)
    {
        foreach (var k in keys)
            if (string.IsNullOrWhiteSpace(S(k)))
                throw new InvalidOperationException("Zorunlu alanları doldurun.");
    }
}
