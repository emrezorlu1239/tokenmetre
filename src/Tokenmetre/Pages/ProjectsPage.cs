using System.Data;

namespace Tokenmetre;

/// <summary>
/// Projects, monthly budgets, prompt templates and versions.
/// EKLEME: project (+ this month's budget, one transaction), template (+ v1), version (number from Trigger 5).
/// GÜNCELLEME: budget upsert, archive/activate (Trigger 6 deactivates keys).
/// SİLME: template (blocked by FK when it has calls), project.
/// </summary>
public sealed class ProjectsPage : PageBase
{
    private readonly DataGridView _projects, _budgets, _templates, _versions;

    public override string Title => "Projeler ve şablonlar";
    public override string Subtitle => "Her projenin aylık bütçesi ve tekrar kullanılan prompt şablonları. Bütçesi biten projede yeni çağrı yapılamaz.";

    public ProjectsPage()
    {
        var addProject = Theme.MakeButton("Yeni proje");
        var archive = Theme.MakeButton("Arşivle / etkinleştir", ButtonKind.Ghost);
        var deleteProject = Theme.MakeButton("Projeyi sil", ButtonKind.Danger);
        var setBudget = Theme.MakeButton("Bütçe tanımla / güncelle");
        var addTemplate = Theme.MakeButton("Yeni şablon");
        var deleteTemplate = Theme.MakeButton("Şablonu sil", ButtonKind.Danger);
        var addVersion = Theme.MakeButton("Yeni versiyon");

        var projectsCard = GridCard("Projeler", "Bu ayın harcaması ve bütçe kullanımı", out _projects, addProject, archive, deleteProject);
        var budgetsCard = GridCard("Aylık bütçeler", "Seçili proje", out _budgets, setBudget);
        var templatesCard = GridCard("Prompt şablonları", "Seçili proje · kullanılmış şablon silinemez", out _templates, addTemplate, deleteTemplate);
        var versionsCard = GridCard("Versiyonlar", "Seçili şablon · numarayı tetikleyici verir", out _versions, addVersion);
        templatesCard.Margin = versionsCard.Margin = new Padding(0, 0, 0, 14);

        var left = Table(1, 2);
        left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
        left.Controls.Add(projectsCard, 0, 0);
        left.Controls.Add(budgetsCard, 0, 1);

        var right = Table(1, 2);
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        right.Controls.Add(templatesCard, 0, 0);
        right.Controls.Add(versionsCard, 0, 1);

        var root = Table(2, 1);
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));
        root.Controls.Add(left, 0, 0);
        root.Controls.Add(right, 1, 0);
        Controls.Add(root);

        _projects.SelectionChanged += (_, _) => LoadProjectDetails();
        _templates.SelectionChanged += (_, _) => LoadVersions();
        PillColumn(_projects, "Durum", s => s == "Arşiv" ? StatusColors("") : StatusColors("Aktif"));

        addProject.Click += (_, _) => AddProject();
        archive.Click += (_, _) =>
        {
            var id = SelectedId(_projects);
            if (id == null) return;
            if (Try(() => Db.Exec("UPDATE proje SET durum = CASE durum WHEN 'AKTIF' THEN 'ARSIV' ELSE 'AKTIF' END WHERE proje_id = @id", ("id", id.Value))))
                Reload();
        };
        deleteProject.Click += (_, _) =>
        {
            var row = SelectedRow(_projects);
            if (row == null) return;
            if (ConfirmDelete("Projeyi sil", $"\"{row["Proje"]}\" projesi; bütçeleri, anahtarları ve şablonlarıyla birlikte silinsin mi?",
                    () => Db.Exec("DELETE FROM proje WHERE proje_id = @id", ("id", Convert.ToInt32(row["id"])))))
                Reload();
        };
        setBudget.Click += (_, _) => SetBudget();
        addTemplate.Click += (_, _) => AddTemplate();
        deleteTemplate.Click += (_, _) =>
        {
            var row = SelectedRow(_templates);
            if (row == null) return;
            if (ConfirmDelete("Şablonu sil", $"\"{row["Şablon"]}\" şablonu ve versiyonları silinsin mi?",
                    () => Db.Exec("DELETE FROM prompt_sablonu WHERE sablon_id = @id", ("id", Convert.ToInt32(row["id"])))))
                LoadProjectDetails();
        };
        addVersion.Click += (_, _) => AddVersion();
    }

    public override void Reload()
    {
        var keep = SelectedId(_projects);
        Bind(_projects, Db.Table(@"SELECT p.proje_id AS id, p.ad AS ""Proje"", t.ad AS ""Takım"",
                                          CASE p.durum WHEN 'AKTIF' THEN 'Aktif' ELSE 'Arşiv' END AS ""Durum"",
                                          b.harcanan AS ""Bu ay"", b.limit_tutar AS ""Limit"",
                                          round(b.harcanan / b.limit_tutar * 100) AS ""%""
                                   FROM proje p JOIN takim t USING (takim_id)
                                   LEFT JOIN butce b ON b.proje_id = p.proje_id AND b.donem = date_trunc('month', CURRENT_DATE)::date
                                   ORDER BY p.durum, p.proje_id"),
             money: new[] { "Bu ay", "Limit" });
        Theme.AlignNumbers(_projects, "%");
        if (_projects.Columns.Contains("%")) _projects.Columns["%"].FillWeight = 40;
        if (_projects.Columns.Contains("Proje")) _projects.Columns["Proje"].FillWeight = 160;
        Reselect(_projects, keep);
        LoadProjectDetails();
    }

    private static void Reselect(DataGridView grid, int? id)
    {
        if (id == null) return;
        foreach (DataGridViewRow r in grid.Rows)
            if (r.DataBoundItem is DataRowView v && Convert.ToInt32(v["id"]) == id)
            {
                grid.CurrentCell = r.Cells.Cast<DataGridViewCell>().First(c => c.Visible);
                break;
            }
    }

    private void LoadProjectDetails()
    {
        var id = SelectedId(_projects);
        if (id == null) return;
        Bind(_budgets, Db.Table(@"SELECT butce_id AS id, to_char(donem, 'YYYY-MM') AS ""Dönem"", limit_tutar AS ""Limit"",
                                         harcanan AS ""Harcanan"", round(harcanan / limit_tutar * 100) AS ""%""
                                  FROM butce WHERE proje_id = @p ORDER BY donem DESC", ("p", id.Value)),
             money: new[] { "Limit", "Harcanan" });
        Theme.AlignNumbers(_budgets, "%");
        Bind(_templates, Db.Table(@"SELECT s.sablon_id AS id, s.ad AS ""Şablon"", k.ad_soyad AS ""Oluşturan"",
                                           (SELECT max(versiyon_no) FROM sablon_versiyonu v WHERE v.sablon_id = s.sablon_id) AS ""Son v"",
                                           (SELECT count(*) FROM cagri c JOIN sablon_versiyonu v USING (versiyon_id)
                                             WHERE v.sablon_id = s.sablon_id) AS ""Çağrı""
                                    FROM prompt_sablonu s JOIN kullanici k ON k.kullanici_id = s.olusturan_id
                                    WHERE s.proje_id = @p ORDER BY s.sablon_id", ("p", id.Value)),
             ints: new[] { "Son v", "Çağrı" });
        LoadVersions();
    }

    private void LoadVersions()
    {
        var id = SelectedId(_templates);
        if (id == null) { _versions.DataSource = null; return; }
        Bind(_versions, Db.Table(@"SELECT versiyon_id AS id, 'v' || versiyon_no AS ""No"", sistem_promptu AS ""Sistem promptu"",
                                          sicaklik AS ""Sıcaklık"",
                                          (SELECT count(*) FROM cagri c WHERE c.versiyon_id = v.versiyon_id) AS ""Çağrı""
                                   FROM sablon_versiyonu v WHERE sablon_id = @s ORDER BY versiyon_no DESC", ("s", id.Value)),
             ints: new[] { "Çağrı" });
        if (_versions.Columns.Contains("No")) _versions.Columns["No"].FillWeight = 30;
        if (_versions.Columns.Contains("Sistem promptu")) _versions.Columns["Sistem promptu"].FillWeight = 260;
        Theme.AlignNumbers(_versions, "Sıcaklık");
    }

    private void AddProject()
    {
        using var dlg = new FormDialog("Yeni proje", "Proje bu ay için girdiğiniz bütçeyle oluşturulur; ikisi tek işlemde kaydedilir.", "Projeyi oluştur");
        dlg.AddCombo("takim", "Takım", Db.Table("SELECT takim_id AS id, ad FROM takim ORDER BY ad"), "ad", "id");
        dlg.AddText("ad", "Proje adı");
        dlg.AddText("aciklama", "Açıklama");
        dlg.AddNumber("limit", "Bu ayın bütçesi ($)", 5m, 0.01m, 100000m, 2);
        dlg.OnSave = d =>
        {
            d.Require("ad");
            Db.InTransaction((conn, tx) =>
            {
                var pid = Db.TxScalar(conn, tx, "INSERT INTO proje (takim_id, ad, aciklama) VALUES (@t, @a, @c) RETURNING proje_id",
                    ("t", d.I("takim")), ("a", d.S("ad")), ("c", d.OrNull("aciklama")));
                Db.TxScalar(conn, tx, "INSERT INTO butce (proje_id, donem, limit_tutar) VALUES (@p, date_trunc('month', CURRENT_DATE)::date, @l)",
                    ("p", pid), ("l", d.N("limit")));
            });
        };
        if (dlg.ShowDialog(FindForm()) == DialogResult.OK) Reload();
    }

    private void SetBudget()
    {
        var id = SelectedId(_projects);
        if (id == null) return;
        using var dlg = new FormDialog("Bütçe tanımla / güncelle", "Seçtiğiniz ayın bütçesi varsa limiti güncellenir, yoksa yeni bütçe eklenir.");
        dlg.AddOptions("donem", "Dönem", MonthOptions(), new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).ToString("yyyy-MM-dd"));
        dlg.AddNumber("limit", "Limit ($)", 5m, 0.01m, 100000m, 2);
        dlg.OnSave = d => Db.Exec(@"INSERT INTO butce (proje_id, donem, limit_tutar) VALUES (@p, @d::date, @l)
                                    ON CONFLICT (proje_id, donem) DO UPDATE SET limit_tutar = EXCLUDED.limit_tutar",
            ("p", id.Value), ("d", d.S("donem")), ("l", d.N("limit")));
        if (dlg.ShowDialog(FindForm()) == DialogResult.OK) Reload();
    }

    private void AddTemplate()
    {
        var id = SelectedId(_projects);
        if (id == null) return;
        using var dlg = new FormDialog("Yeni şablon", "Şablon ilk versiyonuyla (v1) birlikte oluşturulur.", "Şablonu oluştur");
        dlg.AddText("ad", "Şablon adı");
        dlg.AddText("aciklama", "Açıklama");
        dlg.AddText("prompt", "Sistem promptu", "", multiline: true);
        dlg.AddNumber("sicaklik", "Sıcaklık (0–2)", 0.7m, 0m, 2m, 2);
        dlg.OnSave = d =>
        {
            d.Require("ad", "prompt");
            Db.InTransaction((conn, tx) =>
            {
                var sid = Db.TxScalar(conn, tx, "INSERT INTO prompt_sablonu (proje_id, olusturan_id, ad, aciklama) VALUES (@p, @k, @a, @c) RETURNING sablon_id",
                    ("p", id.Value), ("k", Session.UserId), ("a", d.S("ad")), ("c", d.OrNull("aciklama")));
                Db.TxScalar(conn, tx, "INSERT INTO sablon_versiyonu (sablon_id, sistem_promptu, sicaklik) VALUES (@s, @t, @x)",
                    ("s", sid), ("t", d.S("prompt")), ("x", d.N("sicaklik")));
            });
        };
        if (dlg.ShowDialog(FindForm()) == DialogResult.OK) LoadProjectDetails();
    }

    private void AddVersion()
    {
        var id = SelectedId(_templates);
        if (id == null) return;
        using var dlg = new FormDialog("Yeni versiyon", "Versiyon numarasını veritabanı (trg_versiyon_no) otomatik verir.", "Versiyonu ekle");
        dlg.AddText("prompt", "Sistem promptu", Db.Str(_versions.Rows.Count > 0 ? _versions.Rows[0].Cells["Sistem promptu"].Value : ""), multiline: true);
        dlg.AddNumber("sicaklik", "Sıcaklık (0–2)", 0.7m, 0m, 2m, 2);
        dlg.OnSave = d =>
        {
            d.Require("prompt");
            Db.Exec("INSERT INTO sablon_versiyonu (sablon_id, sistem_promptu, sicaklik) VALUES (@s, @t, @x)",
                ("s", id.Value), ("t", d.S("prompt")), ("x", d.N("sicaklik")));
        };
        if (dlg.ShowDialog(FindForm()) == DialogResult.OK) LoadProjectDetails();
    }
}
