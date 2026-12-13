namespace Tokenmetre;

/// <summary>Shell: navy sidebar with navigation, a page header and the page host.</summary>
public sealed class MainForm : Form
{
    private readonly Panel _host = new() { Dock = DockStyle.Fill, BackColor = Theme.Paper, Padding = new Padding(0) };
    private readonly Label _title = new() { AutoSize = true, Font = Theme.Display(20f), ForeColor = Theme.Ink, BackColor = Theme.Paper };
    private readonly Label _subtitle = new() { AutoSize = true, Font = Theme.Ui(10f), ForeColor = Theme.Ink2, BackColor = Theme.Paper, MaximumSize = new Size(900, 0) };
    private readonly Dictionary<string, PageBase> _pages = new();
    private readonly List<(NavButton Button, Func<PageBase> Create)> _nav = new();
    private PageBase _current;

    public MainForm()
    {
        Text = "Tokenmetre — Yapay Zekâ Maliyet Takip Sistemi";
        Size = new Size(1400, 900);
        MinimumSize = new Size(1180, 760);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Paper;
        Font = Theme.Ui(10f);
        DoubleBuffered = true;

        // ---------------------------------------------------------- content area
        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Theme.Paper,
            Padding = new Padding(32, 24, 32, 24),
        };
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var header = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Dock = DockStyle.Fill, BackColor = Theme.Paper, Margin = new Padding(0, 0, 0, 14), WrapContents = false };
        header.Controls.Add(_title);
        _subtitle.Margin = new Padding(3, 4, 0, 0);
        header.Controls.Add(_subtitle);
        content.Controls.Add(header, 0, 0);
        content.Controls.Add(_host, 0, 1);

        // ---------------------------------------------------------- sidebar
        var side = new TableLayoutPanel { Dock = DockStyle.Left, Width = 236, BackColor = Theme.Ink, ColumnCount = 1, RowCount = 3 };
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
        side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 118));

        var brand = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Ink, Margin = new Padding(0) };
        brand.Paint += (_, e) =>
        {
            Theme.Smooth(e.Graphics);
            TokenFlow.DrawLogo(e.Graphics, 22, 28);
            using var w = new SolidBrush(Color.White);
            e.Graphics.DrawString("Tokenmetre", Theme.Semi(13f), w, 58, 29);
        };
        side.Controls.Add(brand, 0, 0);

        var navPanel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Ink, Margin = new Padding(0) };
        var items = new List<Control>
        {
            Nav("Panel", () => new PanelPage(this)),
            Nav("Yeni çağrı", () => new CallPage()),
            Nav("Çağrı geçmişi", () => new HistoryPage()),
            Nav("Model karşılaştırma", () => new ComparePage()),
            new NavCaption("Yönetim"),
            Nav("Projeler ve şablonlar", () => new ProjectsPage()),
            Nav("API anahtarları", () => new KeysPage()),
            Nav("Modeller ve sunucular", () => new ModelsPage()),
            Nav("Takımlar ve kullanıcılar", () => new TeamsPage()),
        };
        // Dock=Top stacks in reverse order of addition, so add from the bottom up.
        for (var i = items.Count - 1; i >= 0; i--) navPanel.Controls.Add(items[i]);
        side.Controls.Add(navPanel, 0, 1);

        var who = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Ink, Margin = new Padding(0) };
        who.Paint += (_, e) =>
        {
            Theme.Smooth(e.Graphics);
            using var line = new Pen(Color.FromArgb(25, 255, 255, 255));
            e.Graphics.DrawLine(line, 20, 4, who.Width - 20, 4);
            using var w = new SolidBrush(Color.White);
            using var m = new SolidBrush(Theme.OnInkMuted);
            e.Graphics.DrawString(Session.UserName, Theme.Semi(10f), w, 20, 18);
            e.Graphics.DrawString(Session.TeamName + " takımı", Theme.Ui(9f), m, 20, 40);
        };
        var change = new LinkLabel
        {
            Text = "Kullanıcı değiştir", AutoSize = true, LinkColor = ColorTranslator.FromHtml("#9FB0D8"),
            ActiveLinkColor = Color.White, BackColor = Theme.Ink, Location = new Point(18, 72), Font = Theme.Ui(9f),
            LinkBehavior = LinkBehavior.HoverUnderline,
        };
        change.LinkClicked += (_, _) =>
        {
            using var splash = new SplashForm();
            if (splash.ShowDialog(this) == DialogResult.OK) { who.Invalidate(); _current?.Reload(); }
        };
        who.Controls.Add(change);
        side.Controls.Add(who, 0, 2);

        Controls.Add(content);
        Controls.Add(side);

        Shown += (_, _) => Navigate(_nav[0].Button);
    }

    private NavButton Nav(string text, Func<PageBase> create)
    {
        var b = new NavButton(text);
        b.Click += (_, _) => Navigate(b);
        _nav.Add((b, create));
        return b;
    }

    private void Navigate(NavButton target)
    {
        foreach (var (button, _) in _nav) button.Active = button == target;
        var entry = _nav.First(n => n.Button == target);
        if (!_pages.TryGetValue(target.Text, out var page))
        {
            page = entry.Create();
            _pages[target.Text] = page;
        }
        ShowPage(page);
    }

    /// <summary>Used by pages to jump elsewhere (for example the panel's "Yeni çağrı" button).</summary>
    public void GoTo(string navText)
    {
        var target = _nav.FirstOrDefault(n => n.Button.Text == navText).Button;
        if (target != null) Navigate(target);
    }

    private void ShowPage(PageBase page)
    {
        _host.SuspendLayout();
        _host.Controls.Clear();
        page.Dock = DockStyle.Fill;
        _host.Controls.Add(page);
        _host.ResumeLayout();
        _title.Text = page.Title;
        _subtitle.Text = page.Subtitle;
        _current = page;
        Cursor = Cursors.WaitCursor;
        try { page.Reload(); }
        catch (DbError ex) { Theme.ShowError(this, ex.Message); }
        finally { Cursor = Cursors.Default; }
    }
}
