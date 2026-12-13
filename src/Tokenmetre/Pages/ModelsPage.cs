namespace Tokenmetre;

/// <summary>
/// Models (inheritance: API / local) and the GPU servers local models run on.
/// EKLEME: model_ekle() writes model + subtype in one call. GÜNCELLEME: price (Trigger 4
/// keeps the old price), active flag. SİLME: server (blocked while models use it).
/// </summary>
public sealed class ModelsPage : PageBase
{
    private readonly DataGridView _api, _local, _servers, _history;

    public override string Title => "Modeller ve sunucular";
    public override string Subtitle => "API modellerinin maliyeti token sayısından, lokal modellerin maliyeti çalıştıkları sunucunun enerji tüketiminden hesaplanır.";

    public ModelsPage()
    {
        var addModel = Theme.MakeButton("Model ekle");
        var price = Theme.MakeButton("Fiyatı güncelle", ButtonKind.Ghost);
        var toggleApi = Theme.MakeButton("Aktif / pasif", ButtonKind.Ghost);
        var toggleLocal = Theme.MakeButton("Aktif / pasif", ButtonKind.Ghost);
        var addServer = Theme.MakeButton("Sunucu ekle");
        var deleteServer = Theme.MakeButton("Sil", ButtonKind.Danger);

        var apiCard = GridCard("API modelleri", "Fiyatlar 1 milyon token başına USD", out _api, addModel, price, toggleApi);
        var historyCard = GridCard("Fiyat geçmişi", "Seçili API modeli · tetikleyici yazar", out _history);
        historyCard.Margin = new Padding(0, 0, 0, 14);
        var localCard = GridCard("Lokal modeller", "Kendi sunucularımızda çalışan açık ağırlıklı modeller", out _local, toggleLocal);
        var serverCard = GridCard("Sunucular", "Saatlik enerji maliyeti lokal çağrının maliyetini belirler", out _servers, addServer, deleteServer);
        serverCard.Margin = new Padding(0, 0, 0, 14);

        var top = Table(2, 1);
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
        top.Controls.Add(apiCard, 0, 0);
        top.Controls.Add(historyCard, 1, 0);
        var bottom = Table(2, 1);
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        bottom.Controls.Add(localCard, 0, 0);
        bottom.Controls.Add(serverCard, 1, 0);

        var root = Table(1, 2);
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
        root.Controls.Add(top, 0, 0);
        root.Controls.Add(bottom, 0, 1);
        Controls.Add(root);

        PillColumn(_api, "Durum", StatusColors);
        PillColumn(_local, "Durum", StatusColors);
        _api.SelectionChanged += (_, _) => LoadHistory();
        addModel.Click += (_, _) => AddModel();
        price.Click += (_, _) => UpdatePrice();
        toggleApi.Click += (_, _) => Toggle(_api);
        toggleLocal.Click += (_, _) => Toggle(_local);
        addServer.Click += (_, _) => AddServer();
        deleteServer.Click += (_, _) =>
        {
            var row = SelectedRow(_servers);
            if (row == null) return;
            if (ConfirmDelete("Sunucuyu sil", $"\"{row["Sunucu"]}\" sunucusu silinsin mi?",
                    () => Db.Exec("DELETE FROM sunucu WHERE sunucu_id = @id", ("id", Convert.ToInt32(row["id"])))))
                Reload();
        };
    }

