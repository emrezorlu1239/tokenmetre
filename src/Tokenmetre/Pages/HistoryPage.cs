using System.Data;

namespace Tokenmetre;

/// <summary>
/// "Çağrı geçmişi" (ARAMA): filters by text, project, model, user, status and date range.
/// Results refresh as filters change. Double-click opens the call detail with rating.
/// </summary>
public sealed class HistoryPage : PageBase
{
    private readonly TextBox _search = new() { Width = 230, PlaceholderText = "İstem veya şablonda ara" };
    private readonly ComboBox _project = Combo(190);
    private readonly ComboBox _model = Combo(190);
    private readonly ComboBox _user = Combo(170);
    private readonly ComboBox _status = Combo(120);
    private readonly ComboBox _sort = Combo(130);
    private readonly DateTimePicker _from = new() { Width = 150, ShowCheckBox = true, Checked = false, Format = DateTimePickerFormat.Short };
    private readonly DateTimePicker _to = new() { Width = 150, ShowCheckBox = true, Checked = false, Format = DateTimePickerFormat.Short };
    private readonly Label _totals = new() { AutoSize = true, ForeColor = Theme.Ink2, BackColor = Theme.Paper, Margin = new Padding(0, 0, 0, 8) };
    private readonly DataGridView _grid;
    private readonly System.Windows.Forms.Timer _debounce = new() { Interval = 300 };
    private bool _loading;

    public override string Title => "Çağrı geçmişi";
    public override string Subtitle => "Yapılan her model çağrısı burada. Filtreler değiştikçe sonuçlar güncellenir; ayrıntı ve puanlama için satıra çift tıklayın.";

