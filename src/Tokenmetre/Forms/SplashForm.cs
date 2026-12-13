using System.Data;

namespace Tokenmetre;

/// <summary>
/// Start screen: the token-flow animation, live figures from the database and
/// a picker for who is using the app (calls are recorded under that user).
/// </summary>
public sealed class SplashForm : Form
{
    private readonly TokenFlow _flow = new() { Dock = DockStyle.Fill };
    private readonly ComboBox _user = new();
    private readonly Button _enter = Theme.MakeButton("Panele gir", ButtonKind.Signal);
    private readonly Label _status = new() { AutoSize = true, ForeColor = Theme.Hot, BackColor = Theme.Ink, MaximumSize = new Size(460, 0) };
    private Point _dragFrom;

    public SplashForm()
    {
        Text = "Tokenmetre";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1180, 720);
        BackColor = Theme.Ink;
        DoubleBuffered = true;

        _flow.Lead = "Şirketinizdeki takımların hangi yapay zekâ modelini, hangi projede, ne kadara kullandığını tek yerden izleyin. Bütçe dolmadan haber alın, aynı işi daha ucuza yapan modeli görün.";
        Controls.Add(_flow);

        var panel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true,
            BackColor = Theme.Ink, Location = new Point(40, 430),
        };
        panel.Controls.Add(new Label { Text = "Kim olarak devam ediyorsunuz?", AutoSize = true, ForeColor = Theme.OnInk, Font = Theme.Semi(9.5f), BackColor = Theme.Ink, Margin = new Padding(0, 0, 0, 6) });
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Ink, Margin = new Padding(0) };
        Theme.StyleInput(_user);
        _user.Width = 320;
        _user.Margin = new Padding(0, 3, 10, 0);
        row.Controls.Add(_user);
        row.Controls.Add(_enter);
        panel.Controls.Add(row);
        panel.Controls.Add(_status);
        _flow.Controls.Add(panel);

        var close = new Label
        {
            Text = "×", Font = Theme.Ui(18f), ForeColor = Theme.OnInkMuted, BackColor = Theme.Ink, AutoSize = true,
            Cursor = Cursors.Hand,
        };
        close.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        _flow.Controls.Add(close);
        // Position against the real canvas size (it is only known once docked).
        _flow.Resize += (_, _) =>
        {
            close.Location = new Point(_flow.Width - close.Width - 16, 10);
            panel.Location = new Point(40, Math.Max(360, _flow.Height - 290));
        };

        _flow.MouseDown += (_, e) => _dragFrom = e.Location;
        _flow.MouseMove += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                Location = new Point(Location.X + e.X - _dragFrom.X, Location.Y + e.Y - _dragFrom.Y);
        };

        _enter.Click += (_, _) => EnterApp();
        AcceptButton = _enter;
        KeyPreview = true;
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } };
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _flow.Start();
        try
        {
            var users = Db.Table(@"SELECT k.kullanici_id AS id,
                                          k.ad_soyad || ' — ' || t.ad || ' takımı' AS ad,
                                          k.ad_soyad, t.ad AS takim
                                   FROM kullanici k JOIN takim t USING (takim_id)
                                   ORDER BY t.ad, k.ad_soyad");
            _user.DisplayMember = "ad";
            _user.ValueMember = "id";
            _user.DataSource = users;

            var stats = Db.Row(@"SELECT (SELECT count(*) FROM cagri) AS cagri,
                                        (SELECT coalesce(sum(girdi_token + cikti_token), 0) FROM cagri) AS token,
                                        (SELECT count(*) FROM model WHERE aktif_mi) AS model,
                                        (SELECT count(*) FROM proje WHERE durum = 'AKTIF') AS proje");
            _flow.Facts = new[]
            {
                (Theme.Num(stats["cagri"]), "kaydedilen çağrı"),
                (Theme.Num(stats["model"]), "izlenen model"),
                (Theme.Num(stats["proje"]), "aktif proje"),
            };
            AnimateOdometer(Db.Long(stats["token"]));
        }
        catch (DbError ex)
        {
            _status.Text = ex.Message;
            _enter.Enabled = false;
        }
    }

    private void AnimateOdometer(long target)
    {
        var timer = new System.Windows.Forms.Timer { Interval = 16 };
        var started = DateTime.Now;
        timer.Tick += (_, _) =>
        {
            var k = Math.Min(1.0, (DateTime.Now - started).TotalMilliseconds / 1800.0);
            var eased = 1 - Math.Pow(1 - k, 3);
            _flow.Odometer = Theme.Num((long)(target * eased));
            if (k >= 1) timer.Stop();
        };
        timer.Start();
    }

    private void EnterApp()
    {
        if (_user.SelectedItem is not DataRowView row) return;
        Session.UserId = Convert.ToInt32(row["id"]);
        Session.UserName = Db.Str(row["ad_soyad"]);
        Session.TeamName = Db.Str(row["takim"]);
        DialogResult = DialogResult.OK;
        Close();
    }
}
