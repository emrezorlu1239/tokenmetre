using System.Data;

namespace Tokenmetre;

/// <summary>
/// "Yeni çağrı" (EKLEME): pick a template version, a model and a user, write a prompt.
/// The live estimate calls maliyet_hesapla(); sending stores the call with
/// CALL cagri_kaydet(...), which fires Trigger 1 (key + cost), 2 (budget) and 3 (spend + alerts).
/// </summary>
public sealed class CallPage : PageBase
{
    private readonly ComboBox _template = Combo(340);
    private readonly ComboBox _model = Combo(340);
    private readonly ComboBox _user = Combo(340);
    private readonly TextBox _prompt = new() { Multiline = true, Height = 150, Width = 340, ScrollBars = ScrollBars.Vertical };
    private readonly Label _estimate = new() { AutoSize = false, Width = 340, Height = 52, BackColor = Theme.Paper, ForeColor = Theme.Ink, Padding = new Padding(10, 6, 10, 6) };
    private readonly Button _send = Theme.MakeButton("Gönder ve kaydet");
    private readonly TextBox _output = new()
    {
        Multiline = true, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Theme.Ink,
        ForeColor = ColorTranslator.FromHtml("#E8ECF5"), Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical,
    };
    private readonly Label _refused = new()
    {
        AutoSize = true, Dock = DockStyle.Fill, BackColor = ColorTranslator.FromHtml("#3A2433"),
        ForeColor = ColorTranslator.FromHtml("#FFD9D3"), Padding = new Padding(12, 10, 12, 10), Visible = false,
        Margin = new Padding(0, 0, 0, 10),
    };
    private readonly Readout _readout = new() { Dock = DockStyle.Fill };
    private readonly Label _status = new() { AutoSize = true, ForeColor = Theme.OnInkMuted, BackColor = Theme.Ink, Margin = new Padding(0, 10, 0, 0) };
    private DataTable _versions;
    private bool _loading;

    public override string Title => "Yeni çağrı";
    public override string Subtitle => "Bir şablon ve model seçip istem gönderin. Maliyeti ve bütçe düşümünü veritabanındaki tetikleyiciler hesaplar.";

    public CallPage()
    {
        Theme.StyleInput(_prompt);
        _prompt.PlaceholderText = "Örn. Paslanmaz çelik termos, 750 ml, 24 saat sıcak tutar.";
        _estimate.Font = Theme.Ui(9f);
        _send.Width = 340;
        _send.AutoSize = false;
        _send.Height = 42;
        _output.Font = Theme.Ui(10.5f);
        _refused.Font = Theme.Ui(10f);
        _status.Font = Theme.Ui(9f);

        // left: the form
        var form = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, Dock = DockStyle.Fill, BackColor = Theme.Sheet, AutoScroll = true };
        form.Controls.Add(FieldLabel("Şablon"));
        form.Controls.Add(_template);
        form.Controls.Add(Hint("Her şablonun en güncel versiyonu kullanılır."));
        form.Controls.Add(FieldLabel("Model"));
        form.Controls.Add(_model);
        form.Controls.Add(Hint("API modelleri yalnızca projenin aktif anahtarı varsa listelenir."));
        form.Controls.Add(FieldLabel("Çağrıyı yapan kullanıcı"));
        form.Controls.Add(_user);
        form.Controls.Add(FieldLabel("İstem"));
        form.Controls.Add(_prompt);
        _estimate.Margin = new Padding(0, 12, 0, 12);
        form.Controls.Add(_estimate);
        form.Controls.Add(_send);
        var note = Hint("Lokal modeller, bilgisayarınızda LM Studio açıksa gerçek yanıt üretir. API modelleri simülasyonla çalışır; sistem anahtarların yalnızca son dört hanesini saklar.");
        note.MaximumSize = new Size(340, 0);
        note.Margin = new Padding(0, 12, 0, 0);
        form.Controls.Add(note);
        foreach (Control c in form.Controls) if (c is ComboBox) c.Margin = new Padding(0, 0, 0, 2);

