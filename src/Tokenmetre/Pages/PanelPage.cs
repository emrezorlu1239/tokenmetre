using System.Data;

namespace Tokenmetre;

/// <summary>
/// Dashboard. Uses kalan_butce(), proje_maliyet_raporu(), takim_harcama_raporu()
/// and tasarruf_onerisi(); alerts come from the uyari table filled by Trigger 3.
/// </summary>
public sealed class PanelPage : PageBase
{
    private readonly MainForm _main;
    private readonly ComboBox _project = Combo(300);
    private readonly ComboBox _month = Combo(200);
    private readonly BudgetMeter _meter = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 14) };
    private readonly SpendChart _chart = new() { Dock = DockStyle.Fill };
    private readonly DataGridView _report, _teams, _savings, _alerts;
    private bool _loading;

    public override string Title => "Panel";
    public override string Subtitle => "Projelerin bu ayki yapay zekâ harcaması, bütçe durumu ve verimlilik önerileri.";

    public PanelPage(MainForm main)
    {
        _main = main;
        var newCall = Theme.MakeButton("Yeni çağrı yap", ButtonKind.Signal);
        newCall.Click += (_, _) => _main.GoTo("Yeni çağrı");
        var toolbar = Toolbar(Caption("Proje"), _project, Caption("Dönem"), _month, newCall);

        var reportCard = GridCard("Model bazında rapor", "proje_maliyet_raporu()", out _report);
        var chartCard = new Card { Title = "Aylara göre harcama", Subtitle = "Çubuk: harcanan · Çizgi: bütçe limiti", Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 14) };
        chartCard.Controls.Add(_chart);
        var teamsCard = GridCard("Takımlar", "takim_harcama_raporu() · seçili dönem", out _teams);
        var savingsCard = GridCard("Verimlilik önerileri", "tasarruf_onerisi() · benzer puan, daha düşük maliyet", out _savings);
        var markRead = Theme.MakeButton("Seçiliyi okundu say", ButtonKind.Ghost);
        var alertsCard = GridCard("Bütçe uyarıları", "Tetikleyici tarafından oluşturulur", out _alerts, markRead);
        alertsCard.Margin = new Padding(0, 0, 0, 14);

        var middle = Table(2, 1);
        middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        middle.Controls.Add(reportCard, 0, 0);
        middle.Controls.Add(chartCard, 1, 0);

        var bottom = Table(3, 1);
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
        bottom.Controls.Add(teamsCard, 0, 0);
        bottom.Controls.Add(savingsCard, 1, 0);
        bottom.Controls.Add(alertsCard, 2, 0);

        var root = Table(1, 4);
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 214));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 54));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 46));
        root.Controls.Add(toolbar, 0, 0);
        root.Controls.Add(_meter, 0, 1);
        root.Controls.Add(middle, 0, 2);
        root.Controls.Add(bottom, 0, 3);
        Controls.Add(root);

        _project.SelectedIndexChanged += (_, _) => { if (!_loading) LoadMonths(); };
        _month.SelectedIndexChanged += (_, _) => { if (!_loading) LoadData(); };
        markRead.Click += (_, _) =>
        {
            var id = SelectedId(_alerts);
            if (id == null) return;
            if (Try(() => Db.Exec("UPDATE uyari SET okundu_mu = TRUE WHERE uyari_id = @id", ("id", id.Value))))
                LoadAlerts();
        };
        PillColumn(_alerts, "Eşik", StatusColors);
        PillColumn(_report, "Tür", StatusColors);
    }

    public override void Reload()
    {
        _loading = true;
        var keep = _project.SelectedValue;
        var projects = Db.Table(@"SELECT proje_id AS id,
                                         ad || CASE WHEN durum = 'ARSIV' THEN ' (arşiv)' ELSE '' END AS ad
                                  FROM proje ORDER BY durum, proje_id");
        _project.DisplayMember = "ad";
        _project.ValueMember = "id";
        _project.DataSource = projects;
        if (keep != null) _project.SelectedValue = keep;
        _loading = false;
        LoadMonths();
    }

    private void LoadMonths()
    {
        if (_project.SelectedValue is not int pid) return;
        _loading = true;
        var months = Db.Table("SELECT donem FROM butce WHERE proje_id = @p ORDER BY donem", ("p", pid));
        _month.Items.Clear();
        var thisMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        Opt select = null;
        foreach (DataRow r in months.Rows)
        {
            var d = (DateTime)r["donem"];
            var o = new Opt(d.ToString("yyyy-MM-dd"), Theme.Month(d) + (d == thisMonth ? " · bu ay" : ""));
            _month.Items.Add(o);
            if (d == thisMonth) select = o;
        }
        if (_month.Items.Count > 0) _month.SelectedItem = select ?? _month.Items[_month.Items.Count - 1];
        _loading = false;
        LoadData();
    }

    private void LoadData()
    {
        if (_project.SelectedValue is not int pid || _month.SelectedItem is not Opt month) return;
        var d = month.Value;

        var budget = Db.Row("SELECT limit_tutar, harcanan FROM butce WHERE proje_id = @p AND donem = @d::date", ("p", pid), ("d", d));
        var summary = Db.Row(@"SELECT count(*) AS adet, coalesce(sum(c.girdi_token + c.cikti_token), 0) AS token
                               FROM cagri c JOIN sablon_versiyonu v USING (versiyon_id) JOIN prompt_sablonu s USING (sablon_id)
                               WHERE s.proje_id = @p AND date_trunc('month', c.zaman) = @d::date", ("p", pid), ("d", d));
        var remaining = Db.Scalar("SELECT kalan_butce(@p)", ("p", pid));

        _meter.Caption = month.Text.Replace(" · bu ay", "") + " harcaması";
        _meter.Remaining = remaining == null ? (decimal?)null : Db.Dec(remaining);
        _meter.Calls = Db.Long(summary["adet"]);
        _meter.Tokens = Db.Long(summary["token"]);
        _meter.SetReading(budget == null ? 0m : Db.Dec(budget["harcanan"]), budget == null ? (decimal?)null : Db.Dec(budget["limit_tutar"]));

        Bind(_report, Db.Table(@"SELECT model_ad AS ""Model"", CASE tur WHEN 'API' THEN 'API' ELSE 'Lokal' END AS ""Tür"",
                                        cagri_sayisi AS ""Çağrı"", toplam_girdi AS ""Girdi token"", toplam_cikti AS ""Çıktı token"",
                                        ort_gecikme_ms AS ""Ort. ms"", toplam_maliyet AS ""Maliyet""
                                 FROM proje_maliyet_raporu(@p, @d::date)", ("p", pid), ("d", d)),
             money: new[] { "Maliyet" }, ints: new[] { "Çağrı", "Girdi token", "Çıktı token", "Ort. ms" });

        var series = Db.Table("SELECT donem, limit_tutar, harcanan FROM butce WHERE proje_id = @p ORDER BY donem", ("p", pid));
        _chart.SetData(series.Rows.Cast<DataRow>().Select(r =>
        {
            var dt = (DateTime)r["donem"];
            return (Theme.Months[dt.Month - 1][..3] + " " + dt.ToString("yy"), (double)Db.Dec(r["harcanan"]), (double)Db.Dec(r["limit_tutar"]));
        }));

        Bind(_teams, Db.Table(@"SELECT takim_ad AS ""Takım"", cagri_sayisi AS ""Çağrı"", harcanan AS ""Harcanan"",
                                       kullanim_yuzde AS ""Kullanım %""
                                FROM takim_harcama_raporu(@d::date)", ("d", d)),
             money: new[] { "Harcanan" }, ints: new[] { "Çağrı" });
        Theme.AlignNumbers(_teams, "Kullanım %");

        Bind(_savings, Db.Table(@"SELECT sablon_ad AS ""Şablon"", mevcut_model AS ""Şu an"", onerilen_model AS ""Öneri"",
                                         mevcut_puan || ' → ' || onerilen_puan AS ""Puan"", tasarruf_yuzde AS ""Tasarruf %""
                                  FROM tasarruf_onerisi(@p)", ("p", pid)));
        Theme.AlignNumbers(_savings, "Tasarruf %");
        if (_savings.Columns.Contains("Tasarruf %"))
            _savings.Columns["Tasarruf %"].DefaultCellStyle.ForeColor = Theme.Ok;

        LoadAlerts();
    }

    private void LoadAlerts()
    {
        Bind(_alerts, Db.Table(@"SELECT u.uyari_id AS id, '%' || u.esik AS ""Eşik"", p.ad AS ""Proje"", u.mesaj AS ""Mesaj""
                                 FROM uyari u JOIN butce b USING (butce_id) JOIN proje p USING (proje_id)
                                 WHERE NOT u.okundu_mu ORDER BY u.olusturma_zamani DESC"));
        if (_alerts.Columns.Contains("Eşik")) _alerts.Columns["Eşik"].FillWeight = 40;
        if (_alerts.Columns.Contains("Mesaj")) _alerts.Columns["Mesaj"].FillWeight = 180;
    }
}