    public override void Reload()
    {
        var keep = SelectedId(_api);
        Bind(_api, Db.Table(@"SELECT m.model_id AS id, m.ad AS ""Model"", s.ad AS ""Sağlayıcı"", m.baglam_penceresi AS ""Bağlam"",
                                     a.girdi_fiyati_1m AS ""Girdi $"", a.cikti_fiyati_1m AS ""Çıktı $"", a.rate_limit_rpm AS ""İstek/dk"",
                                     (SELECT count(*) FROM fiyat_gecmisi f WHERE f.model_id = m.model_id) AS ""Değişiklik"",
                                     CASE WHEN m.aktif_mi THEN 'Aktif' ELSE 'Pasif' END AS ""Durum""
                              FROM model m JOIN api_model a USING (model_id) JOIN saglayici s USING (saglayici_id)
                              ORDER BY s.ad, a.cikti_fiyati_1m"),
             ints: new[] { "Bağlam", "İstek/dk", "Değişiklik" });
        foreach (var c in new[] { "Girdi $", "Çıktı $" })
        {
            if (!_api.Columns.Contains(c)) continue;
            _api.Columns[c].DefaultCellStyle.Format = "0.00##";
            _api.Columns[c].DefaultCellStyle.FormatProvider = Theme.Inv;
        }
        Theme.AlignNumbers(_api, "Girdi $", "Çıktı $");
        if (keep != null)
            foreach (DataGridViewRow r in _api.Rows)
                if (r.DataBoundItem is System.Data.DataRowView v && Convert.ToInt32(v["id"]) == keep)
                { _api.CurrentCell = r.Cells["Model"]; break; }

        Bind(_local, Db.Table(@"SELECT m.model_id AS id, m.ad AS ""Model"", sv.ad AS ""Sunucu"", l.parametre_milyar AS ""Parametre (mlr)"",
                                       l.quantization AS ""Quantization"", m.baglam_penceresi AS ""Bağlam"",
                                       CASE WHEN m.aktif_mi THEN 'Aktif' ELSE 'Pasif' END AS ""Durum""
                                FROM model m JOIN lokal_model l USING (model_id) JOIN sunucu sv USING (sunucu_id)
                                ORDER BY sv.ad, m.ad"),
             ints: new[] { "Bağlam" });
        Theme.AlignNumbers(_local, "Parametre (mlr)");

        Bind(_servers, Db.Table(@"SELECT sv.sunucu_id AS id, sv.ad AS ""Sunucu"", sv.gpu_modeli AS ""GPU"", sv.vram_gb AS ""VRAM (GB)"",
                                         sv.saatlik_enerji_maliyeti AS ""$/saat"", count(l.model_id) AS ""Model""
                                  FROM sunucu sv LEFT JOIN lokal_model l USING (sunucu_id)
                                  GROUP BY sv.sunucu_id ORDER BY sv.ad"),
             money: new[] { "$/saat" }, ints: new[] { "VRAM (GB)", "Model" });
        LoadHistory();
    }

    private void LoadHistory()
    {
        var id = SelectedId(_api);
        if (id == null) { _history.DataSource = null; return; }
        Bind(_history, Db.Table(@"SELECT to_char(degisim_zamani, 'DD.MM.YYYY HH24:MI') AS ""Değişim"",
                                         girdi_fiyati_1m AS ""Eski girdi $"", cikti_fiyati_1m AS ""Eski çıktı $""
                                  FROM fiyat_gecmisi WHERE model_id = @m ORDER BY degisim_zamani DESC", ("m", id.Value)));
        foreach (var c in new[] { "Eski girdi $", "Eski çıktı $" })
            if (_history.Columns.Contains(c)) _history.Columns[c].DefaultCellStyle.FormatProvider = Theme.Inv;
        Theme.AlignNumbers(_history, "Eski girdi $", "Eski çıktı $");
    }

    private void Toggle(DataGridView grid)
    {
        var id = SelectedId(grid);
        if (id != null && Try(() => Db.Exec("UPDATE model SET aktif_mi = NOT aktif_mi WHERE model_id = @id", ("id", id.Value))))
            Reload();
    }

    private void AddModel()
    {
        using var dlg = new FormDialog("Model ekle", "Model türünü seçin; form o türün alanlarını gösterir. Kayıt model_ekle() fonksiyonuyla üst ve alt tabloya birlikte yazılır.", "Modeli ekle");
        dlg.AddChoice("tur", "Model türü", new[] { new Opt("API", "API modeli"), new Opt("LOKAL", "Lokal model") }, tur =>
        {
            foreach (var k in new[] { "girdi", "cikti", "rpm" }) dlg.SetVisible(k, tur == "API");
            foreach (var k in new[] { "sunucu", "parametre", "quant" }) dlg.SetVisible(k, tur == "LOKAL");
        });
        dlg.AddText("ad", "Model adı", "", hint: "ör. qwen2.5-7b-instruct");
        dlg.AddCombo("saglayici", "Sağlayıcı / geliştirici", Db.Table("SELECT saglayici_id AS id, ad FROM saglayici ORDER BY ad"), "ad", "id");
        dlg.AddNumber("baglam", "Bağlam penceresi (token)", 32768, 1, 10_000_000);
        dlg.AddNumber("girdi", "Girdi fiyatı ($ / 1M token)", 0.5m, 0m, 1000m, 4);
        dlg.AddNumber("cikti", "Çıktı fiyatı ($ / 1M token)", 1.5m, 0m, 1000m, 4);
        dlg.AddNumber("rpm", "İstek limiti (dakika)", 500, 1, 100000);
        dlg.AddCombo("sunucu", "Sunucu", Db.Table("SELECT sunucu_id AS id, ad || ' (' || gpu_modeli || ')' AS ad FROM sunucu ORDER BY ad"), "ad", "id");
        dlg.AddNumber("parametre", "Parametre sayısı (milyar)", 7m, 0.1m, 10000m, 1);
        dlg.AddText("quant", "Quantization", "Q4_K_M");
        dlg.OnSave = d =>
        {
            d.Require("ad");
            var api = d.S("tur") == "API";
            Db.Scalar(@"SELECT model_ekle(@s, @a::varchar, @t::varchar, @b, @gi::numeric, @co::numeric,
                                           @r::int, @sv::int, @pm::numeric, @q::varchar)",
                ("s", d.I("saglayici")), ("a", d.S("ad")), ("t", d.S("tur")), ("b", d.I("baglam")),
                ("gi", api ? (object)d.N("girdi") : null), ("co", api ? (object)d.N("cikti") : null),
                ("r", api ? (object)d.I("rpm") : null), ("sv", api ? null : (object)d.I("sunucu")),
                ("pm", api ? null : (object)d.N("parametre")), ("q", api ? null : (object)d.S("quant")));
        };
        if (dlg.ShowDialog(FindForm()) == DialogResult.OK) Reload();
    }

    private void UpdatePrice()
    {
        var row = SelectedRow(_api);
        if (row == null) return;
        var id = Convert.ToInt32(row["id"]);
        using var dlg = new FormDialog($"{row["Model"]} fiyatını güncelle",
            "Eski fiyat, tetikleyici (trg_api_model_fiyat) tarafından fiyat geçmişine yazılır. Geçmiş çağrıların maliyeti değişmez.", "Fiyatı kaydet");
        dlg.AddNumber("girdi", "Girdi fiyatı ($ / 1M token)", Db.Dec(row["Girdi $"]), 0m, 1000m, 4);
        dlg.AddNumber("cikti", "Çıktı fiyatı ($ / 1M token)", Db.Dec(row["Çıktı $"]), 0m, 1000m, 4);
        dlg.OnSave = d => Db.Exec("UPDATE api_model SET girdi_fiyati_1m = @g, cikti_fiyati_1m = @c WHERE model_id = @id",
            ("g", d.N("girdi")), ("c", d.N("cikti")), ("id", id));
        if (dlg.ShowDialog(FindForm()) == DialogResult.OK) Reload();
    }

    private void AddServer()
    {
        using var dlg = new FormDialog("Sunucu ekle", "Lokal modeller bu sunuculara tanımlanır.", "Sunucuyu ekle");
        dlg.AddText("ad", "Ad", "", hint: "ör. gpu-03");
        dlg.AddText("gpu", "GPU", "", hint: "ör. NVIDIA RTX 4070");
        dlg.AddNumber("vram", "VRAM (GB)", 12, 1, 1024);
        dlg.AddNumber("enerji", "Saatlik enerji maliyeti ($)", 0.08m, 0m, 100m, 4);
        dlg.OnSave = d =>
        {
            d.Require("ad", "gpu");
            Db.Exec("INSERT INTO sunucu (ad, gpu_modeli, vram_gb, saatlik_enerji_maliyeti) VALUES (@a, @g, @v, @e)",
                ("a", d.S("ad")), ("g", d.S("gpu")), ("v", d.I("vram")), ("e", d.N("enerji")));
        };
        if (dlg.ShowDialog(FindForm()) == DialogResult.OK) Reload();
    }
}