        var formCard = new Card { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 18, 0) };
        formCard.Controls.Add(form);

        // right: the console
        var console = new Card { Dark = true, Title = "Yanıt", Dock = DockStyle.Fill, Margin = new Padding(0) };
        var consoleBody = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, BackColor = Theme.Ink };
        consoleBody.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        consoleBody.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        consoleBody.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
        consoleBody.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        consoleBody.Controls.Add(_refused, 0, 0);
        consoleBody.Controls.Add(_output, 0, 1);
        consoleBody.Controls.Add(_readout, 0, 2);
        consoleBody.Controls.Add(_status, 0, 3);
        console.Controls.Add(consoleBody);
        _output.Text = "Gönderdiğiniz istemin yanıtı burada görünecek. Altta çağrının token sayıları, süresi ve tetikleyicinin hesapladığı maliyet yer alacak.";
        _output.ForeColor = Theme.OnInkMuted;

        var root = Table(2, 1);
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 400));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.Controls.Add(formCard, 0, 0);
        root.Controls.Add(console, 1, 0);
        Controls.Add(root);

        _template.SelectedIndexChanged += (_, _) => { if (!_loading) { LoadModels(); Estimate(); } };
        _model.SelectedIndexChanged += (_, _) => { if (!_loading) Estimate(); };
        var debounce = new System.Windows.Forms.Timer { Interval = 350 };
        debounce.Tick += (_, _) => { debounce.Stop(); Estimate(); };
        _prompt.TextChanged += (_, _) => { debounce.Stop(); debounce.Start(); };
        _send.Click += async (_, _) => await SendAsync();
    }

    private static Label FieldLabel(string text) => new()
    {
        Text = text, AutoSize = true, Font = Theme.Semi(9f), ForeColor = Theme.Ink2, Margin = new Padding(0, 12, 0, 4), BackColor = Theme.Sheet,
    };

    private static Label Hint(string text) => new()
    {
        Text = text, AutoSize = true, Font = Theme.Ui(8.5f), ForeColor = Theme.Ink3, Margin = new Padding(0, 4, 0, 0),
        BackColor = Theme.Sheet, MaximumSize = new Size(340, 0),
    };

    public override void Reload()
    {
        _loading = true;
        _versions = Db.Table(@"SELECT DISTINCT ON (s.sablon_id)
                                      v.versiyon_id AS id, p.proje_id, v.sistem_promptu, v.sicaklik,
                                      p.ad || ' · ' || s.ad || ' · v' || v.versiyon_no AS ad
                               FROM sablon_versiyonu v
                               JOIN prompt_sablonu s USING (sablon_id)
                               JOIN proje p USING (proje_id)
                               WHERE p.durum = 'AKTIF'
                               ORDER BY s.sablon_id, v.versiyon_no DESC");
        _template.DisplayMember = "ad";
        _template.ValueMember = "id";
        _template.DataSource = _versions;

        var users = Db.Table(@"SELECT k.kullanici_id AS id, k.ad_soyad || ' (' || t.ad || ')' AS ad
                               FROM kullanici k JOIN takim t USING (takim_id) ORDER BY t.ad, k.ad_soyad");
        _user.DisplayMember = "ad";
        _user.ValueMember = "id";
        _user.DataSource = users;
        _user.SelectedValue = Session.UserId;
        _loading = false;
        LoadModels();
        Estimate();
    }

    private DataRowView CurrentVersion => _template.SelectedItem as DataRowView;

    private void LoadModels()
    {
        if (CurrentVersion == null) return;
        var projectId = Convert.ToInt32(CurrentVersion["proje_id"]);
        _loading = true;
        var models = Db.Table(@"SELECT m.model_id AS id, m.ad, m.tur,
                                       m.ad || CASE m.tur WHEN 'API' THEN ' — ' || s.ad ELSE ' — lokal (' || sv.ad || ')' END AS etiket
                                FROM model m
                                JOIN saglayici s USING (saglayici_id)
                                LEFT JOIN lokal_model l ON l.model_id = m.model_id
                                LEFT JOIN sunucu sv ON sv.sunucu_id = l.sunucu_id
                                WHERE m.aktif_mi AND (
                                      m.tur = 'LOKAL'
                                   OR EXISTS (SELECT 1 FROM api_anahtari k
                                              WHERE k.proje_id = @p AND k.saglayici_id = m.saglayici_id AND k.aktif_mi))
                                ORDER BY m.tur, m.ad", ("p", projectId));
        _model.DisplayMember = "etiket";
        _model.ValueMember = "id";
        _model.DataSource = models;
        _loading = false;
    }

    private void Estimate()
    {
        if (CurrentVersion == null || _model.SelectedItem is not DataRowView model)
        {
            _estimate.Text = "Model ve şablon seçin.";
            return;
        }
        var input = ModelRunner.EstimateTokens(Db.Str(CurrentVersion["sistem_promptu"])) + ModelRunner.EstimateTokens(_prompt.Text);
        const int output = 400;
        var latency = Db.Str(model["tur"]) == "API" ? 2000 : 6000;
        try
        {
            var cost = Db.Scalar("SELECT maliyet_hesapla(@m, @g, @c, @l)",
                ("m", Convert.ToInt32(model["id"])), ("g", input), ("c", output), ("l", latency));
            _estimate.Text = $"Tahmini maliyet:  {Theme.Usd(cost, 6)}\n~{input} girdi + ~{output} çıktı token" +
                             (Db.Str(model["tur"]) == "LOKAL" ? ", ~6 sn GPU" : "");
        }
        catch (DbError ex) { _estimate.Text = ex.Message; }
    }

    private async Task SendAsync()
    {
        if (CurrentVersion == null || _model.SelectedItem is not DataRowView model || _user.SelectedValue == null) return;
        if (string.IsNullOrWhiteSpace(_prompt.Text))
        {
            ShowRefused("Göndermek için bir istem yazın.");
            return;
        }
        var version = CurrentVersion;
        _send.Enabled = false;
        _send.Text = "Yanıt bekleniyor…";
        _refused.Visible = false;
        _output.ForeColor = Theme.OnInkMuted;
        _output.Text = "…";
        try
        {
            var result = await ModelRunner.RunAsync(Db.Str(model["ad"]), Db.Str(model["tur"]),
                Db.Str(version["sistem_promptu"]), _prompt.Text, (double)Db.Dec(version["sicaklik"]));

            var id = Db.Scalar("CALL cagri_kaydet(@v, @m, @k, @g, @c, @l, 'BASARILI', @i::text, @y::text, NULL)",
                ("v", Convert.ToInt32(version["id"])), ("m", Convert.ToInt32(model["id"])),
                ("k", Convert.ToInt32(_user.SelectedValue)), ("g", result.InputTokens), ("c", result.OutputTokens),
                ("l", result.LatencyMs), ("i", _prompt.Text), ("y", result.Text));

            var call = Db.Row("SELECT girdi_token, cikti_token, gecikme_ms, maliyet FROM cagri WHERE cagri_id = @id", ("id", Convert.ToInt64(id)));
            var remaining = Db.Scalar("SELECT kalan_butce(@p)", ("p", Convert.ToInt32(version["proje_id"])));

            _output.ForeColor = ColorTranslator.FromHtml("#E8ECF5");
            _output.Text = result.Text;
            _readout.SetValues(Db.Long(call["girdi_token"]), Db.Long(call["cikti_token"]), Db.Long(call["gecikme_ms"]), Db.Dec(call["maliyet"]));
            _status.Text = $"Çağrı #{id} kaydedildi · {result.Source} · bu ay kalan bütçe: " +
                           (remaining == null ? "—" : Theme.Usd(remaining));
        }
        catch (DbError ex)
        {
            ShowRefused(ex.Message);
            _output.Text = ex.Message.Contains("Bütçe")
                ? "Bütçeyi artırmak için Projeler ve şablonlar ekranından bu ayın limitini güncelleyebilirsiniz."
                : "";
        }
        finally
        {
            _send.Enabled = true;
            _send.Text = "Gönder ve kaydet";
        }
    }

    private void ShowRefused(string message)
    {
        _refused.Text = "Çağrı kaydedilmedi.\n" + message;
        _refused.Visible = true;
    }

    /// <summary>Four meter-style readings under the answer: tokens in/out, time, cost.</summary>
    private sealed class Readout : Control
    {
        private string[] _values = { "—", "—", "—", "—" };
        private static readonly string[] Labels = { "Girdi token", "Çıktı token", "Süre", "Maliyet" };

        public Readout()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public void SetValues(long input, long output, long latencyMs, decimal cost)
        {
            _values = new[] { Theme.Num(input), Theme.Num(output), (latencyMs / 1000.0).ToString("0.00", Theme.Inv) + " sn", Theme.Usd(cost, 6) };
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            g.Clear(Theme.Ink);
            using var line = new Pen(Color.FromArgb(28, 255, 255, 255));
            g.DrawLine(line, 0, 0, Width, 0);
            var w = Width / 4f;
            using var muted = new SolidBrush(Theme.OnInkMuted);
            using var white = new SolidBrush(Color.White);
            for (var i = 0; i < 4; i++)
            {
                if (i > 0) g.DrawLine(line, w * i, 8, w * i, Height - 8);
                g.DrawString(Labels[i], Theme.Ui(8.5f), muted, w * i + 14, 14);
                g.DrawString(_values[i], Theme.Mono(15f), white, w * i + 12, 34);
            }
        }
    }
}