    public HistoryPage()
    {
        Theme.StyleInput(_search);
        _from.Font = _to.Font = Theme.Ui(10f);
        var toolbar = Toolbar(_search, Caption("Proje"), _project, Caption("Model"), _model, Caption("Kullanıcı"), _user,
                              Caption("Durum"), _status, Caption("Başlangıç"), _from, Caption("Bitiş"), _to, Caption("Sırala"), _sort);
        var detail = Theme.MakeButton("Ayrıntı ve puan", ButtonKind.Ghost);
        var card = GridCard(null, null, out _grid, detail);
        card.Margin = new Padding(0);

        var root = Table(1, 3);
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(toolbar, 0, 0);
        root.Controls.Add(_totals, 0, 1);
        root.Controls.Add(card, 0, 2);
        Controls.Add(root);
        _totals.Font = Theme.Ui(9.5f);

        _status.Items.AddRange(new object[] { new Opt("", "Tümü"), new Opt("BASARILI", "Başarılı"), new Opt("HATA", "Hata") });
        _status.SelectedIndex = 0;
        _sort.Items.AddRange(new object[] { new Opt("c.zaman DESC", "En yeni"), new Opt("c.zaman ASC", "En eski"),
                                            new Opt("c.maliyet DESC", "En pahalı"), new Opt("c.gecikme_ms DESC", "En yavaş") });
        _sort.SelectedIndex = 0;

        _debounce.Tick += (_, _) => { _debounce.Stop(); Search(); };
        _search.TextChanged += (_, _) => { _debounce.Stop(); _debounce.Start(); };
        foreach (var c in new ComboBox[] { _project, _model, _user, _status, _sort })
            c.SelectedIndexChanged += (_, _) => { if (!_loading) Search(); };
        _from.ValueChanged += (_, _) => { if (!_loading) Search(); };
        _to.ValueChanged += (_, _) => { if (!_loading) Search(); };
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) OpenDetail(); };
        detail.Click += (_, _) => OpenDetail();
        PillColumn(_grid, "Durum", StatusColors);
        PillColumn(_grid, "Tür", StatusColors);
    }

    private static void FillCombo(ComboBox box, DataTable data)
    {
        var row = data.NewRow();
        row["id"] = 0;
        row["ad"] = "Tümü";
        data.Rows.InsertAt(row, 0);
        box.DisplayMember = "ad";
        box.ValueMember = "id";
        box.DataSource = data;
    }

    public override void Reload()
    {
        _loading = true;
        FillCombo(_project, Db.Table("SELECT proje_id AS id, ad FROM proje ORDER BY proje_id"));
        FillCombo(_model, Db.Table("SELECT model_id AS id, ad FROM model ORDER BY ad"));
        FillCombo(_user, Db.Table("SELECT kullanici_id AS id, ad_soyad AS ad FROM kullanici ORDER BY ad_soyad"));
        _loading = false;
        Search();
    }

    private void Search()
    {
        var where = new List<string> { "TRUE" };
        var args = new List<(string, object)>();
        if (!string.IsNullOrWhiteSpace(_search.Text))
        {
            where.Add("(c.istem ILIKE @q OR s.ad ILIKE @q)");
            args.Add(("q", "%" + _search.Text.Trim() + "%"));
        }
        if (_project.SelectedValue is int p && p > 0) { where.Add("p.proje_id = @p"); args.Add(("p", p)); }
        if (_model.SelectedValue is int m && m > 0) { where.Add("c.model_id = @m"); args.Add(("m", m)); }
        if (_user.SelectedValue is int k && k > 0) { where.Add("c.kullanici_id = @k"); args.Add(("k", k)); }
        if (_status.SelectedItem is Opt st && st.Value != "") { where.Add("c.durum = @d"); args.Add(("d", st.Value)); }
        if (_from.Checked) { where.Add("c.zaman >= @bas::date"); args.Add(("bas", _from.Value.ToString("yyyy-MM-dd"))); }
        if (_to.Checked) { where.Add("c.zaman < @bit::date + 1"); args.Add(("bit", _to.Value.ToString("yyyy-MM-dd"))); }
        var order = (_sort.SelectedItem as Opt)?.Value ?? "c.zaman DESC";   // fixed whitelist, never user text

        var from = $@"FROM cagri c
                      JOIN sablon_versiyonu v USING (versiyon_id)
                      JOIN prompt_sablonu s   USING (sablon_id)
                      JOIN proje p            USING (proje_id)
                      JOIN model m            ON m.model_id = c.model_id
                      JOIN kullanici u        ON u.kullanici_id = c.kullanici_id
                      WHERE {string.Join(" AND ", where)}";
        try
        {
            var rows = Db.Table($@"SELECT c.cagri_id AS id, to_char(c.zaman, 'DD.MM.YYYY HH24:MI') AS ""Zaman"",
                                          p.ad AS ""Proje"", s.ad || ' v' || v.versiyon_no AS ""Şablon"",
                                          m.ad AS ""Model"", CASE m.tur WHEN 'API' THEN 'API' ELSE 'Lokal' END AS ""Tür"",
                                          u.ad_soyad AS ""Kullanıcı"", c.istem AS ""İstem"",
                                          c.girdi_token + c.cikti_token AS ""Token"", c.gecikme_ms AS ""ms"",
                                          c.maliyet AS ""Maliyet"",
                                          CASE c.durum WHEN 'BASARILI' THEN 'Başarılı' ELSE 'Hata' END AS ""Durum""
                                   {from} ORDER BY {order} LIMIT 200", args.ToArray());
            var totals = Db.Row($"SELECT count(*) AS adet, coalesce(sum(c.maliyet), 0) AS toplam {from}", args.ToArray());
            Bind(_grid, rows, money: new[] { "Maliyet" }, ints: new[] { "Token", "ms" });
            if (_grid.Columns.Contains("İstem")) _grid.Columns["İstem"].FillWeight = 170;
            var count = Db.Long(totals["adet"]);
            _totals.Text = $"Bulunan çağrı: {Theme.Num(count)}    Toplam maliyet: {Theme.Usd(totals["toplam"])}" +
                           (count > rows.Rows.Count ? $"    (ilk {rows.Rows.Count} sonuç gösteriliyor)" : "");
        }
        catch (DbError ex) { _totals.Text = ex.Message; }
    }

    private void OpenDetail()
    {
        var id = SelectedId(_grid);
        if (id == null) return;
        using var dlg = new CallDetailForm(id.Value);
        dlg.ShowDialog(FindForm());
    }
}
