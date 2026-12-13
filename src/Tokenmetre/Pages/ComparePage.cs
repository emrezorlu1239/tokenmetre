using System.Data;

namespace Tokenmetre;

/// <summary>Model comparison for one template, from model_karsilastir().</summary>
public sealed class ComparePage : PageBase
{
    private readonly ComboBox _template = Combo(420);
    private readonly DataGridView _grid;
    private readonly CostQualityChart _chart = new() { Dock = DockStyle.Fill };
    private bool _loading;

    public override string Title => "Model karşılaştırma";
    public override string Subtitle => "Aynı şablonla kullanılan modellerin puanı, maliyeti ve hızı. Puan başına maliyet ne kadar düşükse model o iş için o kadar verimlidir.";

    public ComparePage()
    {
        var toolbar = Toolbar(Caption("Şablon"), _template);
        var gridCard = GridCard("Karşılaştırma", "model_karsilastir() · yalnızca başarılı çağrılar", out _grid);
        var chartCard = new Card { Title = "Maliyet ve kalite", Subtitle = "Sol üst köşe: ucuz ve iyi", Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 14) };
        chartCard.Controls.Add(_chart);

        var body = Table(2, 1);
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        body.Controls.Add(gridCard, 0, 0);
        body.Controls.Add(chartCard, 1, 0);

        var root = Table(1, 2);
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(toolbar, 0, 0);
        root.Controls.Add(body, 0, 1);
        Controls.Add(root);

        _template.SelectedIndexChanged += (_, _) => { if (!_loading) LoadData(); };
        PillColumn(_grid, "Tür", StatusColors);
    }

    public override void Reload()
    {
        _loading = true;
        var keep = _template.SelectedValue;
        _template.DisplayMember = "ad";
        _template.ValueMember = "id";
        _template.DataSource = Db.Table(@"SELECT s.sablon_id AS id, s.ad || '  ·  ' || p.ad AS ad
                                         FROM prompt_sablonu s JOIN proje p USING (proje_id)
                                         WHERE EXISTS (SELECT 1 FROM sablon_versiyonu v JOIN cagri c USING (versiyon_id)
                                                       WHERE v.sablon_id = s.sablon_id)
                                         ORDER BY p.proje_id, s.sablon_id");
        if (keep != null) _template.SelectedValue = keep;
        _loading = false;
        LoadData();
    }

    private void LoadData()
    {
        if (_template.SelectedValue is not int id) return;
        var rows = Db.Table(@"SELECT model_ad AS ""Model"", CASE tur WHEN 'API' THEN 'API' ELSE 'Lokal' END AS ""Tür"",
                                     cagri_sayisi AS ""Çağrı"", ort_puan AS ""Ort. puan"", ort_maliyet AS ""Ort. maliyet"",
                                     ort_gecikme_ms AS ""Ort. ms"", puan_basina_maliyet AS ""Puan başına""
                              FROM model_karsilastir(@s)", ("s", id));
        Bind(_grid, rows, money: new[] { "Ort. maliyet", "Puan başına" }, ints: new[] { "Çağrı", "Ort. ms" });
        foreach (var col in new[] { "Ort. maliyet", "Puan başına" })
            if (_grid.Columns.Contains(col)) _grid.Columns[col].DefaultCellStyle.Format = "$0.000000";
        Theme.AlignNumbers(_grid, "Ort. puan");
        if (_grid.Rows.Count > 0 && rows.Rows[0]["Puan başına"] is not DBNull)
            _grid.Rows[0].DefaultCellStyle.BackColor = Theme.OkSoft;

        _chart.SetData(rows.Rows.Cast<DataRow>()
            .Where(r => r["Ort. puan"] is not DBNull)
            .Select(r => (Db.Str(r["Model"]), (double)Db.Dec(r["Ort. maliyet"]), (double)Db.Dec(r["Ort. puan"]))));
    }
}
