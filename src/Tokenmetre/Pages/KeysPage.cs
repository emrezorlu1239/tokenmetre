namespace Tokenmetre;

/// <summary>
/// API keys per project. Only the last four characters are stored.
/// A project can have one active key per provider (partial unique index).
/// </summary>
public sealed class KeysPage : PageBase
{
    private readonly DataGridView _grid;

    public override string Title => "API anahtarları";
    public override string Subtitle => "Her projenin her sağlayıcı için aynı anda tek aktif anahtarı olabilir. Çağrılar o anahtara otomatik bağlanır, böylece hangi anahtarın ne kadar harcadığı görünür.";

    public KeysPage()
    {
        var add = Theme.MakeButton("Anahtar ekle");
        var toggle = Theme.MakeButton("Aktif / pasif", ButtonKind.Ghost);
        var delete = Theme.MakeButton("Sil", ButtonKind.Danger);
        var card = GridCard("Anahtarlar", "Anahtarın tamamı değil, yalnızca son dört hanesi saklanır", out _grid, add, toggle, delete);
        card.Margin = new Padding(0);
        Controls.Add(card);
        card.Dock = DockStyle.Fill;
        PillColumn(_grid, "Durum", StatusColors);

        add.Click += (_, _) => Add();
        toggle.Click += (_, _) =>
        {
            var id = SelectedId(_grid);
            if (id != null && Try(() => Db.Exec("UPDATE api_anahtari SET aktif_mi = NOT aktif_mi WHERE anahtar_id = @id", ("id", id.Value))))
                Reload();
        };
        delete.Click += (_, _) =>
        {
            var row = SelectedRow(_grid);
            if (row == null) return;
            if (ConfirmDelete("Anahtarı sil", $"\"{row["Etiket"]}\" anahtarı silinsin mi?",
                    () => Db.Exec("DELETE FROM api_anahtari WHERE anahtar_id = @id", ("id", Convert.ToInt32(row["id"])))))
                Reload();
        };
    }

    public override void Reload()
    {
        Bind(_grid, Db.Table(@"SELECT k.anahtar_id AS id, p.ad AS ""Proje"", s.ad AS ""Sağlayıcı"", k.etiket AS ""Etiket"",
                                      '••••••••' || k.son_dort_hane AS ""Anahtar"", to_char(k.olusturma_tarihi, 'DD.MM.YYYY') AS ""Eklenme"",
                                      count(c.cagri_id) AS ""Çağrı"", coalesce(sum(c.maliyet), 0) AS ""Harcama"",
                                      to_char(max(c.zaman), 'DD.MM.YYYY HH24:MI') AS ""Son kullanım"",
                                      CASE WHEN k.aktif_mi THEN 'Aktif' ELSE 'Pasif' END AS ""Durum""
                               FROM api_anahtari k
                               JOIN proje p USING (proje_id)
                               JOIN saglayici s USING (saglayici_id)
                               LEFT JOIN cagri c ON c.anahtar_id = k.anahtar_id
                               GROUP BY k.anahtar_id, p.ad, s.ad, p.proje_id
                               ORDER BY p.proje_id, k.aktif_mi DESC, s.ad"),
             money: new[] { "Harcama" }, ints: new[] { "Çağrı" });
        if (_grid.Columns.Contains("Anahtar")) _grid.Columns["Anahtar"].DefaultCellStyle.Font = Theme.Mono(9.5f);
    }

    private void Add()
    {
        using var dlg = new FormDialog("Anahtar ekle", "Güvenlik için anahtarın tamamı kaydedilmez; yalnızca son dört hanesi saklanır.", "Anahtarı ekle");
        dlg.AddCombo("proje", "Proje", Db.Table("SELECT proje_id AS id, ad FROM proje WHERE durum = 'AKTIF' ORDER BY ad"), "ad", "id");
        dlg.AddCombo("saglayici", "Sağlayıcı", Db.Table("SELECT saglayici_id AS id, ad FROM saglayici WHERE api_destegi ORDER BY ad"), "ad", "id");
        dlg.AddText("etiket", "Etiket", "", hint: "ör. Üretim anahtarı");
        var key = dlg.AddText("anahtar", "Anahtar");
        key.UseSystemPasswordChar = true;
        dlg.OnSave = d =>
        {
            d.Require("etiket", "anahtar");
            var full = d.S("anahtar");
            if (full.Length < 8) throw new InvalidOperationException("Anahtar en az 8 karakter olmalı.");
            Db.Exec("INSERT INTO api_anahtari (proje_id, saglayici_id, etiket, son_dort_hane) VALUES (@p, @s, @e, @h)",
                ("p", d.I("proje")), ("s", d.I("saglayici")), ("e", d.S("etiket")), ("h", full[^4..]));
        };
        if (dlg.ShowDialog(FindForm()) == DialogResult.OK) Reload();
    }
}
